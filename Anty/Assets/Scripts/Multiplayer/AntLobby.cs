using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Anty;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class AntLobby
{
    public const int Capacity=6;
    const string Version="Anty.v1", Game="game", Difficulty="difficulty", RelayKey="relay";
    static Task login;

    // A pending sign-in cannot be disposed when Play Mode restarts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLogin() => login=null;

    public static Task Ready()
    {
        if (login==null || login.IsCompleted) login=SignIn();
        return login;
    }

    static async Task SignIn()
    {
        if (UnityServices.State!=ServicesInitializationState.Initialized)
        {
            var options=new InitializationOptions();
#if UNITY_EDITOR
            // Each additional editor needs its own anonymous Lobby identity.
            if (!Unity.Multiplayer.PlayMode.CurrentPlayer.IsMainEditor)
                foreach (string tag in Unity.Multiplayer.PlayMode.CurrentPlayer.Tags)
                    if (tag is "AntyGuest1" or "AntyGuest2" or "AntyGuest3")
                    {
                        options.SetProfile(tag);
                        break;
                    }
#endif
            await UnityServices.InitializeAsync(options);
        }
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    public readonly struct Listing
    {
        public readonly string Id, Name;
        public readonly int Count;
        public readonly Expansion.Difficulty Level;

        public Listing(Lobby lobby,Expansion.Difficulty level)
        {
            Id=lobby.Id;
            Name=lobby.Name;
            Count=lobby.MaxPlayers-lobby.AvailableSlots;
            Level=level;
        }
    }

    public static bool TryRead(Lobby lobby,out Listing item)
    {
        item=default;
        if (lobby==null || lobby.IsPrivate || lobby.IsLocked || lobby.HasPassword ||
            lobby.MaxPlayers!=Capacity || lobby.AvailableSlots<=0 || lobby.AvailableSlots>=Capacity ||
            string.IsNullOrWhiteSpace(lobby.Id) || string.IsNullOrWhiteSpace(lobby.Name) ||
            lobby.Data==null || !lobby.Data.TryGetValue(Game,out var game) || game?.Value!=Version ||
            !lobby.Data.TryGetValue(Difficulty,out var level) ||
            !int.TryParse(level?.Value,out int value) || (uint)value>2) return false;
        item=new Listing(lobby,(Expansion.Difficulty)value);
        return true;
    }

    public static QueryLobbiesOptions Query() => new()
    {
        Count=100,
        Filters=new List<QueryFilter> {
            new(QueryFilter.FieldOptions.S1,Version,QueryFilter.OpOptions.EQ),
            new(QueryFilter.FieldOptions.AvailableSlots,"0",QueryFilter.OpOptions.GT),
            new(QueryFilter.FieldOptions.IsLocked,"false",QueryFilter.OpOptions.EQ)
        },
        Order=new List<QueryOrder> { new(false,QueryOrder.FieldOptions.Created) }
    };

    public static async Task<List<Listing>> Browse()
    {
        await Ready();
        var response=await LobbyService.Instance.QueryLobbiesAsync(Query());
        var rooms=new List<Listing>();
        foreach (var lobby in response.Results)
            if (TryRead(lobby,out var item)) rooms.Add(item);
        return rooms;
    }

    public static CreateLobbyOptions Options(Expansion.Difficulty level,string relayCode,string allocationId) => new()
    {
        IsPrivate=false, IsLocked=false,
        Player=new Player(allocationId:allocationId),
        Data=new Dictionary<string,DataObject> {
            [Game]=new(DataObject.VisibilityOptions.Public,Version,DataObject.IndexOptions.S1),
            [Difficulty]=new(DataObject.VisibilityOptions.Public,((int)level).ToString()),
            [RelayKey]=new(DataObject.VisibilityOptions.Member,relayCode)
        }
    };

    public static string GetRelayCode(Lobby lobby)
    {
        // The last guest can fill the room. AvailableSlots may already be zero here.
        if (lobby.Data!=null && lobby.Data.TryGetValue(Game,out var game) && game?.Value==Version &&
            lobby.Data.TryGetValue(RelayKey,out var key) && !string.IsNullOrWhiteSpace(key?.Value))
            return key.Value;
        throw new InvalidOperationException("Incompatible lobby");
    }

    public static string NewName()
    {
        string[] treats={"웨하스","솜사탕","초코칩","각설탕","마카롱","젤리빈","꿀쿠키","별사탕"};
        var id=Guid.NewGuid();
        return treats[id.ToByteArray()[0]%treats.Length]+" 정원 "+id.ToString("N").Substring(0,4).ToUpperInvariant();
    }

    public static string Message(Exception error)
    {
        if (error is LobbyServiceException e)
            return e.Reason switch
            {
                LobbyExceptionReason.LobbyFull=>"이미 가득 찬 방입니다.",
                LobbyExceptionReason.LobbyNotFound or LobbyExceptionReason.LobbyLocked=>"시작됐거나 닫힌 방입니다. 코드를 확인하세요.",
                LobbyExceptionReason.InvalidJoinCode or LobbyExceptionReason.ValidationError=>"참가 코드를 확인하세요.",
                LobbyExceptionReason.RateLimited=>"잠시 기다린 후 다시 시도하세요.",
                _=>"방 서비스 연결 실패 · 네트워크와 Unity Lobby 설정을 확인하세요."
            };
        return "온라인 연결 실패 · 네트워크와 Unity 서비스 설정을 확인하세요.";
    }

    public static async Task Leave(string id,bool host)
    {
        try
        {
            if (host) await LobbyService.Instance.DeleteLobbyAsync(id);
            else await LobbyService.Instance.RemovePlayerAsync(id,AuthenticationService.Instance.PlayerId);
        }
        catch (LobbyServiceException e) when (e.Reason is LobbyExceptionReason.LobbyNotFound or LobbyExceptionReason.PlayerNotFound) {}
        catch (Exception e) { Debug.LogWarning($"Anty lobby cleanup: {e.GetType().Name}"); }
    }
}
