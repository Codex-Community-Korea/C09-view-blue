using System.Collections.Generic;
using UnityEngine;
using static Anty.Expansion;

public sealed partial class ExpansionBoard
{
    enum Fx { InkBurst, TrailCut, ShieldBreak, NestFall }
    const int Frames=12;
    static readonly int[] Rates={24,30,20,15};
    readonly Texture2D[,] frames=new Texture2D[Rates.Length,Frames];
    readonly List<(Fx effect,Vector2 cell,float start)> impacts=new(16);
    readonly float[] fallingUntil=new float[7];
    float showResultsAt;

    void LoadEffects()
    {
        for (int i=0;i<Rates.Length;i++)
            for (int frame=0;frame<Frames;frame++)
                frames[i,frame]=Resources.Load<Texture2D>($"InkFX/Frames/{(Fx)i}/{frame:00}");
    }

    void BindEffects()
    {
        acquiredCard=-1;
        game.AugmentChosen+=Chosen;
        impacts.Clear();
        showResultsAt=0;
        System.Array.Clear(fallingUntil,0,fallingUntil.Length);
        game.Impact+=(hit,x,y)=>
        {
            Fx effect=hit switch { Hit.Cut=>Fx.TrailCut, Hit.Shield=>Fx.ShieldBreak, _=>Fx.InkBurst };
            Vector2 cell=new((float)x,(float)y);
            if (hit==Hit.Shield && Board.Contains(Board.position+Center(cell.x,cell.y)))
                sound.Play(AntyAudio.Cue.ShieldBlock);
            // Two ants killed in the same body collision share one splash.
            foreach (var active in impacts)
                if (active.start==Time.time && active.effect==effect && active.cell==cell) return;
            impacts.Add((effect,cell,Time.time));
        };
    }

    void DrawImpacts()
    {
        if (Event.current.type!=EventType.Repaint) return;
        for (int i=impacts.Count-1;i>=0;i--)
        {
            var (effect,cell,start)=impacts[i];
            int frame=(int)((Time.time-start)*Rates[(int)effect]);
            if (frame>=Frames) { impacts.RemoveAt(i); continue; }
            Vector2 p=Center(cell.x,cell.y);
            float size=Mathf.Clamp(Scale*20,88,155);
            Icon(frames[(int)effect,frame],p,size);
        }
    }

    void Fall(int site)
    {
        fallingUntil[site]=Time.time+(float)Frames/Rates[(int)Fx.NestFall];
    }

    bool DrawFall(int site)
    {
        float left=fallingUntil[site]-Time.time;
        if (left<=0) return false;
        int frame=Mathf.Clamp(Frames-Mathf.CeilToInt(left*Rates[(int)Fx.NestFall]),0,Frames-1);
        Icon(frames[(int)Fx.NestFall,frame],Center(game.StartCell(site)),NestSize*2.25f);
        return true;
    }
}
