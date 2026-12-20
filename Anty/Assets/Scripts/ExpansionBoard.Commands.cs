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
    float shieldBreak;
    bool Drawing => game.Draft.Count>0;
    bool Targeting => !watching && !radial && !Drawing && game.SiteOwner(hoverBase)>1;

    string SiteName(int site) => game.IsOutpost(site) ? "전초기지" : "본진";

    void BindCommands()
    {
        radial=false;
        hoverBase=coinCount=coinSecond=0;
        shieldBreak=0;
        System.Array.Clear(affordable,0,3);
        System.Array.Clear(affordableUntil,0,3);
        System.Array.Clear(launchPulse,0,7);
        game.Launched+=t=>
        {
            launchPulse[t.IsRaid ? t.Source : t.Player]=Time.time+.38f;
            if (t.Target==1) sound.Play(Cue.Warning);
            Trace($"P{t.Player} #{t.Serial} {(t.IsRaid ? "raid" : "expand")} target={t.Target} speed={t.Velocity:F2} eta={t.Arrival:F3}");
        };
        game.SiteCaptured+=(site,old,owner)=>
        {
            launchPulse[site]=Time.time+.38f;
            if (owner==1) Feedback("전초기지 확보 · 주변 영토 획득",Cue.Capture);
            else if (old==1 && site!=1) Feedback("전초기지를 빼앗겼어요",Cue.Warning);
        };
        game.BaseResolved+=(time,id,defense,count,pairs)=>
            Trace($"P{id} arrival={time:F3} defense={defense} raids={count} exchanges={pairs}");
        game.Eliminated+=(id,cause)=>Trace($"P{id} eliminated={cause}");
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    void Trace(string message)
    {
        if (logCommands) Debug.Log($"[Anty {matchSeed} tick {game.Ticks}] {message}");
    }
    [SerializeField] bool logCommands;

    void StopDrawing()
    {
        game?.Cancel();
        radial=false;
        hoverBase=0;
    }

    void UpdateOffers()
    {
        for (int i=0;i<3;i++)
        {
            bool now=Me.Ink>=game.Price(1,(Upgrade)i);
            if (now && !affordable[i]) affordableUntil[i]=Time.time+1;
            affordable[i]=now;
        }
    }

    bool HandleWheel(Keyboard k)
    {
        if (k==null || !Application.isFocused || k.escapeKey.wasPressedThisFrame)
        {
            StopDrawing();
            return true;
        }
        if (k.spaceKey.wasPressedThisFrame && !Drawing && Board.Contains(pointer))
        {
            radial=true;
            radialCenter=new Vector2(Mathf.Clamp(pointer.x,Board.x+171,Board.xMax-171),
                Mathf.Clamp(pointer.y,Board.y+122,Board.yMax-65));
            wheelOrigin=pointer;
        }
        if (!radial) return false;
        Vector2 delta=pointer-radialCenter;
        selection=(pointer-wheelOrigin).sqrMagnitude<36 || delta.sqrMagnitude<28*28 ? -1 :
            -delta.y>Mathf.Abs(delta.x)*.8f ? 0 : Mathf.Abs(delta.x)>delta.y*.6f ? (delta.x<0 ? 1 : 2) : -1;
        if (!k.spaceKey.isPressed)
        {
            radial=false;
            if (selection>=0 && k.spaceKey.wasReleasedThisFrame) Purchase((Upgrade)selection);
        }
        return true;
    }
    Vector2 wheelOrigin;

    void DrawWheel()
    {
        Fill(new Rect(radialCenter.x-168,radialCenter.y-113,336,168),Navy);
        for (int i=0;i<3;i++)
        {
            var r=new Rect(radialCenter.x+(i==0 ? 0 : i==1 ? -97 : 97)-61,
                radialCenter.y+(i==0 ? -102 : -24),122,62);
            Fill(r,i==selection ? Gold : Paper);
            Icon(upgrades[i],new Vector2(r.x+23,r.center.y),45);
            Text(new Rect(r.x+44,r.y,75,r.height),$"{keys[i]}\n{game.Price(1,(Upgrade)i):0} 금화",17,Navy,true);
        }
        Text(new Rect(radialCenter.x-35,radialCenter.y-16,70,36),"취소",20,Paper,true);
    }

    void RouteInput(Mouse mouse)
    {
        if (mouse==null || !Board.Contains(pointer)) { StopDrawing(); return; }
        Cell cell=PointerCell();
        hoverBase=Drawing ? 0 : HoveredBase(cell);
        if (mouse.leftButton.wasPressedThisFrame)
        {
            confirming=false;
            if (Targeting)
            {
                if (game.Invade(hoverBase)) Feedback($"{TeamColors[game.SiteOwner(hoverBase)]} {SiteName(hoverBase)} 침공!",Cue.Send);
                else Feedback(game.Idle==0 ? "대기 개미가 없어요" : "침공 경로가 없어요",Cue.Invalid);
                return;
            }
            game.Begin(cell);
            if (game.Draft.Count>0) sound.Play(Cue.Pen);
            else Feedback(game.Idle==0 ? "대기 개미가 없어요" : "파란 영토에서 시작하세요",Cue.Invalid);
        }
        if (!mouse.leftButton.isPressed) { game.Cancel(); return; }
        int idle=game.Idle;
        bool drawing=game.Draft.Count>0;
        game.Drag(cell);
        if (game.Idle<idle) sound.Play(Cue.Send);
        else if (drawing && game.Draft.Count==0) Feedback("경로 취소 · 장애물, 길이와 교차 확인",Cue.Invalid);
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
            if (owner==0) continue;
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
            Text(count,post ? $"전초기지 {idle}" : owner==1?$"{idle}/{game.Ants(1)}":idle.ToString(),post?16:20,idle==0?Gold:Paper,true);
            if (idle==0)
            {
                var warning=new Rect(p.x-41,p.y+size*.32f,82,25);
                Fill(warning,Navy);
                Icon(exposed,new Vector2(warning.x+15,warning.center.y),30);
                Text(new Rect(warning.x+27,warning.y,53,25),"무방비",16,Gold,true);
            }
            if (game.Stats(owner).Protected) Icon(shield,new Vector2(count.xMax+16,count.center.y),34);
            if (owner==1 && Time.time<shieldBreak)
                Text(new Rect(p.x+27,y,125,25),"방어막 파열",19,Ink[2]);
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

    void PenHud()
    {
        var incoming=game.Threat(1);
        if (radial)
        {
            DrawWheel();
            if (incoming==null) return;
        }
        if (!Board.Contains(pointer) && incoming==null) return;
        Vector2 p=pointer;
        double remaining=game.Remaining;
        float ratio=Mathf.Clamp01((float)(remaining/game.Limit(1)));
        Color ring=ratio<=.1f?Ink[2]:ratio<=.3f?Gold:Blue;
        if (Drawing) DrawGauge(p,ratio,ring);
        string label=$"대기 {game.Idle}";
        if (Drawing)
        {
            label=$"{(ratio<=.1f?"! ":"")}남은 길이 {remaining:0.#}";
            if (game.Idle==1) label+="\n출격하면 본진 무방비";
        }
        else if (Targeting)
        {
            double duration=game.RaidDuration(hoverBase);
            label=game.Idle==0 ? "대기 개미가 없어요" : double.IsInfinity(duration) ? "침공 경로 없음" :
                $"{SiteName(game.RaidSource(hoverBase))} → {TeamColors[game.SiteOwner(hoverBase)]} {SiteName(hoverBase)} · {duration:0.0}초";
            if (game.Idle==1) label+="\n출격하면 본진 무방비";
        }
        else
        {
            string choices="";
            for (int i=0;i<3;i++) if (affordable[i] && Time.time<affordableUntil[i]) choices+=" "+keys[i];
            if (choices!="") label+="   "+choices;
            else if (incoming==null && hoverBase>0) return;
        }
        if (incoming!=null)
        {
            var origin=Center(incoming.Path[0])-Center(incoming.Path[^1]);
            int sector=(Mathf.RoundToInt(Mathf.Atan2(origin.y,origin.x)*4/Mathf.PI)+8)%8;
            label=$"{SiteName(incoming.Destination)} 침공 · {directions[sector]} · 방어 {game.Idle} · {incoming.Arrival-game.Ticks/30.0:0.0}초"+
                (Drawing?$"\n남은 길이 {remaining:0.#}":"");
        }
        float w=incoming!=null?355:Targeting?310:label.Length<7?74:256,h=label.Contains("\n")?54:29;
        var r=new Rect(Mathf.Clamp(p.x+(p.x>previousPointer.x? -w-24:24),Board.x,Board.xMax-w),
            Mathf.Clamp(p.y+21,Board.y,Board.yMax-h),w,h);
        if (Targeting)
        {
            Vector2 home=Board.position+Center(game.StartCell(hoverBase));
            r.x=home.x<Board.center.x ? home.x+60 : home.x-w-60;
            r.y=Mathf.Clamp(home.y-h/2,Board.y,Board.yMax-h);
        }
        if (radial) r.y=radialCenter.y>Board.center.y ? radialCenter.y-150 : radialCenter.y+60;
        Fill(r,incoming!=null?Ink[2]:Navy);
        if (incoming!=null)
        {
            Icon(alert,new Vector2(r.x+18,r.center.y),34);
            r.xMin+=32;
        }
        Text(r,label,18,Drawing && ratio<=.3f ? Gold : Paper,true);
    }

    void Production()
    {
        if (watching || game.Area==0) return;
        int second=game.Ticks/30;
        if (second!=coinSecond)
        {
            coinSecond=second;
            coinCount=0;
            int target=Mathf.Clamp(1+game.Area/800,1,3);
            int baseIndex=game.StartCell(1).Index;
            for (int i=0;i<600 && coinCount<target;i++)
            {
                int index=(baseIndex+second*71+i*977)%(Width*Height);
                Cell cell=new(index%Width,index/Width);
                Vector2 p=Center(cell);
                if (game.Owner(cell)!=1 || !new Rect(10,35,Board.width-20,Board.height-45).Contains(p) ||
                    Vector2.Distance(p,Center(game.StartCell(1)))<28 ||
                    Vector2.Distance(p+Board.position,pointer)<54) continue;
                bool busy=false;
                foreach (var t in game.Trips)
                    foreach (var c in t.Path) if (Cell.Distance(c,cell)<3) { busy=true; break; }
                if (!busy) coins[coinCount++]=cell;
            }
        }
        float age=(game.Ticks%30)/15f;
        if (age>=1) return;
        for (int i=0;i<coinCount;i++)
        {
            if (game.Owner(coins[i])!=1) continue;
            Vector2 p=Center(coins[i])-Vector2.up*(16*Mathf.Sin(age*Mathf.PI));
            Icon(coin,p,28);
        }
    }
}
