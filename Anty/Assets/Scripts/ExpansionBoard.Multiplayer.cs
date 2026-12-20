using System.Collections.Generic;
using System.Threading.Tasks;
using Anty;
using UnityEngine;
using UnityEngine.InputSystem;
using static Anty.Expansion;
using Cue = AntyAudio.Cue;

public sealed partial class ExpansionBoard
{
    AntRoom room;
    string joinCode="", roomError="";
    bool penDown;
    int lastCell;
    bool Online => room?.Started==true;
    int localSeat => Online ? room.Seat : 1;
    int MyIdle => game.Available(localSeat);
    int MyArea => game.Territory(localSeat);
    double PenLeft => Online ? game.PenRemaining(localSeat) : game.Remaining;
    IReadOnlyList<Cell> MyDraft => Online ? game.Drawing(localSeat) : game.Draft;

    const int Rows=4;
    List<AntLobby.Listing> listings=new();
    int listPage;
    float refreshAt, retryAt;
    bool refreshing;
    string listError="";

    async Task RefreshRooms()
    {
        if (refreshing || Time.realtimeSinceStartup<retryAt) return;
        refreshing=true;
        retryAt=Time.realtimeSinceStartup+1.5f;
        listError="";
        try
        {
            listings=await AntLobby.Browse();
            listPage=Mathf.Min(listPage,Mathf.Max(0,(listings.Count-1)/Rows));
        }
        catch (System.Exception e)
        {
            listings.Clear();
            listError=AntLobby.Message(e);
        }
        finally
        {
            refreshing=false;
            refreshAt=Time.realtimeSinceStartup+10;
        }
    }

    void OpenRoom(bool host,string id=null)
    {
        if (room!=null) return;
        if (!host && id==null && string.IsNullOrWhiteSpace(joinCode))
        { roomError="참가 코드를 입력하세요."; return; }
        roomError="";
        room=new AntRoom();
        _=room.Open(host,difficulty,joinCode,id);
    }

    void LeaveRoom(string error="")
    {
        room?.Dispose();
        room=null;
        roomError=error;
        listings.Clear();
        listPage=0;
        refreshAt=0;
        page=error.Length==0 ? Page.Menu : Page.Multiplayer;
        penDown=radial=watching=confirming=false;
        sound.StopMatch();
        sound.SetTheme(AntyAudio.Theme.Title);
    }

    bool UpdateRoom(Keyboard keys)
    {
        if (room!=null)
        {
            room.Poll();
            if (room.Error!=null && !(page==Page.Result && game.Finished))
            {
                LeaveRoom(room.Error);
                return true;
            }
        }
        if (page!=Page.Multiplayer) return false;
        if (keys?.escapeKey.wasPressedThisFrame==true) LeaveRoom();
        else if (Online) StartMatch();
        else if (room==null)
        {
            if (keys?.enterKey.wasPressedThisFrame==true) OpenRoom(false);
            else if (Time.realtimeSinceStartup>=refreshAt && GUIUtility.hotControl==0) _=RefreshRooms();
        }
        return true;
    }

    void ExitOnline()
    {
        string label=room.Host ? "방 닫기" : "방 나가기";
        if (confirming) label=room.Host ? "다시 누르면 모두 종료" : "다시 누르면 AI로 교체";
        if (!Button(new Rect(1000,670,260,36),label,confirming ? Face.Cancel : Face.Normal,18,Glyph.Home)) return;
        if (confirming) LeaveRoom();
        else confirming=true;
    }

