using UnityEngine;
using UnityEngine.InputSystem;
using Anty;
using static Anty.Expansion;
using Cue = AntyAudio.Cue;

public sealed partial class ExpansionBoard : MonoBehaviour
{
    [SerializeField] int seed;
    [SerializeField, Min(1)] float speed = 25, maxLength = 76;
    static readonly Color Navy = new Color32(32,48,65,255), Paper = new Color32(253,247,224,255),
        Gold = new Color32(255,197,73,255), Blue = new Color32(30,88,183,255);
    static readonly Color[] Ink = {
        Navy, Blue, new Color32(199,55,46,255), new Color32(18,130,99,255),
        new Color32(224,132,23,255), new Color32(114,65,164,255), new Color32(197,54,127,255)
    };
    enum Page { Menu, Help, Settings, Records, Match, Result, Multiplayer }
    Page page;
    Difficulty difficulty=Difficulty.Normal;
    static readonly Difficulty[] Levels={Difficulty.Easy,Difficulty.Normal,Difficulty.Hard};
    static Rect LevelRect(int index) => new(720+index*144,465,138,44);
    static string LevelName(Difficulty level) => level switch {
        Difficulty.Easy=>"쉬움", Difficulty.Normal=>"보통", _=>"어려움"
    };
    static readonly string[] TeamColors={"","파랑","빨강","초록","주황","보라","분홍"};
    Expansion game;
    Colony Me => game.Stats(localSeat);
    Texture2D paper;
    Texture2D titleArt, termite;
    readonly Color32[] pixels = new Color32[Width*Height];
    AntyAudio sound;
    Font font;
    GUIStyle type;
    int revision, matchSeed, finalArea, endTick;
    float elapsed, flash;
    string notice;
    bool watching;
    Vector2 pointer;
    float magnification=1.45f;
    float Scale => 4*magnification;
    Vector2 focus;
    Vector2 Center(Cell c) => Center(c.X,c.Y);
    Vector2 Center(float x,float y) => Board.size*.5f + new Vector2(x+.5f-focus.x,focus.y-y-.5f)*Scale;
    void ClampFocus()
    {
        Vector2 half=Board.size/(2*Scale);
        focus.x=Mathf.Clamp(focus.x,half.x,Width-half.x);
        focus.y=Mathf.Clamp(focus.y,half.y,Height-half.y);
    }

    bool panning, resumeAtTip;
    Vector2 grabFocus, grabPointer;

    bool Pan(bool grab,bool held,bool leftHeld,float wheel)
    {
        if (!panning && Board.Contains(pointer) && grab)
        {
            panning=true;
            grabPointer=pointer;
            grabFocus=focus;
            hoverBase=0;
        }
        if (panning)
        {
            Vector2 shift=(pointer-grabPointer)/Scale;
            focus=grabFocus+new Vector2(-shift.x,shift.y);
            ClampFocus();
            if (!leftHeld && (Drawing || penDown)) EndPen();
            if (!held)
            {
                panning=false;
                // At a map edge the camera may stop before the pointer does.
                // Require the pointer to return to the pen tip before drawing again.
                resumeAtTip=(Drawing || penDown) && !AtPenTip();
            }
            return true;
        }
        if (resumeAtTip)
        {
            if (!leftHeld) EndPen();
            resumeAtTip=(Drawing || penDown) && !AtPenTip();
            return true;
        }
        if (!Board.Contains(pointer)) return false;
        if (!Drawing && !penDown && wheel!=0)
            magnification=Mathf.Clamp(magnification*Mathf.Pow(1.14f,Mathf.Sign(wheel)),Board.width/(Width*4f),2.86f);
        Vector2 delta=pointer-Board.center;
        Vector2 edge=Board.size*.5f-Vector2.one*(24/Zoom);
        Vector2 motion=new(Mathf.Sign(delta.x)*Mathf.Max(0,Mathf.Abs(delta.x)-edge.x),
            -Mathf.Sign(delta.y)*Mathf.Max(0,Mathf.Abs(delta.y)-edge.y));
        motion=Vector2.ClampMagnitude(motion*Zoom/24,1);
        focus+=motion*(Board.width*.6f/Scale*Time.deltaTime);
        ClampFocus();
        if (motion.sqrMagnitude>0) Hint(2,"가장자리 이동과 휠 버튼 드래그로 지도를 옮기고, 휠을 굴려 확대·축소하세요.");
        return false;
    }

