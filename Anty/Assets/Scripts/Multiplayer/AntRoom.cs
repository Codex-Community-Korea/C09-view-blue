using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Anty;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Lobbies;
using CloudLobby = Unity.Services.Lobbies.Models.Lobby;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

// One match per connection. Only the host assigns seats, sequences commands and
// advances the clock. Guests replay the same frames without waiting for other guests.
public sealed class AntRoom : IDisposable
{
    const string Channel="Anty.v1";
    const int MaxOrders=12;
    enum Packet : byte { Lobby, Start, Input, Frame }
    readonly Dictionary<ulong,int> seats=new();
    readonly List<ulong> peers=new();
    readonly List<MatchOrder> pending=new();
    readonly int[] sent=new int[7];
    readonly Queue<Frame> frames=new();
    struct Frame
    {
        public int Tick, Humans, Stamp;
        public MatchOrder[] Orders;
    }
    NetworkManager net;
    bool disposed;
    float expires;
    int received;
    public int Seat { get; private set; }
    public int Humans { get; private set; }
    public int Seed { get; private set; }
    public float Speed { get; private set; }
    public float Limit { get; private set; }
    public Expansion.Difficulty Level { get; private set; }
    public bool Host { get; private set; }
    public string Name { get; private set; }
    string lobbyId;
    float nextHeartbeat;
    bool pinging;
    public bool Started { get; private set; }
    public bool Connected => Seat!=0 && Code!=null && Error==null;
    public string Code { get; private set; }
    public string Error { get; private set; }
    public int Buffered => frames.Count;

    public async Task Open(bool host,Expansion.Difficulty level,string code="",string id=null)
    {
        Host=host;
        Level=level;
        expires=Time.realtimeSinceStartup+30;
        try
        {
            await AntLobby.Ready();
            if (disposed) return;
            var root=new GameObject("Anty Network");
            root.SetActive(false);
            net=root.AddComponent<NetworkManager>();
            var transport=root.AddComponent<UnityTransport>();
            net.NetworkConfig=new NetworkConfig {
                NetworkTransport=transport, TickRate=30, EnableSceneManagement=false,
                ConnectionApproval=true, ProtocolVersion=1, AutoSpawnPlayerPrefabClientSide=false
            };
            net.OnClientConnectedCallback+=ConnectedPeer;
            net.OnClientDisconnectCallback+=LostPeer;
            net.OnTransportFailure+=Failed;
            if (host) net.ConnectionApprovalCallback=Approve;
            root.SetActive(true);
            // Relay also requires WSS in the editor when Web is the active target.
#if UNITY_WEBGL
            const string protocol="wss";
            transport.UseWebSockets=true;
#else
            const string protocol="dtls";
#endif
            if (host)
            {
                var allocation=await RelayService.Instance.CreateAllocationAsync(AntLobby.Capacity-1);
                if (disposed) return;
                string relayCode=await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if (disposed) return;
                transport.SetRelayServerData(allocation.ToRelayServerData(protocol));
                // Advertise only after the Relay listener is ready.
                if (!StartTransport()) return;
                var lobby=await LobbyService.Instance.CreateLobbyAsync(AntLobby.NewName(),AntLobby.Capacity,
                    AntLobby.Options(level,relayCode,allocation.AllocationId.ToString()));
                Attach(lobby);
            }
            else
            {
                var lobby=id==null ? await LobbyService.Instance.JoinLobbyByCodeAsync(code.Trim().ToUpperInvariant())
                    : await LobbyService.Instance.JoinLobbyByIdAsync(id);
                Attach(lobby);
                if (disposed) return;
                var allocation=await RelayService.Instance.JoinAllocationAsync(AntLobby.GetRelayCode(lobby));
                if (disposed) return;
                transport.SetRelayServerData(allocation.ToRelayServerData(protocol));
                await LobbyService.Instance.UpdatePlayerAsync(lobby.Id,AuthenticationService.Instance.PlayerId,
                    new UpdatePlayerOptions{AllocationId=allocation.AllocationId.ToString()});
                if (!disposed) StartTransport();
            }
        }
        catch (Exception e)
        {
            if (disposed) return;
            Debug.LogWarning($"Anty multiplayer: {e.GetType().Name}");
            Error=e is RelayServiceException ? "Relay 연결에 실패했습니다. 방이 열려 있는지 확인하세요." : AntLobby.Message(e);
            CloseListing();
        }
    }

    bool StartTransport()
    {
        if (!(Host ? net.StartHost() : net.StartClient())) { Failed(); return false; }
        net.CustomMessagingManager.RegisterNamedMessageHandler(Channel,Receive);
        return true;
    }

