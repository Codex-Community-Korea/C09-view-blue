using UnityEngine;
using UnityEngine.InputSystem;
using Anty;
using static Anty.Expansion;
using Cue = AntyAudio.Cue;

public sealed partial class ExpansionBoard
{
    bool radial;
    Vector2 radialCenter, previousPointer;
    int selection=-1, hoverBase;
    readonly float[] launchPulse=new float[7], affordableUntil=new float[3];
    readonly bool[] affordable=new bool[3];
    readonly string[] keys={"Q 개미","W 속도","E 길이"};
    readonly string[] directions={"오른쪽","우하단","아래","좌하단","왼쪽","좌상단","위","우상단"};
    readonly Cell[] coins=new Cell[3];
    int coinCount, coinSecond;
    bool siteChanged, repelled;
    bool Drawing => MyDraft.Count>0;
    bool Targeting => !Guiding && !watching && !radial && !Drawing && !penDown &&
        game.SiteOwner(hoverBase)>0 && game.SiteOwner(hoverBase)!=localSeat;

    string SiteName(int site) => game.IsOutpost(site) ? "전초기지" : "본진";

    void BindCommands()
    {
        radial=panning=resumeAtTip=waitForRelease=false;
        hoverBase=coinCount=coinSecond=0;
        BindEffects();
        System.Array.Clear(capturedUntil,0,capturedUntil.Length);
        System.Array.Clear(boughtUntil,0,boughtUntil.Length);
        System.Array.Clear(affordable,0,3);
        System.Array.Clear(affordableUntil,0,3);
        System.Array.Clear(launchPulse,0,7);
        game.Launched+=t=>
        {
            launchPulse[t.IsRaid ? t.Source : t.Player]=Time.time+.38f;
            if (t.Target==localSeat) sound.Play(Cue.Invasion);
            if (t.Player==localSeat && !t.IsRaid)
            {
                tutorial?.Launched();
                sound.Play(MyIdle==1 ? Cue.Deploy : Cue.CloseLoop);
            }
            Trace($"P{t.Player} #{t.Serial} {(t.IsRaid ? "raid" : "expand")} target={t.Target} speed={t.Velocity:F2} eta={t.Arrival:F3}");
        };
        game.SiteCaptured+=(site,old,owner)=>
        {
            if (site==old)
            {
                Fall(site);
                if (old==localSeat || watching) sound.Play(Cue.BaseFall);
            }
            float reveal=Mathf.Max(Time.time,fallingUntil[site]);
            launchPulse[site]=reveal+.38f;
            capturedUntil[site]=owner==localSeat ? reveal+1.6f : 0;
            if (owner==localSeat || old==localSeat) siteChanged=true;
            if (owner==localSeat) Feedback("전초기지 확보 · 주변 영토 획득",site==old ? Cue.Capture : Cue.Claim);
            else if (old==localSeat && site!=1) Feedback("전초기지를 빼앗겼어요",Cue.BaseHit);
        };
        game.BaseResolved+=(time,id,defense,count,pairs)=>
        {
            if (id==localSeat && pairs>0 && count==pairs && game.Ants(localSeat)>0) repelled=true;
            else if (pairs>0 && (id==localSeat || watching)) sound.Play(Cue.BaseHit);
            Trace($"P{id} arrival={time:F3} defense={defense} raids={count} exchanges={pairs}");
        };
        game.Eliminated+=(id,cause)=>
        {
            if (id!=localSeat && game.Alive>2 && game.Ants(localSeat)>0 && game.SiteOwner(id)!=localSeat)
                sound.Play(Cue.RivalOut,.7f);
            Trace($"P{id} eliminated={cause}");
        };
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    void Trace(string message)
    {
        if (logCommands) Debug.Log($"[Anty {matchSeed} tick {game.Ticks}] {message}");
    }
    [SerializeField] bool logCommands;

    void StopDrawing()
    {
        EndPen();
        radial=panning=resumeAtTip=false;
        hoverBase=0;
    }

    void UpdateOffers()
    {
        for (int i=0;i<3;i++)
        {
            bool now=Me.Ink>=game.Price(localSeat,(Upgrade)i);
            if (now && !affordable[i]) affordableUntil[i]=Time.time+1;
            affordable[i]=now;
        }
    }

    bool HandleWheel(Keyboard k)
    {
        if (k==null || !Application.isFocused || k.escapeKey.wasPressedThisFrame)
        {
            if (Drawing || radial) sound.Play(Cue.Cancel);
            StopDrawing();
            return true;
        }
        if (k.spaceKey.wasPressedThisFrame && !Drawing && Board.Contains(pointer))
        {
            radial=true;
            openedAt=Time.time;
            selection=-1;
            float half=WheelSize*.5f;
            radialCenter=new Vector2(Mathf.Clamp(pointer.x,Board.x+half,Board.xMax-half),
                Mathf.Clamp(pointer.y,Board.y+half,Board.yMax-half));
            wheelOrigin=pointer;
        }
        if (!radial) return false;
        int next=(pointer-wheelOrigin).sqrMagnitude<36 ? -1 : WheelChoice(pointer-radialCenter);
        if (next!=selection && next>=0) sound.Play(Cue.Hover,.5f);
        selection=next;
        if (!k.spaceKey.isPressed)
        {
            radial=false;
            if (selection>=0 && k.spaceKey.wasReleasedThisFrame) Purchase((Upgrade)selection);
        }
        return true;
    }
    Vector2 wheelOrigin;

    void RouteInput(Mouse mouse)
    {
        if (mouse==null || !Board.Contains(pointer))
        {
            if (Drawing) sound.Play(Cue.Cancel);
            StopDrawing();
            return;
        }
        Cell cell=PointerCell();
        hoverBase=Drawing ? 0 : HoveredBase(cell);
        if (mouse.leftButton.wasPressedThisFrame)
        {
            confirming=false;
            if (Targeting)
            {
                if (Online) { room.Submit(Order.Raid,hoverBase); return; }
                if (game.Invade(hoverBase)) Feedback($"{TeamColors[game.SiteOwner(hoverBase)]} {SiteName(hoverBase)} 침공!",Cue.RaidLaunch);
                else Feedback(MyIdle==0 ? "대기 개미가 없어요" : "침공 경로가 없어요",MyIdle==0 ? Cue.NoAnt : Cue.InvalidPath);
                return;
            }
            if (Online) { NetworkPen(mouse,cell); return; }
            game.Begin(cell);
            if (MyDraft.Count>0) sound.Play(Cue.PenDown);
            else if (game.BlockedAt.HasValue) InvalidStroke();
            else Feedback(MyIdle==0 ? "대기 개미가 없어요" : "파란 영토에서 시작하세요",MyIdle==0 ? Cue.NoAnt : Cue.InvalidPath);
        }
        if (Online) { NetworkPen(mouse,cell); return; }
        if (!mouse.leftButton.isPressed)
        {
            if (Drawing) sound.Play(Cue.Cancel);
            game.Cancel();
            return;
        }
        int idle=MyIdle;
        bool drawing=MyDraft.Count>0;
        double danger=game.Limit(localSeat)*.1;
        bool safe=PenLeft>danger;
        game.Drag(cell);
        if (drawing && !Drawing && MyIdle==idle) InvalidStroke();
        else if (Drawing && safe && PenLeft<=danger) sound.Play(Cue.Danger);
    }

    void InvalidStroke()
    {
        if (game.BlockedAt.HasValue) Feedback("장애물에는 선을 그릴 수 없어요",Cue.InvalidPath);
        else if (game.ExceededLimit) Feedback("경로 취소 · 최대 길이를 넘었어요",Cue.Limit);
        else Feedback("경로 취소 · 선이 겹치지 않게 그려 보세요",Cue.InvalidPath);
        if (tutorial==null) return;
        tutorial.InvalidStroke(game.BlockedAt,game.ExceededLimit);
        if (tutorial.Talking) OpenDialogue();
    }

    int HoveredBase(Cell cell)
    {
        for (int id=1;id<=6;id++)
        {
            if (game.SiteOwner(id)==0) continue;
            Vector2 p=Center(game.StartCell(id))+Board.position;
            if (!Board.Contains(p)) continue;
            var banner=FlagRect(p);
            var cloth=new Rect(banner.x+.17f*banner.width,banner.y+.22f*banner.height,
                .71f*banner.width,.68f*banner.height);
            if (cloth.Contains(pointer) || Square(p,NestSize*.64f).Contains(pointer)) return id;
        }
        return game.BaseAt(cell);
    }

    Cell PointerCell()
    {
        Vector2 offset=(pointer-Board.center)/Scale;
        return new Cell(Mathf.FloorToInt(focus.x+offset.x),Mathf.FloorToInt(focus.y-offset.y));
    }

    void DrawBases()
    {
        for (int id=1;id<=6;id++)
        {
            int owner=game.SiteOwner(id);
            if (DrawFall(id) || owner==0) continue;
            bool post=game.IsOutpost(id);
            Vector2 p=Center(game.StartCell(id));
            if (!new Rect(Vector2.zero,Board.size).Contains(p)) continue;
            Color ink=Ink[owner];
            int idle=game.Available(owner);
            float pulse=Mathf.Max(0,launchPulse[id]-Time.time);
            if (pulse>0)
                for (int j=0;j<12;j++)
                    Dot(p+new Vector2(Mathf.Cos(j*Mathf.PI/6),Mathf.Sin(j*Mathf.PI/6))*(32-pulse*56),4,ink);
            float size=NestSize;
            var banner=FlagRect(p);
            if (!flags[owner].IsCreated()) TintFlag(owner);
            Icon(nest,p+Vector2.up*(size*.08f),post ? size*.76f : size);
            Icon(flags[owner],banner.center,banner.width);
            if (idle>0) Icon(walk[1],p+new Vector2(-.27f,.14f)*size,size*.48f);
            if (Targeting && hoverBase==id)
                Icon(target,p,size*(1.15f+.07f*Mathf.Sin(Time.time*7)));
            float y=Mathf.Max(2,banner.y+banner.height*.23f-28);
            float w=post ? 96 : 50;
            var count=new Rect(p.x-w/2,y,w,25);
            Fill(count,Navy);
            Fill(new Rect(count.x,count.yMax-3,count.width,3),ink);
            Text(count,post ? $"전초기지 {idle}" : owner==localSeat?$"{idle}/{game.Ants(localSeat)}":idle.ToString(),post?16:20,idle==0?Gold:Paper,true);
            if (idle==0)
            {
                var warning=new Rect(p.x-41,p.y+size*.32f,82,25);
                Fill(warning,Navy);
                Icon(exposed,new Vector2(warning.x+15,warning.center.y),30);
                Text(new Rect(warning.x+27,warning.y,53,25),"무방비",16,Gold,true);
            }
            if (game.Stats(owner).Protected) Icon(shield,new Vector2(count.xMax+16,count.center.y),34);
        }
    }

    void Roster()
    {
        for (int id=1;id<=6;id++)
        {
            var r=new Rect(994+(id-1)%3*90,58+(id-1)/3*29,89,27);
            int idle=game.Available(id);
            bool alive=game.Ants(id)>0;
            if (!flags[id].IsCreated()) TintFlag(id);
            Icon(flags[id],new Vector2(r.x+16,r.center.y-1),39);
            Text(new Rect(r.x+32,r.y,r.width-32,r.height),!alive?"탈락":idle==0?"무방비 0":$"대기 {idle}",16,
                !alive?Color.gray:idle==0?Gold:Paper,true);
        }
    }

    void DrawHomeAlert(bool modal)
    {
        int attackers=game.HomeAttackers(localSeat);
        if (attackers==0) return;
        Vector2 home=Board.position+Center(game.StartCell(localSeat));
        bool offscreen=!Board.Contains(home);
        Vector2 direction=home-Board.center;
        const float w=318, h=83;
        Rect r=new(0,0,w,h);
        if (modal) r.center=new Vector2(640,52);
        else
        {
            Vector2 point=home-Vector2.up*(NestSize+61);
            if (offscreen)
            {
                // Project from the camera through the nest to the safe edge of the HUD.
                Vector2 bounds=(Board.size-r.size)*.5f-Vector2.one*5;
                point=Board.center+direction/Mathf.Max(Mathf.Abs(direction.x)/bounds.x,Mathf.Abs(direction.y)/bounds.y);
            }
            else if (point.y-h*.5f<Board.y) point=home+Vector2.up*(NestSize*.5f+60);
            r.center=point;
            r.x=Mathf.Clamp(r.x,Board.x+5,Board.xMax-w-5);
            r.y=Mathf.Clamp(r.y,Board.y+5,Board.yMax-h-5);
        }
        Fill(r,Navy);
        Fill(new Rect(r.x,r.y,6,h),Ink[2]);
        Fill(new Rect(r.x+6,r.y,w-6,3),Color.Lerp(Ink[2],Gold,.45f+.4f*Mathf.Sin(Time.time*6)));
        Text(new Rect(r.x+16,r.y+4,105,44),"본진 침공",23,Paper,true);
        Text(new Rect(r.x+120,r.y+3,138,47),$"적 {attackers}마리",32,Gold,true);
        Text(new Rect(r.x+18,r.y+45,236,32),$"아군 대기 {MyIdle}마리",21,Paper,true);
        Vector2 arrow=r.center+Vector2.right*124;
        Vector2 aim=offscreen ? direction : home-arrow;
        var matrix=GUI.matrix;
        // Rotate in board coordinates first so letterboxing and zoom apply only once.
        var rotation=Quaternion.Euler(0,0,Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg);
        GUI.matrix=matrix*Matrix4x4.TRS(arrow,rotation,Vector3.one);
        Fill(new Rect(-15,-3,26,6),Gold);
        for (int i=0;i<14;i++)
            Fill(new Rect(1+i,-14+i,2,28-2*i),Gold);
        GUI.matrix=matrix;
    }

    void PenHud()
    {
        var incoming=game.Threat(localSeat);
        if (radial)
        {
            DrawWheel();
            if (incoming==null) return;
        }
        if (!Board.Contains(pointer) && incoming==null) return;
        Vector2 p=pointer;
        double remaining=PenLeft;
        float ratio=Mathf.Clamp01((float)(remaining/game.Limit(localSeat)));
        Color ring=ratio<=.1f?Ink[2]:ratio<=.3f?Gold:Ink[localSeat];
        if (Drawing) DrawGauge(p,ratio,ring);
        string label=$"대기 {MyIdle}";
        if (Drawing)
        {
            label=$"{(ratio<=.1f?"! ":"")}남은 길이 {remaining:0.#}";
            if (MyIdle==1) label+="\n출격하면 본진 무방비";
        }
        else if (Targeting)
        {
            double duration=game.RaidDuration(hoverBase,localSeat);
            label=MyIdle==0 ? "대기 개미가 없어요" : double.IsInfinity(duration) ? "침공 경로 없음" :
                $"{SiteName(game.RaidSource(hoverBase,localSeat))} → {TeamColors[game.SiteOwner(hoverBase)]} {SiteName(hoverBase)} · {duration:0.0}초";
            if (MyIdle==1) label+="\n출격하면 본진 무방비";
        }
        else
        {
            if (incoming==null)
            {
                if (hoverBase>0) return;
                string choices="";
                for (int i=0;i<3;i++)
                    if (affordable[i] && Time.time<affordableUntil[i]) choices+=keys[i][0]+" ";
                if (choices!="")
                {
                    Bubble(p,"강화 가능",choices.Trim()+"  ·  Space",false);
                    return;
                }
            }
        }
        if (incoming!=null && game.HomeAttackers(localSeat)==0)
        {
            var origin=Center(incoming.Path[0])-Center(incoming.Path[^1]);
            int sector=(Mathf.RoundToInt(Mathf.Atan2(origin.y,origin.x)*4/Mathf.PI)+8)%8;
            Bubble(p,$"{SiteName(incoming.Destination)} 침공!",
                $"{directions[sector]} · 방어 {MyIdle} · {incoming.Arrival-game.Ticks/30.0:0.0}초",true);
            if (!Drawing) return;
        }
        float w=Targeting?310:label.Length<7?74:256,h=label.Contains("\n")?54:29;
        var r=new Rect(Mathf.Clamp(p.x+(p.x>previousPointer.x? -w-24:24),Board.x,Board.xMax-w),
            Mathf.Clamp(p.y+21,Board.y,Board.yMax-h),w,h);
        if (Targeting)
        {
            Vector2 home=Board.position+Center(game.StartCell(hoverBase));
            r.x=home.x<Board.center.x ? home.x+60 : home.x-w-60;
            r.y=Mathf.Clamp(home.y-h/2,Board.y,Board.yMax-h);
        }
        Fill(r,Navy);
        Text(r,label,18,Drawing && ratio<=.3f ? Gold : Paper,true);
    }

    void Production()
    {
        if (watching || MyArea==0) return;
        int second=game.Ticks/30;
        if (second!=coinSecond)
        {
            coinSecond=second;
            coinCount=0;
            int target=Mathf.Clamp(1+MyArea/800,1,3);
            int baseIndex=game.StartCell(localSeat).Index;
            for (int i=0;i<600 && coinCount<target;i++)
            {
                int index=(baseIndex+second*71+i*977)%(Width*Height);
                Cell cell=new(index%Width,index/Width);
                Vector2 p=Center(cell);
                if (game.Owner(cell)!=localSeat || !new Rect(10,35,Board.width-20,Board.height-45).Contains(p) ||
                    Vector2.Distance(p+Board.position,pointer)<54) continue;
                bool busy=false;
                for (int site=1;site<=6;site++)
                {
                    float clearance=capturedUntil[site]>Time.time ? NestSize*1.2f : Mathf.Min(28,4*Scale);
                    if (game.SiteOwner(site)==localSeat && Vector2.Distance(p,Center(game.StartCell(site)))<clearance)
                    { busy=true; break; }
                }
                if (busy) continue;
                foreach (var t in game.Trips)
                    foreach (var c in t.Path) if (Cell.Distance(c,cell)<3) { busy=true; break; }
                if (!busy) coins[coinCount++]=cell;
            }
            if (coinCount>0 && second%3==0) sound.Coin(.24f);
        }
        float progress=game.Ticks%30/22f;
        if (progress>=1) return;
        for (int i=0;i<coinCount;i++)
        {
            if (game.Owner(coins[i])!=localSeat) continue;
            var p=Center(coins[i])-Vector2.up*(progress*28);
            SugarIcon(p,44*Mathf.Sin(progress*Mathf.PI),SugarArt.Sparkle);
        }
    }
}
