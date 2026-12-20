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
    enum Page { Menu, Help, Records, Match, Result }
    Page page;
    Difficulty difficulty=Difficulty.Normal;
    static readonly Difficulty[] Levels={Difficulty.Easy,Difficulty.Normal,Difficulty.Hard};
    static Rect LevelRect(int index) => new(720+index*144,465,138,44);
    static string LevelName(Difficulty level) => level switch {
        Difficulty.Easy=>"쉬움", Difficulty.Normal=>"보통", _=>"어려움"
    };
    static readonly string[] TeamColors={"","파랑","빨강","초록","주황","보라","분홍"};
    Expansion game;
    Colony Me => game.Stats(1);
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
    Vector2 Center(Cell c) => Board.size*.5f + new Vector2(c.X+.5f-focus.x,focus.y-c.Y-.5f)*Scale;
    void ClampFocus()
    {
        Vector2 half=Board.size/(2*Scale);
        focus.x=Mathf.Clamp(focus.x,half.x,Width-half.x);
        focus.y=Mathf.Clamp(focus.y,half.y,Height-half.y);
    }

    void Pan(Mouse mouse)
    {
        float wheel=mouse.scroll.y.ReadValue();
        if (!Drawing && wheel!=0)
            magnification=Mathf.Clamp(magnification*Mathf.Pow(1.14f,Mathf.Sign(wheel)),Board.width/(Width*4f),2.86f);
        Vector2 delta=pointer-Board.center;
        Vector2 edge=Board.size*.5f-Vector2.one*(24/Zoom);
        Vector2 motion=new(Mathf.Sign(delta.x)*Mathf.Max(0,Mathf.Abs(delta.x)-edge.x),
            -Mathf.Sign(delta.y)*Mathf.Max(0,Mathf.Abs(delta.y)-edge.y));
        motion=Vector2.ClampMagnitude(motion*Zoom/24,1);
        focus+=motion*(Board.width*.6f/Scale*Time.deltaTime);
        ClampFocus();
        if (motion.sqrMagnitude>0) Hint(2,"화면 가장자리로 이동하고 휠로 확대·축소할 수 있어요.");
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
        if (Me.Deadline>0) Hint(5,"15초 안에 1 · 2 · 3으로 증강 선택! R은 금화를 써서 다시 뽑습니다.");
        else if (Me.Losses>0 || game.Area<50) Hint(6,"본진 함락, 개미 전멸, 24칸 미만이면 탈락합니다.");
        else if (game.Idle<game.Ants(1)) Hint(1,"돌아오면 내 땅이 됩니다. 지나간 실선을 적에게 들키지 마세요.");
        else if (Me.Ink>=70) Hint(3,"금화로 강화하세요. Q는 개미, W는 속도, E는 길이입니다.");
        if ((history.hints&16)==0)
            foreach (var trip in game.Trips)
                if (trip.Player!=1 && trip.Progress>1 && new Rect(Vector2.zero,Board.size).Contains(Center(trip.Path[0])))
                { Hint(4,"적의 실선을 끊으면 처치 보상 25 금화를 받습니다."); break; }
    }
    MatchHistory history;
    string matchId;
    int historyPage;
    bool confirming;

    void Records()
    {
        Fill(new Rect(95,55,1090,610),Paper);
        Text(new Rect(145,70,960,74),"내 경기 기록",52,Blue);
        int total=Mathf.Max(1,history.completed);
        Text(new Rect(145,150,1020,39),$"시작 {history.started}   결과 {history.completed}   승 {history.wins}   패 {history.completed-history.wins-history.draws}   무 {history.draws}   승률 {100f*history.wins/total:0.#}%    평균 {history.ranks/(float)total:0.#}위    최고 {history.best}위",24,Navy);
        Text(new Rect(145,190,1020,38),$"평균 생존 {history.seconds/total}초    최대 영토 {history.peak}    처치 {history.kills}    손실 {history.losses}    강화 Q {history.upgrades[0]} / W {history.upgrades[1]} / E {history.upgrades[2]}",23,Navy);
        int favorite=0;
        for (int i=1;i<18;i++) if (history.cards[i]>history.cards[favorite]) favorite=i;
        Text(new Rect(145,230,970,40),"자주 고른 증강    "+(history.cards[favorite]==0?"없음":Names[favorite]+" ×"+history.cards[favorite]),23,Blue);
        for (int i=0;i<6 && i+historyPage*6<history.recent.Count;i++)
        {
            var e=history.recent[i+historyPage*6];
            Text(new Rect(145,282+i*40,1010,37),$"{e.date}    {LevelName(e.difficulty)}    {e.outcome} {e.rank}위    {e.seconds}초    최대 {e.peak}    처치 {e.kills} / 손실 {e.losses}    MAP0{e.map}   {e.seed}",21,Navy);
        }
        if (Button(new Rect(145,540,165,58),"메뉴",Navy,Paper)) page=Page.Menu;
        if (historyPage>0 && Button(new Rect(330,540,130,58),"이전",Blue,Paper)) historyPage--;
        if ((historyPage+1)*6<history.recent.Count && Button(new Rect(470,540,130,58),"다음",Blue,Paper)) historyPage++;
        if (Button(new Rect(820,540,295,58),confirming?"한 번 더 눌러 삭제":"기록 초기화",Ink[2],Color.white))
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
    }

    void OnApplicationFocus(bool focused) { if (!focused) StopDrawing(); }

    void StartMatch()
    {
        matchSeed=seed==0 ? System.Environment.TickCount : seed;
        game=new Expansion(matchSeed,speed,maxLength,difficulty);
        elapsed=flash=0;
        BindCommands();
        matchId=history.Begin();
        magnification=1.45f;
        Cell home=game.StartCell(1);
        focus=new Vector2(home.X,home.Y);
        ClampFocus();
        Hint(0,"파란 땅에서 선을 그려 복귀하세요. 마지막 개미가 나가면 본진이 무방비가 됩니다.");
        watching=false;
        confirming=false;
        endTick=0;
        page=Page.Match;
        sound.SetTheme(AntyAudio.Theme.March);
        Paint();
        sound.Play(Cue.Send);
    }

    void Feedback(string message,Cue cue)
    {
        notice=message;
        flash=Time.time+1.1f;
        sound.Play(cue);
    }

    void Purchase(Upgrade item)
    {
        if (game.Buy(1,item)) Feedback("강화 완료",Cue.Buy);
        else Feedback("금화가 부족해요",Cue.Invalid);
    }

    void Pick(int slot)
    {
        Card card=Me.Option(slot);
        if (game.Choose(1,slot)) Feedback(Names[(int)card],Cue.Pick);
    }

    void Roll()
    {
        if (game.Reroll(1)) sound.Play(Cue.Offer);
        else Feedback("금화가 부족해요",Cue.Invalid);
    }

    void Update()
    {
        var k=Keyboard.current;
        if (page!=Page.Match)
        {
            sound.SetTheme(AntyAudio.Theme.Title);
            if (page==Page.Menu) SelectDifficulty(k,Mouse.current);
            if (k?.enterKey.wasPressedThisFrame==true) StartMatch();
            else if (k?.escapeKey.wasPressedThisFrame==true) page=Page.Menu;
            return;
        }
        bool protectedBefore=Me.Protected;
        int previous=game.Area, losses=Me.Losses, kills=Me.Kills, deadline=Me.Deadline;
        elapsed+=Time.deltaTime;
        while (elapsed>=1f/30 && !game.Finished)
        {
            game.Think();
            game.Tick();
            elapsed-=1f/30;
            if (!watching && (game.Finished || game.Ants(1)==0)) break;
        }
        if (revision!=game.Revision) Paint();
        sound.SetTheme(game.Alive<=2 || game.Ticks>=5400 ? AntyAudio.Theme.Final :
            game.Ticks>=1800 ? AntyAudio.Theme.Rush : AntyAudio.Theme.March);
        if (game.Finished || (!watching && game.Ants(1)==0))
        {
            if (!watching)
            {
                history.Record(matchId,matchSeed,game);
                finalArea=game.Area;
                endTick=game.Ticks;
            }
            page=Page.Result;
            if (Me.Losses>losses) sound.Play(Cue.Loss);
            sound.Play(game.Winner==1 ? Cue.Win : Cue.Out);
            return;
        }
        var mouse=Mouse.current;
        if (mouse!=null && Application.isFocused)
        {
            Vector2 raw=mouse.position.ReadValue();
            previousPointer=pointer;
            pointer=(new Vector2(raw.x,Screen.height-raw.y)-Margin)/Zoom;
            if (!radial && Board.Contains(pointer)) Pan(mouse);
        }
        if (watching) return;
        UpdateOffers();
        if (protectedBefore && !Me.Protected) shieldBreak=Time.time+1;
        Guide();
        if (deadline==0 && Me.Deadline!=0) sound.Play(Cue.Offer);
        if (deadline>0 && Me.Deadline==0) Feedback("증강 자동 선택",Cue.Pick);
        if (Me.Losses>losses) Feedback("개미를 잃었어요!",Cue.Loss);
        else if (Me.Kills>kills) Feedback("흔적 끊기 성공!",Cue.Hit);
        else if (game.Area>previous) sound.Play(Cue.Capture);
        if (HandleWheel(k)) return;
        if (k!=null)
        {
            if (k.qKey.wasPressedThisFrame) Purchase(Upgrade.Ant);
            if (k.wKey.wasPressedThisFrame) Purchase(Upgrade.Speed);
            if (k.eKey.wasPressedThisFrame) Purchase(Upgrade.Length);
            if (Me.Deadline>0)
            {
                if (k.digit1Key.wasPressedThisFrame) Pick(0);
                else if (k.digit2Key.wasPressedThisFrame) Pick(1);
                else if (k.digit3Key.wasPressedThisFrame) Pick(2);
                else if (k.rKey.wasPressedThisFrame) Roll();
            }
        }
        RouteInput(mouse);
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
            color.a=id<0 ? (border ? .68f : .16f) : (border ? .92f : .28f);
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

    bool Button(Rect r,string value,Color bg,Color fg,int size=23)
    {
        bool hover=r.Contains(Event.current.mousePosition);
        Fill(r,hover ? Color.Lerp(bg,Gold,.25f) : bg);
        Text(r,value,size,fg,true);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }

    static void Dot(Vector2 p,float size,Color color) =>
        Fill(new Rect(p.x-size/2,p.y-size/2,size,size),color);

    void OnGUI()
    {
        type ??= new GUIStyle(GUI.skin.label) { font=font, padding=new RectOffset(), wordWrap=false };
        Fill(new Rect(0,0,Screen.width,Screen.height),Navy);
        GUI.matrix=Matrix4x4.TRS(Margin,Quaternion.identity,new Vector3(Zoom,Zoom,1));
        if (page==Page.Menu || page==Page.Help) Menu();
        else if (page==Page.Records) Records();
        else if (page==Page.Result) Results();
        else Match();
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
        Fill(new Rect(588,450,570,255),new Color(1,.97f,.89f,.96f));
        Fill(new Rect(588,450,570,4),Navy);
        Text(new Rect(603,465,115,44),"AI 난이도",24,Navy);
        for (int i=0;i<Levels.Length;i++)
        {
            var level=Levels[i];
            bool selected=difficulty==level;
            var r=LevelRect(i);
            Fill(r,Navy);
            if (Button(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),
                LevelName(level),selected?Gold:Paper,Navy,25)) difficulty=level;
        }
        Fill(new Rect(605,530,546,60),Navy);
        if (Button(new Rect(600,524,546,60),"게임 시작    Enter",Blue,Color.white,34)) StartMatch();
        if (Button(new Rect(600,602,269,46),"조작 방법",Navy,Paper,25)) page=Page.Help;
        if (Button(new Rect(877,602,269,46),"경기 기록",Navy,Paper,25))
        { page=Page.Records; historyPage=0; confirming=false; }
        Text(new Rect(608,656,102,42),"배경 음악",21,Navy);
        sound.Music=GUI.HorizontalSlider(new Rect(708,670,145,26),sound.Music,0,1);
        Text(new Rect(892,656,86,42),"효과음",21,Navy);
        sound.Effects=GUI.HorizontalSlider(new Rect(984,670,145,26),sound.Effects,0,1);
    }

    void Menu()
    {
        if (page==Page.Menu) { TitleMenu(); return; }
        Fill(new Rect(95,55,1090,610),Paper);
        for (int y=115;y<650;y+=42) Fill(new Rect(95,y,1090,1),new Color(.38f,.6f,.74f,.2f));
        Fill(new Rect(155,55,2,610),new Color(.85f,.35f,.3f,.4f));
        Text(new Rect(190,85,800,48),"ANTY     /     종이 위의 여섯 군체",29,Blue);
        Text(new Rect(185,138,900,122),"살아남는 법",94,Navy);
        if (termite) GUI.DrawTexture(new Rect(955,75,166,166),termite);
        Text(new Rect(710,545,450,65),"휠 확대·축소   /   가장자리 이동",22,Blue);
        {
            string[] help={
                "01   파란 땅에서 드래그하고 돌아오면 개미가 출발합니다. 놓거나 Esc로 취소하세요.",
                "02   우클릭으로 내 본진에서 적 본진까지 연결하고 놓으세요. 침공은 땅을 얻지 못합니다.",
                "03   도착 시 대기 개미와 1대1 교환합니다. 방어가 0이거나 본진을 점령당하면 탈락합니다.",
                "04   Space를 누르고 방향을 골라 놓거나 Q 개미, W 속도, E 길이로 강화하세요.",
                "05   30초마다 1·2·3으로 증강 선택, R로 다시 뽑기. 15초가 지나면 자동 선택됩니다.",
                "06   확장 개미만 적의 실선을 끊습니다. 침공선도 노출됩니다. 몸이 부딪히면 둘 다 죽습니다."
            };
            for (int i=0;i<help.Length;i++) Text(new Rect(190,255+i*44,980,40),help[i],24,Navy);
            if (Button(new Rect(190,545,250,65),"시작",Blue,Color.white)) StartMatch();
            if (Button(new Rect(455,545,220,65),"뒤로",Navy,Paper)) page=Page.Menu;
        }
    }

    static readonly string[] Names={
        "작은 한 걸음","긴 잉크","군체 보충","풍요로운 종이","채용 할인","흔적 사냥",
        "쾌속 행군","넓은 획","풍년","침략 보너스","긴급 보급","짧고 굵게",
        "대군체","방탄 잉크","장거리 질주","절단의 대가","반격 태세","사냥의 보상"
    };
    static readonly string[] Descriptions={
        "속도 +2","최대 길이 +6","개미 +1","생산량 +10%","개미 가격 ×0.95","흔적 처치 +25 금화",
        "속도 +5","최대 길이 +15","생산량 +25%","빼앗은 칸당 +0.25","손실당 +50 금화","45% 이하 속도 +25%",
        "개미 +2","라운드당 흔적 방어 1회","75% 이상 속도 +35%","절단한 칸당 +0.3","손실 후 다음 속도 +50%","처치 시 개미 +1 / 15초"
    };
    static readonly string[] Tiers={"일반","희귀","전설"};
    static readonly Color[] Colors={Paper,new Color32(145,218,242,255),Gold};
    static string Clock(int tick) => $"{tick/1800:00}:{tick/30%60:00}";

    void Match()
    {
        Text(new Rect(20,10,280,48),$"흰개미지옥   {Clock(game.Ticks)}",27,Paper);
        Text(new Rect(213,10,90,48),LevelName(game.Level),20,Gold,true);
        Text(new Rect(305,10,375,48),$"생존 {game.Alive}/6   영토 {game.Area} ({100f*game.Area/game.Playable:0.0}%)",23,Paper);
        Text(new Rect(680,10,300,48),$"다음 증강  {30-game.Ticks/30%30}초",26,Gold);
        Icon(coin,new Vector2(1020,33),46);
        Text(new Rect(1046,10,228,48),$"금화 {(int)Me.Ink}  +{game.Rate(1):0.0}/초",22,Gold);
        GUI.BeginGroup(Board);
        if (Event.current.type==EventType.Repaint)
        {
            DrawMap();
            foreach (var trip in game.Trips)
                if (!trip.IsRaid && trip.Player==1) Preview(trip);
            Production();
        }
        GUI.EndGroup();
        if (Event.current.type==EventType.Repaint) DrawPaths();
        GUI.BeginGroup(Board);
        DrawBases();
        GUI.EndGroup();
        if (Event.current.type==EventType.Repaint) DrawAnts();
        Roster();
        if (watching)
        {
            Text(new Rect(1000,114,260,36),"관전 중",34,Paper);
            if (Button(new Rect(1000,150,255,60),"다시 시작",Gold,Navy)) StartMatch();
            if (Button(new Rect(1000,225,255,60),"메뉴",Paper,Navy)) page=Page.Menu;
            return;
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && !radial;
        if (Button(new Rect(1000,670,260,36),confirming?"다시 눌러 경기 중단":"메뉴로 돌아가기",Navy,Paper,19))
        {
            if (confirming)
            {
                history.Save();
                page=Page.Menu;
                GUI.enabled=enabled;
                return;
            }
            confirming=true;
        }
        if (Me.Deadline>0)
        {
            Text(new Rect(1000,120,265,42),$"증강 선택   {(Me.Deadline-game.Ticks+29)/30}초",27,Gold);
            for (int i=0;i<3;i++)
            {
                int card=(int)Me.Option(i),tier=card/6;
                Rect r=new(1000,174+i*126,260,115);
                if (Button(r,$"{i+1}    {Tiers[tier]}    {Names[card]}\n{Descriptions[card]}",Colors[tier],Navy,21))
                    Pick(i);
                if (termite) GUI.DrawTexture(new Rect(r.x+113,r.y+80,34,34),termite);
            }
            if (Button(new Rect(1000,558,260,68),$"      R   다시 뽑기  {Me.RollCost:0} 금화",Gold,Navy,20)) Roll();
            Icon(reroll,new Vector2(1028,592),48);
        }
        else
        {
            Text(new Rect(1000,116,265,38),$"대기 {game.Idle}/{game.Ants(1)}   처치 {Me.Kills}   손실 {Me.Losses}",19,Paper);
            string[] actions={ $"{game.Ants(1)} → {game.Ants(1)+1}",
                $"{game.Speed(1):0.#} → {game.Speed(1)+1.5:0.#}",
                $"{game.Limit(1)} → {game.Limit(1)+4}" };
            for (int i=0;i<3;i++)
            {
                var item=(Upgrade)i;
                double price=game.Price(1,item);
                if (affordable[i] && Time.time<affordableUntil[i]) Fill(new Rect(995,168+i*99,270,98),Color.white);
                Rect r=new(1000,173+i*99,260,88);
                if (Button(r,"",Me.Ink>=price ? Gold : Paper,Navy)) Purchase(item);
                Icon(upgrades[i],new Vector2(r.x+40,r.center.y),77);
                Text(new Rect(r.x+81,r.y+7,100,38),keys[i],24,Navy);
                Icon(coin,new Vector2(r.x+187,r.y+26),32);
                Text(new Rect(r.x+203,r.y+8,55,36),$"{price:0}",19,Navy);
                Text(new Rect(r.x+81,r.y+43,175,36),actions[i],21,Navy);
            }
            Text(new Rect(1000,475,260,40),Me.Protected?"방어막 충전됨":Me.Charged?"반격 준비됨":"보유 증강",24,Gold);
            int row=0;
            for (int i=0;i<18;i++)
                if (Me.Count((Card)i)>0)
                {
                    int col=row%2;
                Text(new Rect(1000+col*133,510+row/2*17,133,17),$"{Names[i]} ×{Me.Count((Card)i)}",15,Colors[i/6]);
                    row++;
                }
        }
        GUI.enabled=enabled;
        DrawFooter();
        PenHud();
    }

    void DrawFooter()
    {
        Text(new Rect(20,664,960,48),flash>Time.time ? notice :
            "좌클릭 확장   /   우클릭 본진 침공   /   Space 강화   /   휠 확대·축소   /   Esc 취소",22,Paper);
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
        for (int id=2;id<=6;id++)
        {
            var sketch=game.Drawing(id);
            for (int j=1;j<sketch.Count;j+=2)
                Stroke(Center(sketch[j-1]),Center(sketch[j]),Color.Lerp(Ink[id],Paper,.25f),4,j);
        }
        for (int id=1;id<=6;id++)
        {
            var line=game.RaidDraft(id);
            for (int i=1;i<line.Count;i+=2)
            {
                var from=Center(line[i-1]);
                var to=Center(line[i]);
                Stroke(from,to,Navy,8,i);
                Stroke(from,to,Ink[id],5,i);
            }
        }
        for (int i=1;i<game.Draft.Count;i++)
            Stroke(Center(game.Draft[i-1]),Center(game.Draft[i]),Blue,Mathf.Max(4,Scale),i);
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

    void Results()
    {
        Fill(new Rect(100,55,1080,610),Paper);
        string title=game.Winner==1?"최후의 군체":game.Alive==0 && game.Rank(1)==1?"무승부":game.Cause(1) switch
        {
            Defeat.Occupied=>"본진 점령당함", Defeat.Invaded=>"본진 함락",
            Defeat.NoAnts=>"개미 전멸", _=>"영토 부족"
        };
        if (termite) GUI.DrawTexture(new Rect(955,65,132,132),termite);
        Text(new Rect(155,85,980,100),$"{title}    /    {game.Rank(1)}위",66,Blue);
        Text(new Rect(155,188,990,62),$"생존 시간 {Clock(endTick)}     최대 영토 {Me.Peak}     최종 영토 {finalArea}     처치 {Me.Kills}     손실 {Me.Losses}",29,Navy);
        Text(new Rect(155,260,985,42),$"획득 증강    /    {LevelName(game.Level)}    /    MAP0{game.Template}    /    시드 {matchSeed}     /     {(game.Finished ? game.Winner==0 ? "공동 탈락" : $"승자 {TeamColors[game.Winner]}" : "경기 진행 중")}",24,Blue);
        int n=0;
        for (int i=0;i<18;i++)
            if (Me.Count((Card)i)>0)
            {
                Text(new Rect(155+n%3*320,315+n/3*33,315,33),$"{Names[i]} ×{Me.Count((Card)i)}",23,Navy);
                n++;
            }
        if (Button(new Rect(155,545,280,68),"다시 시작",Blue,Color.white,30)) StartMatch();
        else if (Button(new Rect(460,545,240,68),"메뉴",Navy,Paper)) page=Page.Menu;
        else if (!game.Finished && Button(new Rect(725,545,245,68),"관전",Gold,Navy))
        {
            watching=true;
            page=Page.Match;
        }
    }
}
