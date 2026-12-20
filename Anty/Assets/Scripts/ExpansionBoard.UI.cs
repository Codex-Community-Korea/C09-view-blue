using UnityEngine;
using Anty;
using Cue = AntyAudio.Cue;

public sealed partial class ExpansionBoard
{
    enum Face { Normal, Highlight, Pressed, Disabled, Confirm, Cancel }
    readonly Texture2D[] buttons=new Texture2D[6], wedges=new Texture2D[3];
    Texture2D note, feature, tip, danger, wheel;
    const float WheelSize=352;
    static readonly Vector2[] wheelIcons={new(0,-207),new(-185,110),new(186,110)};
    float openedAt;
    readonly float[] capturedUntil=new float[7], boughtUntil=new float[3];

    void LoadUI()
    {
        for (int i=0;i<buttons.Length;i++)
            buttons[i]=Resources.Load<Texture2D>("InkUI/Buttons/"+(Face)i);
        note=Resources.Load<Texture2D>("InkUI/Panels/Paper");
        feature=Resources.Load<Texture2D>("InkUI/Panels/Blue");
        tip=Resources.Load<Texture2D>("InkUI/Panels/Tip");
        danger=Resources.Load<Texture2D>("InkUI/Panels/Alert");
        wheel=Resources.Load<Texture2D>("InkUI/Radial/Base");
        for (int i=0;i<3;i++)
            wedges[i]=Resources.Load<Texture2D>("InkUI/Radial/"+"QWE"[i]);
    }

    Rect lastHover;
    bool hoveredThisFrame;
    void HoverSound(Rect r)
    {
        if (Event.current.type!=EventType.Repaint || !GUI.enabled || !r.Contains(Event.current.mousePosition)) return;
        if (lastHover!=r) sound.Play(Cue.Hover,.45f);
        lastHover=r;
        hoveredThisFrame=true;
    }

