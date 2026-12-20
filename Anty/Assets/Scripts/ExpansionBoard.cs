using UnityEngine;
using UnityEngine.InputSystem;
using Anty;
using static Anty.Expansion;
using Cue = AntyAudio.Cue;

public sealed class ExpansionBoard : MonoBehaviour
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
    Expansion game;
    Colony Me => game.Stats(1);
    Texture2D paper;
    readonly Color32[] pixels = new Color32[Width*Height];
    readonly Cell[] labels = new Cell[7];
    readonly float[] grain = new float[Width*Height];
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
        if (game.Draft.Count==0 && wheel!=0)
            magnification=Mathf.Clamp(magnification*Mathf.Pow(1.14f,Mathf.Sign(wheel)),1,2.86f);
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
        if (Me.Deadline>0) Hint(5,"15초 안에 1 · 2 · 3으로 증강 선택! R은 잉크를 써서 다시 뽑습니다.");
        else if (Me.Losses>0 || game.Area<50) Hint(6,"개미가 없거나 영토가 24칸 미만이면 탈락합니다.");
        else if (game.Idle<game.Ants(1)) Hint(1,"돌아오면 내 땅이 됩니다. 지나간 실선을 적에게 들키지 마세요.");
        else if (Me.Ink>=70) Hint(3,"잉크로 강화하세요. Q는 개미, W는 속도, E는 길이입니다.");
        if ((history.hints&16)==0)
            foreach (var trip in game.Trips)
                if (trip.Player!=1 && trip.Progress>1 && new Rect(Vector2.zero,Board.size).Contains(Center(trip.Path[0])))
                { Hint(4,"적의 실선을 끊으면 처치 보상 25 잉크를 받습니다."); break; }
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
            Text(new Rect(145,282+i*40,1010,37),$"{e.date}    {e.outcome} {e.rank}위    {e.seconds}초    최대 {e.peak}    처치 {e.kills} / 손실 {e.losses}    MAP0{e.map}   {e.seed}",21,Navy);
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

    static readonly Rect Board = new(20,74,Width*4,Height*4);
    static float Zoom => Mathf.Min(Screen.width/1280f,Screen.height/720f);
    static Vector2 Margin => new((Screen.width-1280*Zoom)/2,(Screen.height-720*Zoom)/2);

    void Awake()
    {
        history=MatchHistory.Load();
        sound=gameObject.AddComponent<AntyAudio>();
        font=Resources.Load<Font>("Gaegu-Bold");
        paper=new Texture2D(Width,Height,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point};
        var random=new System.Random(239);
        for (int i=0;i<grain.Length;i++) grain[i]=(float)random.NextDouble()*.045f;
    }

    void OnDestroy() => Destroy(paper);
    void OnApplicationFocus(bool focused) { if (!focused) game?.Cancel(); }

    void StartMatch()
    {
        matchSeed=seed==0 ? System.Environment.TickCount : seed;
        game=new Expansion(matchSeed,speed,maxLength);
        elapsed=flash=0;
        matchId=history.Begin();
        magnification=1.45f;
        Cell home=game.StartCell(1);
        focus=new Vector2(home.X,home.Y);
        ClampFocus();
        Hint(0,"내 파란 땅을 눌러 밖으로 선을 그리고 다시 돌아오세요.");
        watching=false;
        confirming=false;
        endTick=0;
        page=Page.Match;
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
        else Feedback("잉크가 부족해요",Cue.Hit);
    }

    void Pick(int slot)
    {
        Card card=Me.Option(slot);
        if (game.Choose(1,slot)) Feedback(Names[(int)card],Cue.Pick);
    }

    void Roll()
    {
        if (game.Reroll(1)) sound.Play(Cue.Offer);
        else Feedback("잉크가 부족해요",Cue.Hit);
    }

    void Update()
    {
        var k=Keyboard.current;
        if (page!=Page.Match)
        {
            if (k?.enterKey.wasPressedThisFrame==true) StartMatch();
            else if (k?.escapeKey.wasPressedThisFrame==true) page=Page.Menu;
            return;
        }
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
        if (game.Finished || (!watching && game.Ants(1)==0))
        {
            if (!watching)
            {
                history.Record(matchId,matchSeed,game);
                finalArea=game.Area;
                endTick=game.Ticks;
            }
            page=Page.Result;
            sound.Play(game.Winner==1 ? Cue.Win : Cue.Out);
            return;
        }
        var mouse=Mouse.current;
        if (mouse!=null && Application.isFocused)
        {
            Vector2 raw=mouse.position.ReadValue();
            pointer=(new Vector2(raw.x,Screen.height-raw.y)-Margin)/Zoom;
            if (Board.Contains(pointer)) Pan(mouse);
        }
        if (watching) return;
        Guide();
        if (deadline==0 && Me.Deadline!=0) sound.Play(Cue.Offer);
        if (Me.Losses>losses) Feedback("개미를 잃었어요!",Cue.Loss);
        else if (Me.Kills>kills) Feedback("흔적 끊기 성공!",Cue.Hit);
        else if (game.Area>previous) sound.Play(Cue.Capture);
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
        if (!Application.isFocused || mouse==null || k?.escapeKey.wasPressedThisFrame==true)
        { game.Cancel(); return; }
        if (!Board.Contains(pointer)) { game.Cancel(); return; }
        Vector2 offset=(pointer-Board.center)/Scale;
        Cell cell=new(Mathf.FloorToInt(focus.x+offset.x),Mathf.FloorToInt(focus.y-offset.y));
        if (mouse.leftButton.wasPressedThisFrame)
        {
            confirming=false;
            game.Begin(cell);
            if (game.Draft.Count>0) sound.Play(Cue.Pen);
            else Feedback(game.Idle==0 ? "대기 개미가 없어요" : "파란 영토에서 시작하세요",Cue.Hit);
        }
        if (!mouse.leftButton.isPressed) { game.Cancel(); return; }
        int idle=game.Idle;
        bool drawing=game.Draft.Count>0;
        game.Drag(cell);
        if (game.Idle<idle) sound.Play(Cue.Send);
        else if (drawing && game.Draft.Count==0) Feedback("경로 취소 · 장애물, 길이와 교차 확인",Cue.Hit);
    }

    void Paint()
    {
        revision=game.Revision;
        for (int i=pixels.Length-1;i>=0;i--)
        {
            Cell cell=new(i%Width,i/Width);
            int id=game.Owner(cell);
            if (id<0) { pixels[i]=Navy; continue; }
            Color color=Paper;
            if (id>0)
            {
                labels[id]=cell;
                bool border=cell.X==0 || cell.Y==0 || cell.X==Width-1 || cell.Y==Height-1 ||
                    game.Owner(new Cell(cell.X-1,cell.Y))!=id || game.Owner(new Cell(cell.X+1,cell.Y))!=id ||
                    game.Owner(new Cell(cell.X,cell.Y-1))!=id || game.Owner(new Cell(cell.X,cell.Y+1))!=id;
                color=Color.Lerp(Paper,Ink[id],border ? .98f : (cell.X+cell.Y*2)%9==0 ? .53f : .38f);
            }
            else if (cell.X%6==0 && cell.Y%6==0) color=Color.Lerp(Paper,Navy,.09f);
            pixels[i]=Color.Lerp(color,Navy,grain[i]);
        }
        paper.SetPixels32(pixels);
        paper.Apply(false);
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

    static void Ant(Vector2 p,float size,Color color)
    {
        for (int i=-1;i<=1;i++)
        {
            Vector2 body=p+new Vector2(i*size,0);
            float radius=size*(i==-1?1.32f:i==0?.75f:1);
            Dot(body,radius*.86f,color);
            Fill(new Rect(body.x-radius*.5f,body.y-radius*.28f,radius,radius*.56f),color);
            for (int sign=-1;sign<=1;sign+=2)
            {
                Dot(p+new Vector2(i*size*1.12f,sign*size*.54f),size*.31f,color);
                Dot(p+new Vector2(i*size*1.28f,sign*size*.79f),size*.31f,color);
            }
        }
        Dot(p+new Vector2(size*1.43f,-size*.52f),size*.27f,color);
        Dot(p+new Vector2(size*1.64f,-size*.72f),size*.27f,color);
        Dot(p+new Vector2(size*1.15f,-size*.14f),size*.3f,Paper);
    }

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

    void Menu()
    {
        Fill(new Rect(95,55,1090,610),Paper);
        for (int y=115;y<650;y+=42) Fill(new Rect(95,y,1090,1),new Color(.38f,.6f,.74f,.2f));
        Fill(new Rect(155,55,2,610),new Color(.85f,.35f,.3f,.4f));
        Text(new Rect(190,85,800,48),"ANTY     /     종이 위의 여섯 군체",29,Blue);
        Text(new Rect(185,138,900,122),page==Page.Menu?"흰개미지옥":"살아남는 법",94,Navy);
        for (int i=0;i<6;i++) Ant(new Vector2(756+i*63,200+Mathf.Sin(Time.time*2+i)*13),13,Ink[i+1]);
        if (page==Page.Menu)
        {
            Text(new Rect(190,270,950,50),"파란 영토에서 선을 그려 다시 파랑으로 돌아오세요.",34,Navy);
            Text(new Rect(190,317,950,50),"개미가 무사히 돌아오면 선 안의 땅이 내 것이 됩니다.",30,Navy);
            if (Button(new Rect(190,414,310,76),"게임 시작   Enter",Blue,Color.white,35)) StartMatch();
            if (Button(new Rect(520,414,250,76),"조작 방법",Navy,Paper,30)) page=Page.Help;
            if (Button(new Rect(790,414,245,76),"경기 기록",Blue,Paper,30))
            { page=Page.Records; historyPage=0; confirming=false; }
            Text(new Rect(190,535,150,45),"배경 음악",25,Navy);
            sound.Music=GUI.HorizontalSlider(new Rect(330,550,220,28),sound.Music,0,1);
            Text(new Rect(625,535,130,45),"효과음",25,Navy);
            sound.Effects=GUI.HorizontalSlider(new Rect(750,550,220,28),sound.Effects,0,1);
            Text(new Rect(190,598,950,38),"휠로 확대·축소   /   화면 가장자리 이동   /   어두운 장애물을 피해 선을 그리세요.",23,Blue);
        }
        else
        {
            string[] help={
                "01   파란 땅에서 드래그하고 돌아오면 개미가 출발합니다. 놓거나 Esc로 취소하세요.",
                "02   점선은 안전합니다. 적의 실선을 가로지르면 적이 죽고, 정면충돌은 둘 다 죽습니다.",
                "03   점령으로 땅이 잘리면 가장 큰 조각만 남습니다. 출발점과 도착점을 지키세요.",
                "04   잉크로 Q 개미, W 속도, E 길이를 강화하세요. 땅이 넓을수록 생산량이 늘어납니다.",
                "05   30초마다 1·2·3으로 증강 선택, R로 다시 뽑기. 15초가 지나면 자동 선택됩니다.",
                "06   개미가 없거나 영토가 24칸 미만이면 탈락합니다. 마지막 군체가 승리합니다."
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
        "속도 +2","최대 길이 +6","개미 +1","생산량 +10%","개미 가격 ×0.95","흔적 처치 +25 잉크",
        "속도 +5","최대 길이 +15","생산량 +25%","빼앗은 칸당 +0.25","손실당 +50 잉크","45% 이하 속도 +25%",
        "개미 +2","라운드당 흔적 방어 1회","75% 이상 속도 +35%","절단한 칸당 +0.3","손실 후 다음 속도 +50%","처치 시 개미 +1 / 15초"
    };
    static readonly string[] Tiers={"일반","희귀","전설"};
    static readonly Color[] Colors={Paper,new Color32(145,218,242,255),Gold};
    static string Clock(int tick) => $"{tick/1800:00}:{tick/30%60:00}";

    void Match()
    {
        Text(new Rect(20,10,280,48),$"흰개미지옥   {Clock(game.Ticks)}",27,Paper);
        Text(new Rect(305,10,375,48),$"생존 {game.Alive}/6   영토 {game.Area} ({100f*game.Area/game.Playable:0.0}%)",23,Paper);
        Text(new Rect(680,10,300,48),$"다음 증강  {30-game.Ticks/30%30}초",26,Gold);
        Text(new Rect(1000,10,270,48),$"잉크 {(int)Me.Ink}  +{game.Rate(1):0.0}/초",22,Gold);
        GUI.BeginGroup(Board);
        Vector2 size=Board.size/Scale;
        GUI.DrawTextureWithTexCoords(new Rect(Vector2.zero,Board.size),paper,
            new Rect((focus.x-size.x/2)/Width,(focus.y-size.y/2)/Height,size.x/Width,size.y/Height));
        if (Event.current.type==EventType.Repaint) DrawPaths();
        for (int id=1;id<=6;id++)
        {
            if (game.Ants(id)==0) continue;
            Vector2 p=Center(labels[id]);
            Rect r=new(p.x-10,p.y+3,25,24);
            Fill(r,Ink[id]);
            Text(r,id.ToString(),21,Color.white,true);
        }
        GUI.EndGroup();
        if (watching)
        {
            Text(new Rect(1000,80,260,50),"관전 중",34,Paper);
            if (Button(new Rect(1000,150,255,60),"다시 시작",Gold,Navy)) StartMatch();
            if (Button(new Rect(1000,225,255,60),"메뉴",Paper,Navy)) page=Page.Menu;
            return;
        }
        Text(new Rect(1000,70,260,45),$"파랑  1    대기 {game.Idle}/{game.Ants(1)}",25,Paper);
        if (Button(new Rect(1000,670,260,36),confirming?"다시 눌러 경기 중단":"메뉴로 돌아가기",Navy,Paper,19))
        {
            if (confirming)
            {
                history.Save();
                page=Page.Menu;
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
                Ant(new Vector2(r.x+130,r.y+96),4,Navy);
            }
            if (Button(new Rect(1000,558,260,68),$"R   다시 뽑기   {Me.RollCost:0}",Gold,Navy)) Roll();
        }
        else
        {
            Text(new Rect(1000,116,265,38),$"처치 {Me.Kills}    손실 {Me.Losses}",23,Paper);
            string[] actions={ $"Q   개미 추가   {game.Ants(1)} → {game.Ants(1)+1}",
                $"W   속도   {game.Speed(1):0.#} → {game.Speed(1)+1.5:0.#}",
                $"E   길이   {game.Limit(1)} → {game.Limit(1)+4}" };
            for (int i=0;i<3;i++)
            {
                var item=(Upgrade)i;
                double price=game.Price(1,item);
                if (Button(new Rect(1000,173+i*99,260,88),actions[i]+$"\n{price:0} 잉크",
                    Me.Ink>=price ? Gold : Paper,Navy,23)) Purchase(item);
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
        Fill(new Rect(20,662,960,6),new Color(.32f,.38f,.44f));
        Fill(new Rect(20,662,960*(float)(game.Remaining/game.Limit(1)),6),Gold);
        Text(new Rect(20,671,960,42),flash>Time.time ? notice :
            $"남은 길이 {game.Remaining:0}     /     파란 땅에서 드래그 후 복귀     /     실선 공격 · 점선 안전     /     Esc 취소",23,Paper);
        if (game.Draft.Count>0)
        {
            Rect r=new(Mathf.Min(919,pointer.x+13),pointer.y-32,58,28);
            Fill(r,Navy);
            Text(r,$"{game.Remaining:0}",21,game.Remaining<10 ? Gold : Paper,true);
        }
    }

    void DrawPaths()
    {
        foreach (var trip in game.Trips)
        {
            if (trip.Player==1) Preview(trip);
            double left=trip.Progress;
            Vector2 ant=Center(trip.Path[0]);
            for (int i=1;i<trip.Path.Count;i++)
            {
                Cell a=trip.Path[i-1],b=trip.Path[i];
                double step=Cell.Distance(a,b);
                if (left>=0 && left<=step) ant=Vector2.Lerp(Center(a),Center(b),(float)(left/step));
                left-=step;
                if (left>=0 || i%2==0) Dot(Center(b),left>=0 ? Scale+.5f : Scale*.65f,Ink[trip.Player]);
            }
            Dot(ant,16,Paper);
            Ant(ant,5,Navy);
        }
        for (int id=2;id<=6;id++)
        {
            var sketch=game.Drawing(id);
            for (int j=0;j<sketch.Count;j++)
                Dot(Center(sketch[j]),j%3==0?5:2,Color.Lerp(Ink[id],Paper,.33f));
        }
        foreach (var cell in game.Draft) Dot(Center(cell),Scale+.5f,Blue);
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
        string title=game.Winner==1?"최후의 군체":game.Finished && game.Winner==0?"무승부":"군체 탈락";
        Text(new Rect(155,85,980,100),$"{title}    /    {game.Rank(1)}위",66,Blue);
        Text(new Rect(155,188,990,62),$"생존 시간 {Clock(endTick)}     최대 영토 {Me.Peak}     최종 영토 {finalArea}     처치 {Me.Kills}     손실 {Me.Losses}",29,Navy);
        Text(new Rect(155,260,985,42),$"획득 증강    /    MAP0{game.Template}    /    시드 {matchSeed}     /     {(game.Finished ? game.Winner==0 ? "공동 탈락" : $"승자 {game.Winner}번" : "경기 진행 중")}",24,Blue);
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