    void RoomBrowser()
    {
        GUI.DrawTexture(new Rect(103,8,1074,698),feature);
        Text(new Rect(197,74,385,60),"공개 대기실",43,Blue);
        Text(new Rect(198,133,575,35),"2~6명   ·   빈자리는 AI가 맡아요   ·   10초마다 갱신",21,Navy);
        if (Button(new Rect(850,82,232,67),"방 만들기",Face.Confirm,25,Glyph.Play))
        { OpenRoom(true); return; }
        if (refreshing) Text(new Rect(670,85,168,58),"불러오는 중…",20,Blue,true);
        else if (Button(new Rect(670,85,168,58),"새로고침",Face.Normal,21,Glyph.Replay))
        { roomError=""; refreshAt=0; }

        Fill(new Rect(195,178,890,40),Navy);
        Text(new Rect(221,178,330,40),"방 이름",21,Paper);
        Text(new Rect(548,178,140,40),"인원",21,Paper,true);
        Text(new Rect(698,178,150,40),"AI 난이도",21,Paper,true);
        Text(new Rect(886,178,176,40),$"총 {listings.Count}개",20,Gold,true);
        if (listings.Count==0)
        {
            bool loading=refreshing || refreshAt==0;
            string message=loading ? "대기실을 찾고 있어요…" : listError.Length>0 ? listError : "지금 참가할 수 있는 방이 없어요.";
            Text(new Rect(204,304,872,50),message,26,Navy,true);
            if (!loading && listError.Length==0)
                Text(new Rect(204,355,872,40),"방을 만들어 첫 번째 친구를 기다려 보세요.",22,Blue,true);
        }
        for (int i=0;i<Rows && i+listPage*Rows<listings.Count;i++)
        {
            var item=listings[i+listPage*Rows];
            float y=220+i*65;
            Fill(new Rect(195,y,890,62),Color.Lerp(Paper,Blue,i%2==0?.035f:.09f));
            SugarIcon(new Vector2(227,y+31),37,SugarArt.Pile);
            Text(new Rect(255,y,282,62),item.Name,24,Navy);
            Text(new Rect(548,y,140,62),$"{item.Count} / {AntLobby.Capacity}",24,Navy,true);
            Text(new Rect(698,y,150,62),LevelName(item.Level),23,Blue,true);
            if (Button(new Rect(899,y+6,150,53),"참가",Face.Highlight,22))
            { OpenRoom(false,item.Id); return; }
        }
        Fill(new Rect(195,482,890,2),Blue);
        if (listPage>0 && Button(new Rect(206,492,110,43),"이전",Face.Normal,19)) listPage--;
        if ((listPage+1)*Rows<listings.Count && Button(new Rect(957,492,110,43),"다음",Face.Normal,19)) listPage++;
        string info=listings.Count>Rows ? $"{listPage+1} / {(listings.Count+Rows-1)/Rows}" : "방 목록은 Unity 서비스 익명 로그인 후 표시됩니다.";
        Text(new Rect(319,491,637,44),roomError.Length>0 ? roomError : info,19,roomError.Length>0 ? Ink[2] : Navy,true);
        if (Button(new Rect(195,553,178,58),"뒤로",Face.Normal,22,Glyph.Back)) { LeaveRoom(); return; }
        Text(new Rect(458,550,178,59),"친구 참가 코드",22,Navy,true);
        var entry=new Rect(647,555,207,49);
        Fill(entry,Navy);
        Fill(new Rect(entry.x+2,entry.y+2,entry.width-4,entry.height-4),Paper);
        var input=new GUIStyle(type) {fontSize=25,alignment=TextAnchor.MiddleCenter};
        input.normal.textColor=input.focused.textColor=Navy;
        GUI.SetNextControlName("AntyCode");
        joinCode=GUI.TextField(entry,joinCode,12,input).Trim().ToUpperInvariant();
        if (Button(new Rect(869,550,213,61),"코드로 참가",Face.Confirm,22)) OpenRoom(false);
    }