    bool AtPenTip()
    {
        var cell=PointerCell();
        int tip=penDown ? lastCell : MyDraft[^1].Index;
        return Board.Contains(pointer) && Mathf.Abs(cell.X-tip%Width)<=1 && Mathf.Abs(cell.Y-tip/Width)<=1;
    }

    void Hint(int index,string message)
    {
        int mask=1<<index;
        if ((history.hints&mask)!=0 || flash>Time.time) return;
        notice=message;
        flash=Time.time+3;
        history.hints|=mask;
    }

    void Guide()
    {
        if (Me.Deadline>0) Hint(5,"15초 안에 1 · 2 · 3으로 증강 선택! R은 설탕을 써서 다시 뽑습니다.");
        else if (Me.Losses>0 || MyArea<50) Hint(6,"본진 함락, 개미 전멸, 24칸 미만이면 탈락합니다.");
        else if (MyIdle<game.Ants(localSeat)) Hint(1,"돌아오면 내 땅이 됩니다. 지나간 실선을 적에게 들키지 마세요.");
        else if (Me.Ink>=70) Hint(3,"설탕으로 강화하세요. Q는 개미, W는 속도, E는 길이입니다.");
        if ((history.hints&16)==0)
            foreach (var trip in game.Trips)
                if (trip.Player!=localSeat && trip.Progress>1 && new Rect(Vector2.zero,Board.size).Contains(Center(trip.Path[0])))
                { Hint(4,"적의 실선을 끊으면 처치 보상 설탕 25개를 받습니다."); break; }
    }
    MatchHistory history;
    string matchId;
    int historyPage;
    bool confirming;

    void Records()
    {
        GUI.DrawTexture(new Rect(95,45,1090,630),note);
        Text(new Rect(145,70,960,74),"내 경기 기록",52,Blue);
        GUI.DrawTexture(new Rect(865,58,176,95),trophy,ScaleMode.ScaleToFit);
        Text(new Rect(1024,82,115,50),$"{history.wins}승",28,Blue);
        int total=Mathf.Max(1,history.completed);
        Text(new Rect(145,150,1020,39),$"시작 {history.started}   결과 {history.completed}   승 {history.wins}   패 {history.completed-history.wins-history.draws}   무 {history.draws}   승률 {100f*history.wins/total:0.#}%    평균 {history.ranks/(float)total:0.#}위    최고 {history.best}위",24,Navy);
        Text(new Rect(145,190,1020,38),$"평균 생존 {history.seconds/total}초    최대 영토 {history.peak}    처치 {history.kills}    손실 {history.losses}    강화 Q {history.upgrades[0]} / W {history.upgrades[1]} / E {history.upgrades[2]}",23,Navy);
        int favorite=0;
        for (int i=1;i<18;i++) if (history.cards[i]>history.cards[favorite]) favorite=i;
        Text(new Rect(145,230,167,40),"자주 고른 증강",23,Blue);
        if (history.cards[favorite]>0) Icon(cardIcons[favorite],new Vector2(330,250),47);
        Text(new Rect(358,230,750,40),history.cards[favorite]==0?"없음":Names[favorite]+" ×"+history.cards[favorite],23,Blue);
        for (int i=0;i<6 && i+historyPage*6<history.recent.Count;i++)
        {
            var e=history.recent[i+historyPage*6];
            Text(new Rect(145,282+i*40,1010,37),$"{e.date}    {LevelName(e.difficulty)}    {e.outcome} {e.rank}위    {e.seconds}초    최대 {e.peak}    처치 {e.kills} / 손실 {e.losses}    MAP0{e.map}   {e.seed}",21,Navy);
        }
        if (Button(new Rect(145,540,165,58),"메뉴",Face.Normal,23,Glyph.Home)) page=Page.Menu;
        if (historyPage>0 && Button(new Rect(330,540,130,58),"이전",Face.Confirm)) historyPage--;
        if ((historyPage+1)*6<history.recent.Count && Button(new Rect(470,540,130,58),"다음",Face.Confirm)) historyPage++;
        if (Button(new Rect(820,540,295,58),confirming?"한 번 더 눌러 삭제":"기록 초기화",Face.Cancel))
        {
            if (!confirming) confirming=true;
            else { history=new MatchHistory(); history.Save(); historyPage=0; confirming=false; }
        }
        Text(new Rect(145,610,1000,32),history.failed?"저장 실패 · 이번 실행에서만 유지됩니다.":"이 기기의 최근 30경기만 표시합니다. 브라우저 데이터를 지우면 기록도 사라집니다.",20,Navy);
    }

