using UnityEngine;

public sealed partial class ExpansionBoard
{
    Texture2D augmentHalo, augmentRays, augmentSpark;

    // Bake reusable white masks once. The animation never consumes simulation randomness.
    static Texture2D AugmentMask(int size,System.Func<float,float,float> opacity)
    {
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
        var pixels=new Color32[size*size];
        for (int y=0;y<size;y++)
        for (int x=0;x<size;x++)
        {
            float alpha=opacity(2f*x/(size-1)-1,2f*y/(size-1)-1);
            pixels[y*size+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(alpha)));
        }
        texture.SetPixels32(pixels);
        texture.Apply(true,true);
        return texture;
    }

    void LoadAugmentEffects()
    {
        augmentHalo=AugmentMask(128,(x,y)=>Mathf.SmoothStep(0,1,1-x*x-y*y));
        augmentRays=AugmentMask(256,(x,y)=>
        {
            float angle=Mathf.Atan2(y,x);
            float distance=Mathf.Sqrt(x*x+y*y);
            float ray=Mathf.Cos(19*angle+.65f*Mathf.Sin(5*angle));
            float fade=Mathf.SmoothStep(0,1,(1-distance)*3);
            return fade*(.2f+.8f*Mathf.SmoothStep(0,1,ray));
        });
        augmentSpark=AugmentMask(64,(x,y)=>
        {
            float d=Mathf.Sqrt(Mathf.Abs(x))+Mathf.Sqrt(Mathf.Abs(y));
            return (1.12f-d)*7;
        });
    }

    static void Shine(Texture mask,Vector2 center,float size,Color tint,float alpha)
    {
        if (alpha<=0 || size<=0) return;
        tint.a=Mathf.Clamp01(alpha);
        GUI.color=tint;
        GUI.DrawTexture(Square(center,size),mask);
        GUI.color=Color.white;
    }

    void DrawAugmentAura(Rect face,int tier,float age,bool hover)
    {
        if (Event.current.type!=EventType.Repaint) return;
        bool legendary=tier==2;
        float reveal=Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.95f));
        float pulse=.5f+.5f*Mathf.Sin(age*3.5f);
        Color light=legendary ? new Color32(255,162,46,255) : new Color32(49,182,255,255);
        Vector2 center=new(face.center.x,face.y+120);
        float strength=.48f+.12f*pulse+.26f*reveal+(hover ? .15f : 0);
        Shine(augmentHalo,center,255,light,strength);
        if (legendary)
        {
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(center,Quaternion.Euler(0,0,age*11),Vector3.one);
            Shine(augmentRays,Vector2.zero,240+18*reveal,Gold,.52f*strength);
            GUI.matrix=matrix;
        }

        // Twin lights travel along the leading and trailing edges, clear of the text.
        float offset=(.5f-.5f*Mathf.Cos(age*2))*(face.width-88);
        EdgeGlint(face.x+44+offset,face.y+1.5f,Accent(tier));
        EdgeGlint(face.xMax-44-offset,face.yMax-1.5f,Accent(tier));
    }

    void EdgeGlint(float x,float y,Color tint)
    {
        GUI.color=tint;
        GUI.DrawTexture(new Rect(x-43,y-6,86,12),augmentHalo);
        GUI.color=Color.white;
        GUI.DrawTexture(new Rect(x-29,y-2,58,4),augmentHalo);
        GUI.DrawTexture(new Rect(x-9,y-9,18,18),augmentSpark);
    }

    void Sparkle(Vector2 point,float size,Color tint,float intensity)
    {
        Shine(augmentHalo,point,size*1.65f,tint,.42f*intensity);
        Shine(augmentSpark,point,size,tint,intensity);
        Shine(augmentSpark,point,size*.56f,Color.white,intensity);
    }

    void DrawAugmentStars(Rect face,int tier,float age,bool hover)
    {
        if (Event.current.type!=EventType.Repaint) return;
        Color tint=Accent(tier);
        int count=tier==2 ? 12 : 6;
        float burst=Mathf.Clamp01(age/.77f);
        for (int i=0;i<count;i++)
        {
            float side=(i&1)==0 ? -1 : 1;
            float phase=Mathf.Repeat(age*.58f+i*.38197f,1);
            float twinkle=Mathf.Sin(Mathf.PI*phase);
            float x=90+14*Mathf.Sin(i*4.7f+age*1.8f)+11*burst;
            float y=62+(i*71)%135-33*(phase-.5f);
            var p=new Vector2(face.center.x+side*x,face.y+y);
            float size=(i%3==0 ? 27 : 16)*(hover ? 1.16f : 1);
            Sparkle(p,size*(.45f+.55f*twinkle),tint,twinkle*twinkle);
        }
        // A single glint crosses the illustrated stars when a hand is dealt or rerolled.
        if (burst<1)
        {
            var crown=new Vector2(face.center.x+Mathf.Lerp(-65,65,burst),face.y+22);
            Sparkle(crown,tier==2 ? 53 : 35,tint,Mathf.Sin(Mathf.PI*burst));
        }
    }

    void DrawAcquiredGlow(Rect row,Vector2 center,int tier,float age)
    {
        if (Event.current.type!=EventType.Repaint || age>=1.4f) return;
        float t=age/1.4f;
        Color tint=Accent(tier);
        GUI.DrawTexture(row,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
            new Color(tint.r,tint.g,tint.b,1-t),3,4);
        Shine(augmentHalo,center,75,tint,.6f*(1-t));
        int count=tier==2 ? 10 : 6;
        for (int i=0;i<count;i++)
        {
            float angle=i*Mathf.PI*2/count;
            var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            float travel=1-(1-t)*(1-t);
            var p=center+direction*(9+25*travel)-Vector2.up*(22*t);
            Sparkle(p,18-8*t,tint,1-t);
        }
    }
}