    void MultiplayerMenu()
    {
        if (room==null) { RoomBrowser(); return; }
        GUI.DrawTexture(new Rect(139,44,1002,622),feature);
        Text(new Rect(190,106,900,75),room.Connected ? room.Name : "멀티플레이",48,Blue,true);
        if (!room.Connected)
            Text(new Rect(200,280,880,80),"온라인 대기실 연결 중…",32,Navy,true);
        else
        {
            Text(new Rect(210,180,860,57),$"참가 코드   {room.Code}",35,Navy,true);
            Text(new Rect(215,239,850,45),$"내 색상   {TeamColors[room.Seat]}   /   {(room.Host?"방장":"참가자")}",26,Ink[room.Seat],true);
            for (int i=1;i<=6;i++)
            {
                float x=292+139*(i-1);
                Icon(flags[i],new Vector2(x,319),80);
                Text(new Rect(x-65,351,130,37),(room.Humans&(1<<i))==0?"AI":i==room.Seat?"나":"플레이어",21,Navy,true);
            }
            if (room.Host && room.Humans!=2)
            {
                string label=room.Humans==126 ? "6인 경기 시작" : $"경기 시작  ·  AI {LevelName(room.Level)}";
                if (Button(new Rect(425,411,430,72),label,Face.Confirm,26,Glyph.Play))
                    room.Start(seed==0 ? System.Environment.TickCount : seed,speed,maxLength);
            }
            else Text(new Rect(200,418,880,53),room.Host?"친구가 참가하면 시작할 수 있어요.":"방장이 경기를 시작할 때까지 기다려 주세요.",24,Navy,true);
        }
        if (Button(new Rect(494,529,292,65),"방 나가기",Face.Normal,24,Glyph.Back))
            LeaveRoom();
    }

    void AdvanceMatch()
    {
        if (Online && !room.Host)
        {
            int steps=Mathf.Min(12,room.Buffered);
            for (int i=0;i<steps && !game.Finished;i++) room.Step(game,OrderFeedback);
            return;
        }
        elapsed+=Time.deltaTime;
        while (elapsed>=1f/30 && !game.Finished)
        {
            if (Online) room.Step(game,OrderFeedback);
            else { game.Think(); game.Tick(); }
            elapsed-=1f/30;
            if (!Online && !watching && game.Ants(1)==0) break;
        }
    }

    void OrderFeedback(MatchOrder cmd,bool ok)
    {
        if (watching) return;
        switch (cmd.Kind)
        {
            case Order.Buy: Bought((Upgrade)cmd.Value,ok); break;
            case Order.Raid:
                if (ok) Feedback($"{TeamColors[game.SiteOwner(cmd.Value)]} {SiteName(cmd.Value)} 침공!",Cue.RaidLaunch);
                else Feedback(MyIdle==0?"대기 개미가 없어요":"침공할 수 없어요",MyIdle==0?Cue.NoAnt:Cue.InvalidPath);
                break;
            case Order.Choose:
                if (ok) Chosen(Me.Option(cmd.Value));
                break;
            case Order.Reroll:
                if (ok) Deal(true);
                else if (Me.Deadline>0) Feedback("설탕이 부족해요",Cue.NoGold);
                break;
            case Order.Begin:
                if (!ok) { penDown=false; Feedback("내 영토에서 시작하세요",Cue.InvalidPath); }
                break;
            case Order.Drag:
                if (!Drawing && penDown)
                {
                    penDown=false;
                    if (!ok) Feedback("경로 취소 · 길이와 교차 확인",Cue.InvalidPath);
                }
                break;
        }
    }

    void EndPen()
    {
        if (Online)
        {
            if (penDown) room.Submit(Order.Cancel);
            penDown=false;
        }
        else game?.Cancel();
    }

    void NetworkPen(Mouse mouse,Cell cell)
    {
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (MyIdle==0) { Feedback("대기 개미가 없어요",Cue.NoAnt); return; }
            if (game.Owner(cell)!=localSeat) { Feedback("내 영토에서 시작하세요",Cue.InvalidPath); return; }
            penDown=true;
            lastCell=cell.Index;
            room.Submit(Order.Begin,lastCell);
            sound.Play(Cue.PenDown);
        }
        if (!penDown) return;
        if (!mouse.leftButton.isPressed) { EndPen(); return; }
        if (cell.Index==lastCell) return;
        lastCell=cell.Index;
        room.Submit(Order.Drag,lastCell);
    }
}