    static readonly Rect Board = new(20,74,960,576);
    static float Zoom => Mathf.Min(Screen.width/1280f,Screen.height/720f);
    static Vector2 Margin => new((Screen.width-1280*Zoom)/2,(Screen.height-720*Zoom)/2);

    void Awake()
    {
        history=MatchHistory.Load();
        titleArt=Resources.Load<Texture2D>("Art/Title");
        termite=Resources.Load<Texture2D>("Art/Termite");
        if (!titleArt || !termite) Debug.LogWarning("Check Art/Title and Art/Termite textures.");
        sound=gameObject.AddComponent<AntyAudio>();
        font=Resources.Load<Font>("Gaegu-Bold");
        paper=new Texture2D(Width,Height,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point};
        LoadInk();
        LoadAugments();
        LoadUI();
        LoadEffects();
        LoadResults();
    }

    void OnApplicationFocus(bool focused) { if (!focused) StopDrawing(); }

    bool suspended;
    void OnApplicationPause(bool paused)
    {
        if (page!=Page.Match || paused==suspended) return;
        suspended=paused;
        if (paused) StopDrawing();
        sound.Play(paused ? Cue.Pause : Cue.Resume);
    }

    void StartMatch(bool replayTutorial=false)
    {
        matchSeed=Online ? room.Seed : seed==0 ? System.Environment.TickCount : seed;
        game=Online ? new Expansion(matchSeed,room.Speed,room.Limit,room.Level)
            : new Expansion(matchSeed,speed,maxLength,difficulty);
        elapsed=flash=0;
        BindCommands();
        tutorial=!Online && (replayTutorial || !history.tutorialPlayed) ? new FirstMatchTutorial(MyArea) : null;
        matchId=Online ? null : history.Begin();
        magnification=1.45f;
        Cell home=game.StartCell(localSeat);
        focus=new Vector2(home.X,home.Y);
        ClampFocus();
        if (Online)
        {
            notice=$"내 색상은 {TeamColors[localSeat]}입니다. 내 땅에서 선을 그려 복귀하세요.";
            flash=Time.time+4;
        }
        else if (tutorial!=null) StartTutorial(home);
        else Hint(0,"파란 땅에서 선을 그려 복귀하세요. 마지막 개미가 나가면 본진이 무방비가 됩니다.");
        watching=false;
        confirming=false;
        endTick=0;
        page=Page.Match;
        suspended=false;
        sound.StartMatch();
        Paint();
    }

    void Feedback(string message,Cue cue)
    {
        notice=message;
        flash=Time.time+1.1f;
        sound.Play(cue);
    }

    void Purchase(Upgrade item)
    {
        if (Online) { room.Submit(Order.Buy,(int)item); return; }
        Bought(item,game.Buy(1,item));
    }

    void Bought(Upgrade item,bool success)
    {
        if (success)
        {
            boughtUntil[(int)item]=Time.time+.4f;
            affordableUntil[(int)item]=0;
            Feedback(keys[(int)item]+" 강화 완료",Cue.Upgrade);
        }
        else Feedback("설탕이 부족해요",Cue.NoGold);
    }

    void Pick(int slot)
    {
        if (Online) room.Submit(Order.Choose,slot);
        else game.Choose(1,slot);
    }

    void Chosen(int seat,Card card,bool automatic)
    {
        if (seat!=localSeat || watching) return;
        sound.Countdown(0,0);
        acquiredCard=(int)card;
        acquiredAt=Time.unscaledTime;
        int tier=acquiredCard/6;
        string prefix=automatic ? "증강 자동 선택  ·  " : "";
        if (tier>0) prefix+=Tiers[tier]+"  ·  ";
        Feedback(prefix+Names[acquiredCard],Cue.Augment);
    }

    void Roll()
    {
        if (Online) { room.Submit(Order.Reroll); return; }
        if (game.Reroll(1)) Deal(true);
        else Feedback("설탕이 부족해요",Cue.NoGold);
    }

