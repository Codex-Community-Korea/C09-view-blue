using UnityEngine;
using static Anty.Expansion;

public sealed partial class ExpansionBoard
{
    readonly Texture2D[] walk=new Texture2D[4], props=new Texture2D[4], upgrades=new Texture2D[3];
    Texture2D playmap, nest, sugarSheet, reroll, pen, shield, exposed, target, alert, stroke, gauge, flag;
    readonly RenderTexture[] flags=new RenderTexture[7];
    RenderTexture territory, arc;
    Material inkMaterial;
    int lastArc=-1;

    static Texture2D Art(string path) => Resources.Load<Texture2D>("InkCore/"+path);

    void LoadInk()
    {
        playmap=Resources.Load<Texture2D>("Playmap");
        if (!playmap) playmap=Art("World/GraphPaper");
        nest=Art("World/Nest");
        flag=Art("World/Flag");
        props[0]=Art("World/Eraser");
        props[1]=Art("World/Pin");
        props[2]=Art("World/InkSpot");
        props[3]=Art("World/Tear");
        for (int i=0;i<walk.Length;i++) walk[i]=Art($"Units/Walk_{i:00}");
        upgrades[0]=Art("UI/Recruit");
        upgrades[1]=Art("UI/Speed");
        upgrades[2]=Art("UI/Range");
        sugarSheet=Resources.Load<Texture2D>("sugar-sprite") ?? Resources.Load<Texture2D>("Sugar sprite");
        reroll=Art("UI/Reroll");
        pen=Art("UI/Pen");
        shield=Art("UI/Shield");
        exposed=Art("UI/Exposed");
        target=Art("UI/Target");
        alert=Art("UI/Alert");
        stroke=Art("Masks/PenStroke");
        gauge=Art("Masks/Gauge");
        inkMaterial=new Material(Resources.Load<Shader>("InkBoard"));
        inkMaterial.SetTexture("_Hatch",Art("Masks/Hatch"));
        territory=new RenderTexture(Width*4,Height*4,0);
        arc=new RenderTexture(128,128,0);
        for (int id=1;id<=6;id++)
        {
            flags[id]=new RenderTexture(128,128,0);
            TintFlag(id);
        }
    }

    void TintFlag(int id)
    {
        inkMaterial.SetColor("_Team",Ink[id]);
        Print(flag,flags[id],1);
    }

    void Print(Texture input,RenderTexture output,int pass)
    {
        var previous=RenderTexture.active;
        Graphics.Blit(input,output,inkMaterial,pass);
        RenderTexture.active=previous;
    }

    void OnDestroy()
    {
        room?.Dispose();
        Destroy(paper);
        Destroy(augmentHalo);
        Destroy(augmentRays);
        Destroy(augmentSpark);
        Destroy(inkMaterial);
        Destroy(arc);
        Destroy(territory);
        foreach (var t in flags) if (t) Destroy(t);
    }

    static Rect Square(Vector2 p,float size) => new(p.x-size*.5f,p.y-size*.5f,size,size);

    enum SugarArt { Cube, Pile, Sparkle }

    void SugarIcon(Vector2 center,float size,SugarArt art=SugarArt.Cube)
    {
        if (Event.current.type!=EventType.Repaint || !sugarSheet || size<=0) return;
        // Top-left pixel coordinates on the supplied 1536 x 1024 sheet.
        Rect crop=art switch
        {
            SugarArt.Pile=>new Rect(263,333,224,212),
            SugarArt.Sparkle=>new Rect(828,600,300,316),
            _=>new Rect(55,347,198,198)
        };
        var uv=new Rect(crop.x/1536,1-crop.yMax/1024,crop.width/1536,crop.height/1024);
        GUI.DrawTextureWithTexCoords(Square(center,size),sugarSheet,uv);
    }

    static void Icon(Texture texture,Vector2 center,float size)
    {
        if (Event.current.type==EventType.Repaint)
            GUI.DrawTexture(Square(center,size),texture,ScaleMode.ScaleToFit);
    }