    void Attach(CloudLobby lobby)
    {
        lobbyId=lobby.Id;
        if (disposed) { CloseListing(); return; }
        Name=lobby.Name;
        Code=lobby.LobbyCode;
        nextHeartbeat=Time.realtimeSinceStartup+15;
    }

    void CloseListing()
    {
        string id=lobbyId;
        lobbyId=null;
        if (id!=null) _=AntLobby.Leave(id,Host);
    }

    async Task Heartbeat()
    {
        pinging=true;
        try { await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId); }
        catch (Exception e)
        {
            if (!disposed && lobbyId!=null)
            {
                if (e is LobbyServiceException l && l.Reason==LobbyExceptionReason.LobbyNotFound)
                    Error="대기실이 만료됐습니다. 새 방을 만들어 주세요.";
                else nextHeartbeat=Time.realtimeSinceStartup+5;
            }
        }
        finally { pinging=false; }
    }

    public void Poll()
    {
        if (Error==null && !Connected && Time.realtimeSinceStartup>=expires)
            Error="연결 시간이 초과됐습니다. 방이 열려 있는지 확인하세요.";
        if (Host && Connected && lobbyId!=null && !pinging && Time.realtimeSinceStartup>=nextHeartbeat)
        {
            nextHeartbeat=Time.realtimeSinceStartup+15;
            _=Heartbeat();
        }
    }

    void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse reply)
    {
        reply.CreatePlayerObject=false;
        reply.Approved=false;
        reply.Pending=false;
        if (Started || seats.Count>=AntLobby.Capacity) { reply.Reason="Room closed"; return; }
        int seat=1;
        while (seats.ContainsValue(seat)) seat++;
        seats.Add(request.ClientNetworkId,seat);
        reply.Approved=true;
    }

    void ConnectedPeer(ulong id)
    {
        if (!Host || !seats.TryGetValue(id,out int seat)) return;
        if (id==NetworkManager.ServerClientId) Seat=seat;
        else if (Started) { net.DisconnectClient(id); return; }
        else peers.Add(id);
        Humans|=1<<seat;
        Lobby();
    }

    void Lobby()
    {
        foreach (ulong id in peers)
        {
            using var writer=new FastBufferWriter(8,Allocator.Temp);
            writer.WriteValueSafe((byte)Packet.Lobby);
            writer.WriteValueSafe((byte)seats[id]);
            writer.WriteValueSafe((byte)Humans);
            net.CustomMessagingManager.SendNamedMessage(Channel,id,writer);
        }
    }

    void LostPeer(ulong id)
    {
        if (disposed) return;
        if (!Host || id==NetworkManager.ServerClientId)
        {
            Error=Connected ? "호스트와 연결이 끊겼습니다." : "참가 실패 · 방이 가득 찼거나 이미 시작됐습니다.";
            return;
        }
        if (!seats.TryGetValue(id,out int seat)) return;
        peers.Remove(id);
        seats.Remove(id);
        Humans&=~(1<<seat);
        pending.RemoveAll(o=>o.Seat==seat);
        if (!Started) Lobby();
    }

    void Failed() => Error="전송 연결을 열 수 없습니다. 네트워크 상태를 확인하세요.";

    public void Start(int seed,float speed,float limit)
    {
        if (!Host || !Connected || Started || peers.Count==0) return;
        Started=true;
        Seed=seed;
        Speed=speed;
        Limit=limit;
        CloseListing();
        using var writer=new FastBufferWriter(32,Allocator.Temp);
        writer.WriteValueSafe((byte)Packet.Start);
        writer.WriteValueSafe(seed);
        writer.WriteValueSafe(speed);
        writer.WriteValueSafe(limit);
        writer.WriteValueSafe((byte)Level);
        writer.WriteValueSafe((byte)Humans);
        net.CustomMessagingManager.SendNamedMessage(Channel,peers,writer);
    }

    public void Submit(Order kind,int value=0)
    {
        var order=new MatchOrder(Seat,kind,value);
        if (!Started || !Connected || !order.Valid(Humans)) return;
        if (Host) { Enqueue(order); return; }
        using var writer=new FastBufferWriter(8,Allocator.Temp);
        writer.WriteValueSafe((byte)Packet.Input);
        writer.WriteValueSafe((byte)kind);
        writer.WriteValueSafe(value);
        net.CustomMessagingManager.SendNamedMessage(Channel,NetworkManager.ServerClientId,writer);
    }

    void Enqueue(MatchOrder order)
    {
        if (!order.Valid(Humans) || sent[order.Seat]>=MaxOrders) return;
        pending.Add(order);
        sent[order.Seat]++;
    }

    void Receive(ulong sender,FastBufferReader reader)
    {
        if (disposed || !reader.TryBeginRead(1)) return;
        reader.ReadValueSafe(out byte packet);
        if (Host)
        {
            if (!Started || packet!=(byte)Packet.Input || !seats.TryGetValue(sender,out int seat) || !reader.TryBeginRead(5)) return;
            reader.ReadValueSafe(out byte kind);
            reader.ReadValueSafe(out int value);
            Enqueue(new MatchOrder(seat,(Order)kind,value));
            return;
        }
        if (sender!=NetworkManager.ServerClientId) return;
        switch ((Packet)packet)
        {
            case Packet.Lobby when !Started && reader.TryBeginRead(2):
                reader.ReadValueSafe(out byte assigned);
                reader.ReadValueSafe(out byte humans);
                Seat=assigned;
                Humans=humans;
                break;
            case Packet.Start when Connected && !Started && reader.TryBeginRead(14):
                reader.ReadValueSafe(out int seed);
                reader.ReadValueSafe(out float speed);
                reader.ReadValueSafe(out float limit);
                reader.ReadValueSafe(out byte level);
                reader.ReadValueSafe(out byte mask);
                Seed=seed; Speed=speed; Limit=limit; Level=(Expansion.Difficulty)level;
                Humans=mask;
                Started=true;
                lobbyId=null; // Host removed the waiting room. Relay stays active.
                break;
            case Packet.Frame when Started && reader.TryBeginRead(10):
                reader.ReadValueSafe(out int tick);
                reader.ReadValueSafe(out byte active);
                reader.ReadValueSafe(out int stamp);
                reader.ReadValueSafe(out byte count);
                if (tick!=received || frames.Count>=300 || count>6*MaxOrders || !reader.TryBeginRead(6*count))
                { Error="동기화가 지연됐습니다. 새 방에서 다시 시작하세요."; return; }
                var orders=count==0 ? Array.Empty<MatchOrder>() : new MatchOrder[count];
                for (int i=0;i<count;i++)
                {
                    reader.ReadValueSafe(out byte player);
                    reader.ReadValueSafe(out byte action);
                    reader.ReadValueSafe(out int argument);
                    orders[i]=new MatchOrder(player,(Order)action,argument);
                }
                frames.Enqueue(new Frame{Tick=tick,Humans=active,Stamp=stamp,Orders=orders});
                received++;
                break;
        }
    }

    public void Step(Expansion match,Action<MatchOrder,bool> feedback=null)
    {
        if (!Connected || !Started || match.Finished) return;
        if (Host)
        {
            if (peers.Count>0)
            {
                using var writer=new FastBufferWriter(16+pending.Count*6,Allocator.Temp);
                writer.WriteValueSafe((byte)Packet.Frame);
                writer.WriteValueSafe(match.Ticks);
                writer.WriteValueSafe((byte)Humans);
                writer.WriteValueSafe(match.Ticks%30==0 ? match.MatchStamp() : 0);
                writer.WriteValueSafe((byte)pending.Count);
                foreach (var order in pending)
                {
                    writer.WriteValueSafe((byte)order.Seat);
                    writer.WriteValueSafe((byte)order.Kind);
                    writer.WriteValueSafe(order.Value);
                }
                net.CustomMessagingManager.SendNamedMessage(Channel,peers,writer);
            }
            foreach (var order in pending) Apply(order);
            pending.Clear();
            Array.Clear(sent,0,sent.Length);
        }
        else
        {
            if (frames.Count==0) return;
            var frame=frames.Dequeue();
            if (frame.Tick!=match.Ticks || (frame.Tick%30==0 && frame.Stamp!=match.MatchStamp()))
            { Error="경기 상태가 일치하지 않습니다. 새 방에서 다시 시작하세요."; return; }
            Humans=frame.Humans;
            foreach (var order in frame.Orders) Apply(order);
        }
        match.StepOnline(Humans);

        void Apply(MatchOrder order)
        {
            bool ok=match.ApplyOrder(order,Humans);
            if (order.Seat==Seat) feedback?.Invoke(order,ok);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed=true;
        CloseListing();
        if (!net) return;
        net.OnClientConnectedCallback-=ConnectedPeer;
        net.OnClientDisconnectCallback-=LostPeer;
        net.OnTransportFailure-=Failed;
        if (net.IsListening) net.Shutdown();
        UnityEngine.Object.Destroy(net.gameObject);
    }
}