    void Deal(bool rerolled)
    {
        if (!rerolled)
        {
            // A press that began on the map cannot be used to pick a card.
            waitForRelease=Mouse.current?.leftButton.isPressed==true;
            radial=panning=false;
            hoverBase=0;
            resumeAtTip=Drawing || penDown;
        }
        dealtAt=Time.unscaledTime;
        int tier=0;
        for (int i=0;i<3;i++) tier=Mathf.Max(tier,(int)Me.Option(i)/6);
        if (rerolled) sound.Play(Cue.Reroll,tier==0 ? 1 : .45f);
        if (tier>0) sound.Play(tier==2 ? Cue.Legendary : Cue.Rare);
        else if (!rerolled) sound.Play(Cue.AugmentOffer);
    }

    void Update()
    {
        sound.Battlefield(0,false,false);
        var k=Keyboard.current;
        if (UpdateRoom(k)) return;
        if (page!=Page.Match)
        {
            if (page==Page.Result)
            {
                if (Time.time<showResultsAt) return;
                sound.Finish(game.Winner==localSeat ? AntyAudio.Result.Victory : IsDraw ? AntyAudio.Result.Draw : AntyAudio.Result.Defeat);
            }
            else sound.SetTheme(AntyAudio.Theme.Title);
            if (page==Page.Menu) SelectDifficulty(k,Mouse.current);
            if (Online)
            {
                if (k?.escapeKey.wasPressedThisFrame==true) LeaveRoom();
                return;
            }
            if (page!=Page.Settings && k?.enterKey.wasPressedThisFrame==true) StartMatch();
            else if (page!=Page.Menu && k?.escapeKey.wasPressedThisFrame==true)
            { sound.Play(Cue.Back); page=Page.Menu; }
            return;
        }
        if (suspended || UpdateTutorial(k)) return;
        int previous=MyArea, losses=Me.Losses, kills=Me.Kills, deadline=Me.Deadline;
        int idle=MyIdle, ants=game.Ants(localSeat);
        bool threatened=game.Threat(localSeat)!=null;
        siteChanged=repelled=false;
        AdvanceMatch();
        if (Online && !watching && game.Ants(localSeat)==0)
        {
            watching=true;
            endTick=game.Ticks;
            finalArea=MyArea;
            sound.Countdown(0,0);
            StopDrawing();
        }
        if (revision!=game.Revision) Paint();
        if (game.Finished || (!watching && game.Ants(localSeat)==0))
        {
            if (!watching)
            {
                if (!Online) history.Record(matchId,matchSeed,game);
                finalArea=MyArea;
                endTick=game.Ticks;
            }
            StopDrawing();
            sound.StopMatch();
            page=Page.Result;
            showResultsAt=Time.time+.5f;
            for (int site=1;site<=6;site++) showResultsAt=Mathf.Max(showResultsAt,fallingUntil[site]);
            if (Me.Losses>losses) sound.Play(Cue.AntLost);
            return;
        }
        bool incoming=game.Threat(localSeat)!=null;
        sound.MatchMusic(game.Ticks/30f+elapsed,game.Alive,watching,!watching && incoming && MyIdle==0);
        var mouse=Mouse.current;
        bool movingMap=false;
        if (mouse!=null && Application.isFocused)
        {
            Vector2 raw=mouse.position.ReadValue();
            previousPointer=pointer;
            pointer=(new Vector2(raw.x,Screen.height-raw.y)-Margin)/Zoom;
            if (!radial && (watching || Me.Deadline==0))
                movingMap=Pan(mouse.middleButton.wasPressedThisFrame,mouse.middleButton.isPressed,
                    mouse.leftButton.isPressed,mouse.scroll.y.ReadValue());
        }
        if (watching) return;
        bool marching=MyIdle<game.Ants(localSeat);
        sound.Battlefield(0,marching,incoming);
        sound.Countdown(Me.Deadline,game.Ticks);
        UpdateOffers();
        if (tutorial==null) Guide();
        if (deadline==0 && Me.Deadline!=0) Deal(false);
        if (repelled && !siteChanged) Feedback("침공 저지 · 방어 개미 교환",Cue.RaidStopped);
        else if (Me.Losses>losses) Feedback("개미를 잃었어요!",Cue.AntLost);
        else if (Me.Kills>kills) Feedback("흔적 끊기 성공!",Cue.Cut);
        else if (!siteChanged && idle==0 && MyIdle>0 && game.Ants(localSeat)==ants && (threatened || MyArea<=previous))
            sound.Play(Cue.Return);
        else if (!siteChanged && MyArea>previous) sound.Play(Cue.Claim);
        if (Me.Kills>kills) sound.Coin(.68f);
        if (CheckTutorialOffers()) return;
        if (!Application.isFocused) return;
        if (Me.Deadline>0)
        {
            if (mouse==null || !mouse.leftButton.isPressed)
            {
                if (penDown || Drawing) EndPen();
                waitForRelease=false;
            }
            if (k?.digit1Key.wasPressedThisFrame==true) Pick(0);
            else if (k?.digit2Key.wasPressedThisFrame==true) Pick(1);
            else if (k?.digit3Key.wasPressedThisFrame==true) Pick(2);
            else if (k?.rKey.wasPressedThisFrame==true) Roll();
            return;
        }
        if (movingMap)
        {
            if (k?.escapeKey.wasPressedThisFrame==true) StopDrawing();
            return;
        }
        if (HandleWheel(k)) return;
        if (k!=null)
        {
            if (k.qKey.wasPressedThisFrame) Purchase(Upgrade.Ant);
            if (k.wKey.wasPressedThisFrame) Purchase(Upgrade.Speed);
            if (k.eKey.wasPressedThisFrame) Purchase(Upgrade.Length);
        }
        RouteInput(mouse);
        if (Drawing)
        {
            float speed=(pointer-previousPointer).magnitude/Mathf.Max(.001f,Time.unscaledDeltaTime);
            sound.Battlefield(speed,marching,incoming);
        }
    }