    bool Button(Rect r,string label,Face face=Face.Normal,int size=23,Glyph glyph=Glyph.None)
    {
        bool hover=GUI.enabled && r.Contains(Event.current.mousePosition);
        bool disabled=face==Face.Disabled;
        if (hover && disabled && Event.current.type==EventType.MouseDown && Event.current.button==0)
            Feedback("설탕이 부족해요",Cue.NoGold);
        if (hover && !disabled)
        {
            HoverSound(r);
            if (GUIUtility.hotControl!=0) face=Face.Pressed;
            else if (face==Face.Normal) face=Face.Highlight;
        }
        if (Event.current.type==EventType.Repaint)
        {
            // Preserve the painted end caps at the authored 128px inset.
            Texture2D image=buttons[(int)face];
            float edge=Mathf.Min(r.width*.32f,r.height*128/216);
            const float u=128f/720;
            GUI.DrawTextureWithTexCoords(new Rect(r.x,r.y,edge,r.height),image,new Rect(0,0,u,1));
            // Overlap by a pixel at fractional Game View scales.
            float pad=1/Zoom;
            GUI.DrawTextureWithTexCoords(new Rect(r.x+edge-pad,r.y,r.width-edge*2+2*pad,r.height),image,new Rect(u,0,1-2*u,1));
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax-edge,r.y,edge,r.height),image,new Rect(1-u,0,u,1));
        }
        if (label.Length>0)
        {
            Rect text=r;
            text.y-=r.height*(face==Face.Pressed ? .01f : .055f);
            if (glyph!=Glyph.None)
            {
                float diameter=r.height*.87f;
                type.fontSize=size;
                float width=type.CalcSize(new GUIContent(label)).x;
                Icon(symbols[(int)glyph],text.center-Vector2.right*(width*.5f+3),diameter);
                text.x+=diameter*.5f;
            }
            Text(text,label,size,Navy,true);
        }
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && !disabled;
        bool clicked=GUI.Button(r,GUIContent.none,GUIStyle.none);
        GUI.enabled=enabled;
        if (clicked && label.Length>0 && glyph is not (Glyph.Play or Glyph.Replay))
        {
            if (glyph is Glyph.Home or Glyph.Close or Glyph.Back) sound.Play(Cue.Back);
            else if (glyph is Glyph.Help or Glyph.Stats or Glyph.Settings || page==Page.Records && face==Face.Confirm)
                sound.Play(Cue.PageTurn);
            else sound.Play(Cue.Click);
        }
        return clicked;
    }

    static int WheelChoice(Vector2 delta)
    {
        const float deadZone=WheelSize*90/768;
        if (delta.sqrMagnitude<=deadZone*deadZone) return -1;
        if (-delta.y>Mathf.Abs(delta.x)*.57735f) return 0;
        return delta.x<0 ? 1 : 2;
    }

    void DrawWheel()
    {
        float age=Mathf.Clamp01((Time.time-openedAt)/.16f);
        float size=WheelSize*(.93f+.07f*age+.035f*Mathf.Sin(age*Mathf.PI));
        Icon(wheel,radialCenter,size);
        if (selection>=0) Icon(wedges[selection],radialCenter,size);
        for (int i=0;i<3;i++)
        {
            var center=radialCenter+wheelIcons[i]*(size/768);
            bool selected=i==selection;
            double price=game.Price(localSeat,(Upgrade)i);
            bool canBuy=Me.Ink>=price;
            float iconSize=(selected ? 185 : 164)*size/768;
            Icon(upgrades[i],center-new Vector2(0,14),iconSize);
            Text(new Rect(center.x-52,center.y+17,104,23),keys[i],19,Navy,true);
            float priceX=center.x+(i==1 ? 13 : i==2 ? -13 : 0);
            SugarIcon(new Vector2(priceX-21,center.y+48),24);
            Text(new Rect(priceX-13,center.y+36,54,24),$"{price:0}",18,canBuy ? Navy : Ink[2],true);
        }
        string hint=selection<0 ? "취소" : Me.Ink>=game.Price(localSeat,(Upgrade)selection) ? "구매" : "부족";
        Text(Square(radialCenter,70),hint,21,hint=="부족" ? Ink[2] : Navy,true);
    }

    void Bubble(Vector2 point,string title,string detail,bool warning)
    {
        float width=warning ? 210 : 164;
        float height=width*416/720;
        float x=Mathf.Clamp(point.x-width/2,Board.x,Board.xMax-width);
        float y=point.y-height-20;
        if (y<Board.y) y=point.y+(Drawing ? 94 : 32);
        if (radial)
        {
            x=radialCenter.x<Board.center.x ? radialCenter.x+WheelSize/2 : radialCenter.x-WheelSize/2-width;
            y=radialCenter.y-height/2;
        }
        Rect r=new(x,Mathf.Clamp(y,Board.y,Board.yMax-height),width,height);
        GUI.DrawTexture(r,warning ? danger : tip);
        if (warning) Icon(alert,new Vector2(x+29,r.y+height*.27f),36+4*Mathf.Sin(Time.time*10));
        float offset=warning ? 24 : 0;
        Text(new Rect(x+offset,r.y+height*.1f,width-offset,height*.34f),title,warning ? 21 : 19,Navy,true);
        Text(new Rect(x+5,r.y+height*.42f,width-10,height*.34f),detail,17,Navy,true);
    }

    void CaptureEffect(int site,Vector2 p)
    {
        float remaining=capturedUntil[site]-Time.time;
        if (remaining<=0 || watching || game.SiteOwner(site)!=localSeat || !Board.Contains(p+Board.position)) return;
        float t=Mathf.Clamp01((1.6f-remaining)/.7f);
        if (t<1)
            for (int i=0;i<10;i++)
            {
                float a=i*Mathf.PI/5;
                Vector2 offset=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(18+58*t);
                offset.y+=40*t*t-28*t;
                if (Board.Contains(p+offset+Board.position)) SugarIcon(p+offset+Board.position,23*(1-t));
            }
        if (!radial && !Drawing && game.Threat(localSeat)==null)
            Bubble(p+Board.position-Vector2.up*(NestSize+15),"전초기지 확보!","영토 · 생산량 증가",false);
    }
}