    void DrawMap()
    {
        if (!territory.IsCreated()) Print(paper,territory,0);
        Rect view=new(Vector2.zero,Board.size);
        Vector2 size=Board.size/Scale;
        Rect uv=new((focus.x-size.x/2)/Width,(focus.y-size.y/2)/Height,size.x/Width,size.y/Height);
        // Keep the candy houses proportional. Fit the plain biscuit centre to the board.
        const float edge=.22f;
        float side=edge*Height*playmap.width/(Width*playmap.height);
        DrawStrip(0,side,0,edge);
        DrawStrip(side,1-side,edge,1-edge);
        DrawStrip(1-side,1,1-edge,1);

        void DrawStrip(float left,float right,float u,float end)
        {
            // Overlap two screen pixels to cover IMGUI rounding at fractional zoom.
            float pad=2/(Zoom*Width*Scale);
            float a=Mathf.Max(uv.xMin,left-pad), b=Mathf.Min(uv.xMax,right+pad);
            if (a>=b) return;
            float ratio=(end-u)/(right-left);
            float x=(a-uv.x)*Width*Scale;
            GUI.DrawTextureWithTexCoords(new Rect(x,0,(b-a)*Width*Scale,view.height),playmap,
                new Rect(u+(a-left)*ratio,uv.y,(b-a)*ratio,uv.height));
        }
        GUI.DrawTextureWithTexCoords(view,territory,uv);
        for (int i=0;i<game.Obstacles.Count;i++)
        {
            var obstacle=game.Obstacles[i];
            var p=Center(obstacle.center);
            float diameter=2*Scale*obstacle.radius;
            if (!view.Overlaps(Square(p,diameter+Scale))) continue;
            Icon(props[(i+game.Template-1)%props.Length],p,diameter*1.04f);
        }
    }

    float NestSize => Mathf.Clamp(Scale*11,42,86);
    Rect FlagRect(Vector2 home)
    {
        float size=NestSize*.87f;
        return new Rect(home.x-.22f*size,home.y-1.22f*size,size,size);
    }

    void DrawGauge(Vector2 p,float ratio,Color color)
    {
        if (Event.current.type!=EventType.Repaint) return;
        int value=Mathf.RoundToInt(ratio*360);
        if (lastArc!=value || !arc.IsCreated())
        {
            lastArc=value;
            inkMaterial.SetFloat("_Remaining",value/360f);
            Print(gauge,arc,2);
        }
        GUI.color=Navy;
        Icon(gauge,p,53);
        Icon(gauge,p,49);
        GUI.color=color;
        Icon(arc,p,51);
        GUI.color=Color.white;
        // The pen tip sits at (0.20, 0.90) in the supplied square image.
        Icon(pen,p+new Vector2(16,-21),53);
    }

    void Stroke(Vector2 from,Vector2 to,Color ink,float width,int index)
    {
        // IMGUI rotates a group's clip rectangle along with the stroke. Draw in
        // screen space and cut each one-cell segment at the viewport instead.
        from+=Board.position;
        to+=Board.position;
        if (!Board.Contains(from) && !Board.Contains(to)) return;
        if (!Board.Contains(from)) from=ClipEndpoint(to,from);
        if (!Board.Contains(to)) to=ClipEndpoint(from,to);
        Vector2 d=to-from;
        float length=d.magnitude;
        if (length<.01f) return;
        var matrix=GUI.matrix;
        GUI.matrix=matrix*Matrix4x4.TRS(from,Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);
        GUI.color=ink;
        // Spread the brush grain over 16 cells, including the dashed gaps.
        GUI.DrawTextureWithTexCoords(new Rect(-.5f,-width,length+1,width*2),
            stroke,new Rect(((index-1)%16)/16f,.25f,1f/16,.5f));
        GUI.color=Color.white;
        GUI.matrix=matrix;
    }

    static Vector2 ClipEndpoint(Vector2 inside,Vector2 outside)
    {
        Vector2 d=outside-inside;
        float t=1;
        if (d.x!=0) t=Mathf.Min(t,((d.x>0 ? Board.xMax : Board.x)-inside.x)/d.x);
        if (d.y!=0) t=Mathf.Min(t,((d.y>0 ? Board.yMax : Board.y)-inside.y)/d.y);
        return inside+t*d;
    }
}