    void Paint()
    {
        revision=game.Revision;
        for (int i=pixels.Length-1;i>=0;i--)
        {
            Cell cell=new(i%Width,i/Width);
            int id=game.Owner(cell);
            if (id==0) { pixels[i]=Color.clear; continue; }
            bool border=game.Owner(new Cell(cell.X-1,cell.Y))!=id || game.Owner(new Cell(cell.X+1,cell.Y))!=id ||
                game.Owner(new Cell(cell.X,cell.Y-1))!=id || game.Owner(new Cell(cell.X,cell.Y+1))!=id;
            Color color=id<0 ? Navy : Ink[id];
            color.a=id<0 ? (border ? .68f : .16f) : (border ? .96f : .38f);
            pixels[i]=color;
        }
        paper.SetPixels32(pixels);
        paper.Apply(false);
        Print(paper,territory,0);
    }

    static void Fill(Rect r,Color color)
    {
        if (Event.current.type!=EventType.Repaint) return;
        GUI.color=color;
        GUI.DrawTexture(r,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }

    void Text(Rect r,string value,int size,Color color,bool center=false)
    {
        type.fontSize=size;
        type.alignment=center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        type.normal.textColor=type.hover.textColor=type.active.textColor=color;
        GUI.Label(r,value,type);
    }

    static void Dot(Vector2 p,float size,Color color) =>
        Fill(new Rect(p.x-size/2,p.y-size/2,size,size),color);

    void OnGUI()
    {
        if (Event.current.type==EventType.Repaint) hoveredThisFrame=false;
        type ??= new GUIStyle(GUI.skin.label) { font=font, padding=new RectOffset(), wordWrap=false };
        Fill(new Rect(0,0,Screen.width,Screen.height),Navy);
        GUI.matrix=Matrix4x4.TRS(Margin,Quaternion.identity,new Vector3(Zoom,Zoom,1));
        if (page==Page.Menu || page==Page.Help) Menu();
        else if (page==Page.Multiplayer) MultiplayerMenu();
        else if (page==Page.Settings) Settings();
        else if (page==Page.Records) Records();
        else if (page==Page.Result && Time.time>=showResultsAt) Results();
        else Match();
        if (Event.current.type==EventType.Repaint && !hoveredThisFrame) lastHover=default;
        GUI.matrix=Matrix4x4.identity;
    }

    void SelectDifficulty(Keyboard keyboard, Mouse mouse)
    {
        int index=System.Array.IndexOf(Levels,difficulty);
        if (keyboard?.leftArrowKey.wasPressedThisFrame==true) difficulty=Levels[Mathf.Max(0,index-1)];
        if (keyboard?.rightArrowKey.wasPressedThisFrame==true) difficulty=Levels[Mathf.Min(Levels.Length-1,index+1)];
        if (mouse==null || !mouse.leftButton.wasPressedThisFrame) return;
        Vector2 raw=mouse.position.ReadValue();
        Vector2 point=(new Vector2(raw.x,Screen.height-raw.y)-Margin)/Zoom;
        for (int i=0;i<Levels.Length;i++)
            if (LevelRect(i).Contains(point)) difficulty=Levels[i];
    }

    void TitleMenu()
    {
        if (titleArt) GUI.DrawTexture(new Rect(0,0,1280,720),titleArt,ScaleMode.ScaleToFit);
        else Text(new Rect(140,40,1000,200),"흰개미지옥",98,Paper,true);
        // Keep the title lettering and the two colonies clear of the controls.
        GUI.DrawTexture(new Rect(571,431,604,289),note);
        Text(new Rect(603,465,115,44),"AI 난이도",24,Navy);
        for (int i=0;i<Levels.Length;i++)
        {
            var level=Levels[i];
            bool selected=difficulty==level;
            var r=LevelRect(i);
            if (Button(r,LevelName(level),selected ? Face.Highlight : Face.Normal,24)) difficulty=level;
        }
        if (Button(new Rect(600,524,269,60),"혼자 하기  Enter",Face.Confirm,25,Glyph.Play)) StartMatch();
        if (Button(new Rect(877,524,269,60),"멀티플레이",Face.Highlight,26,Glyph.Spectate))
        { page=Page.Multiplayer; roomError=""; }
        if (Button(new Rect(600,602,269,46),"조작 방법",Face.Normal,24,Glyph.Help)) page=Page.Help;
        if (Button(new Rect(877,602,269,46),"경기 기록",Face.Normal,24,Glyph.Stats))
        { page=Page.Records; historyPage=0; confirming=false; }
        if (Button(new Rect(600,653,269,46),"소리 설정",Face.Normal,22,Glyph.Settings)) page=Page.Settings;
        MuteButton(new Rect(877,653,269,46));
    }

    void Menu()
    {
        if (page==Page.Menu) { TitleMenu(); return; }
        GUI.DrawTexture(new Rect(95,45,1090,630),note);
        Fill(new Rect(155,55,2,610),new Color(.85f,.35f,.3f,.4f));
        Text(new Rect(190,85,800,48),"ANTY     /     종이 위의 여섯 군체",29,Blue);
        Text(new Rect(185,138,900,122),"살아남는 법",94,Navy);
        if (termite) GUI.DrawTexture(new Rect(955,75,166,166),termite);
        Text(new Rect(700,545,475,65),"휠 드래그 이동   /   휠 확대·축소   /   가장자리 이동",20,Blue);
        {
            string[] help={
                "01   내 땅에서 드래그하고 돌아오면 개미가 출발합니다. 놓거나 Esc로 취소하세요.",
                "02   적 거점을 좌클릭하면 가장 가까운 본진이나 전초기지에서 자동으로 침공합니다.",
                "03   본진 함락 시 반경 12셀의 적 땅과 전초기지를 얻습니다. 모든 거점이 개미를 공유합니다.",
                "04   Space를 누르고 방향을 골라 놓거나 Q 개미, W 속도, E 길이로 강화하세요.",
                "05   30초마다 1·2·3으로 증강 선택, R로 다시 뽑기. 15초가 지나면 자동 선택됩니다.",
                "06   확장 개미만 적의 실선을 끊습니다. 침공선도 노출됩니다. 몸이 부딪히면 둘 다 죽습니다."
            };
            for (int i=0;i<help.Length;i++) Text(new Rect(190,255+i*44,980,40),help[i],24,Navy);
            if (Button(new Rect(190,545,250,65),"튜토리얼",Face.Confirm,25,Glyph.Play)) StartMatch(true);
            if (Button(new Rect(455,545,220,65),"뒤로",Face.Normal,23,Glyph.Back)) page=Page.Menu;
        }
    }

    static readonly string[] Names={
        "작은 한 걸음","긴 잉크","군체 보충","풍요로운 종이","채용 할인","흔적 사냥",
        "쾌속 행군","넓은 획","풍년","침략 보너스","긴급 보급","짧고 굵게",
        "대군체","방탄 잉크","장거리 질주","절단의 대가","반격 태세","사냥의 보상"
    };
    static string Clock(int tick) => $"{tick/1800:00}:{tick/30%60:00}";

    void Match()
    {
        string heading=Online ? "내 색상 "+TeamColors[localSeat] : "흰개미지옥";
        Text(new Rect(20,10,125,48),heading,Online?21:23,Paper);
        Text(new Rect(146,10,78,48),Clock(game.Ticks),22,Paper,true);
        Text(new Rect(224,10,76,48),LevelName(game.Level),20,Gold,true);
        Text(new Rect(305,10,375,48),$"생존 {game.Alive}/6   영토 {MyArea} ({100f*MyArea/game.Playable:0.0}%)",23,Paper);
        Text(new Rect(680,10,300,48),Guiding ? "튜토리얼   ·   시간 정지" : $"다음 증강  {30-game.Ticks/30%30}초",Guiding ? 22 : 26,Gold);
        SugarIcon(new Vector2(1020,33),44,SugarArt.Pile);
        Text(new Rect(1046,10,228,48),$"설탕 {(int)Me.Ink}  +{game.Rate(localSeat):0.0}/초",22,Gold);
        GUI.BeginGroup(Board);
        if (Event.current.type==EventType.Repaint)
        {
            DrawMap();
            foreach (var trip in game.Trips)
                if (!trip.IsRaid && trip.Player==localSeat) Preview(trip);
            Production();
        }
        GUI.EndGroup();
        if (Event.current.type==EventType.Repaint) DrawPaths();
        GUI.BeginGroup(Board);
        DrawBases();
        DrawImpacts();
        GUI.EndGroup();
        if (Event.current.type==EventType.Repaint) DrawAnts();
        for (int site=1;site<=6;site++)
            if (capturedUntil[site]>Time.time && fallingUntil[site]<=Time.time) CaptureEffect(site,Center(game.StartCell(site)));
        Roster();
        if (page==Page.Result) return;
        if (watching)
        {
            Text(new Rect(1000,114,260,36),"관전 중",34,Paper);
            if (Online)
            {
                ExitOnline();
                return;
            }
            if (Button(new Rect(1000,150,255,60),"다시 시작",Face.Highlight,23,Glyph.Replay)) StartMatch();
            if (Button(new Rect(1000,225,255,60),"메뉴",Face.Normal,23,Glyph.Home)) page=Page.Menu;
            return;
        }
        if (Me.Deadline>0)
        {
            DrawOffers();
            DrawHomeAlert(true);
            return;
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && !radial && !panning && !resumeAtTip && !Guiding;
        if (Online) ExitOnline();
        else if (Button(new Rect(1000,670,260,36),confirming?"다시 눌러 경기 중단":"메뉴로 돌아가기",confirming ? Face.Cancel : Face.Normal,18,Glyph.Home))
        {
            if (confirming)
            {
                history.Save();
                sound.StopMatch();
                page=Page.Menu;
                GUI.enabled=enabled;
                return;
            }
            confirming=true;
        }
        Text(new Rect(1000,116,265,38),$"대기 {MyIdle}/{game.Ants(localSeat)}   처치 {Me.Kills}   손실 {Me.Losses}",19,Paper);
        string[] actions={ $"{game.Ants(localSeat)} → {game.Ants(localSeat)+1}",
            $"{game.Speed(localSeat):0.#} → {game.Speed(localSeat)+1.5:0.#}",
            $"{game.Limit(localSeat)} → {game.Limit(localSeat)+4}" };
        for (int i=0;i<3;i++)
        {
            var item=(Upgrade)i;
            double price=game.Price(localSeat,item);
            float pop=Mathf.Sin(Mathf.Clamp01((boughtUntil[i]-Time.time)/.4f)*Mathf.PI);
            float pulse=Mathf.Clamp01(affordableUntil[i]-Time.time);
            Rect r=UpgradeRect(i);
            if (Button(r,"",Me.Ink>=price ? Face.Highlight : Face.Disabled)) Purchase(item);
            Icon(upgrades[i],new Vector2(r.x+42,r.center.y-5),69+pop*14+6*pulse);
            Text(new Rect(r.x+81,r.y+5,100,36),keys[i],23,Navy);
            SugarIcon(new Vector2(r.x+177,r.y+24),29);
            Text(new Rect(r.x+193,r.y+6,59,36),$"{price:0}",19,Navy);
            Text(new Rect(r.x+81,r.y+40,165,32),actions[i],20,Navy);
        }
        DrawInventory();
        GUI.enabled=enabled;
        if (Guiding) DrawTutorial();
        else DrawFooter();
        if (!panning && !resumeAtTip && (!Guiding || Drawing)) PenHud();
        DrawHomeAlert(false);
    }

    void DrawFooter()
    {
        Text(new Rect(20,664,960,48),resumeAtTip ? "그리던 선 끝으로 돌아가 이어 그리세요. 왼쪽 버튼을 놓으면 취소됩니다." :
            panning ? "지도 이동 중   ·   휠 버튼을 놓으면 멈춰요" : flash>Time.time ? notice :
            "드래그 확장   /   적 거점 클릭 침공   /   Space 강화   /   휠 드래그 이동   /   휠 확대·축소   /   Esc 취소",21,Paper);
    }

    void DrawPaths()
    {
        markers.Clear();
        foreach (var trip in game.Trips)
        {
            double left=trip.Progress;
            Vector2 ant=Center(trip.Path[0]);
            float heading=0;
            for (int i=1;i<trip.Path.Count;i++)
            {
                Cell a=trip.Path[i-1],b=trip.Path[i];
                double step=(trip.TimesForDisplay(i)-trip.TimesForDisplay(i-1))*trip.Velocity;
                Vector2 from=Center(a), to=Center(b);
                float portion=Mathf.Clamp01((float)(left/step));
                Vector2 front=Vector2.Lerp(from,to,portion);
                if (left>=0 && left<=step)
                {
                    ant=front;
                    heading=Mathf.Atan2(b.X-a.X,b.Y-a.Y)*Mathf.Rad2Deg;
                }
                left-=step;
                if (portion==0 && i%2!=0) continue;
                Vector2 end=portion>0 ? front : to;
                float width=Mathf.Clamp(Scale,4,9)*(portion>0 ? 1 : .65f);
                if (trip.IsRaid) Stroke(from,end,Navy,width+3,i);
                Stroke(from,end,Ink[trip.Player],width,i);
            }
            markers.Add((Board.position+ant,heading,trip.Player));
        }
        for (int id=1;id<=6;id++)
        {
            if (id==localSeat) continue;
            var sketch=game.Drawing(id);
            for (int j=1;j<sketch.Count;j+=2)
                Stroke(Center(sketch[j-1]),Center(sketch[j]),Color.Lerp(Ink[id],Paper,.25f),4,j);
        }
        if (Targeting && MyIdle>0 && game.RaidPath(hoverBase,localSeat) is { } line)
        {
            for (int i=1;i<line.Count;i+=3)
            {
                var from=Center(line[i-1]);
                var to=Center(line[i]);
                Stroke(from,to,Navy,6,i);
                Stroke(from,to,Gold,3,i);
            }
        }
        for (int i=1;i<MyDraft.Count;i++)
            Stroke(Center(MyDraft[i-1]),Center(MyDraft[i]),Ink[localSeat],Mathf.Max(4,Scale),i);
    }

    readonly System.Collections.Generic.List<(Vector2 position,float heading,int player)> markers=new();

    void DrawAnts()
    {
        // Compose the rotation in board space before applying the window scale and letterbox offset.
        Matrix4x4 saved=GUI.matrix;
        float size=Mathf.Clamp(Scale*7.5f,34,62);
        foreach (var marker in markers)
        {
            Vector2 p=marker.position;
            if (!Board.Contains(p)) continue;
            var frame=walk[(game.Ticks*9/30+marker.player)%4];
            GUI.matrix=saved*Matrix4x4.TRS(p,Quaternion.Euler(0,0,marker.heading),Vector3.one);
            GUI.DrawTexture(new Rect(-size/2,-size/2,size,size),frame);
            GUI.matrix=saved;
            Dot(p+new Vector2(0,size*.48f),6,Ink[marker.player]);
        }
    }

    void Preview(Trip trip)
    {
        Rasterize(trip.Preview,PaintPreview);
    }

    void PaintPreview(Cell cell)
    {
        if (game.Owner(cell)>=0) Dot(Center(cell),Scale,new Color(.1f,.4f,.9f,.16f));
    }
}
