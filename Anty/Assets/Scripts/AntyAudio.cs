using UnityEngine;

public sealed class AntyAudio : MonoBehaviour
{
    public enum Cue
    {
        PenDown, CloseLoop, Cancel, Limit, Danger,
        AntLost, Invasion, BaseHit, BaseFall, ShieldBlock,
        AugmentOffer, Coin1, Coin2, Coin3, Hover, Click, Back,
        Claim, Cut, Upgrade, Augment
    }
    public enum Theme { Title, March, Rush, Final }
    public enum Result { Victory, Defeat, Draw }
    const string Root="InkAudio/";
    static readonly string[] Tracks={"InkTrilogy","InkMarch","InkRush","LastStand"};
    readonly AudioClip[] clips=new AudioClip[(int)Cue.Augment+1];
    readonly float[] last=new float[(int)Cue.Augment+1];
    AudioSource current, previous, effects, penSlow, penFast, feet, jingle;
    AudioSource[] channels;
    float fade, outgoing, musicGain=1, penGain, fastMix, footGain;
    float penSpeed, lastCoin=-1;
    bool moving, warning, results;
    int selected=-1, coinIndex;

    public float Music { get; set; }=.22f;
    public float Effects { get => effects.volume; set => effects.volume=value; }
    public bool Muted
    {
        get => effects.mute;
        set { foreach (var source in channels) source.mute=value; }
    }

    AudioSource Source(bool loop=false,string path=null)
    {
        var source=gameObject.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.loop=loop;
        source.volume=0;
        if (path!=null) source.clip=Load(Root+path);
        return source;
    }

    void Awake()
    {
        current=Source(true);
        previous=Source(true);
        effects=Source();
        penSlow=Source(true,"01_Draw/PenSlow_Loop");
        penFast=Source(true,"01_Draw/PenFast_Loop");
        feet=Source(true,"02_Battle/Feet_Loop");
        jingle=Source();
        channels=new[]{current,previous,effects,penSlow,penFast,feet,jingle};
        Effects=.48f;
        for (int i=0;i<clips.Length;i++)
        {
            last[i]=-1;
            string folder=i<=(int)Cue.Danger ? Root+"01_Draw/" :
                i<=(int)Cue.ShieldBlock ? Root+"02_Battle/" :
                i<=(int)Cue.Coin3 ? Root+"03_Reward/" :
                i<=(int)Cue.Back ? Root+"04_UI/" : "";
            // 05_Original is identical to the four original Music clips.
            clips[i]=Load(folder+(Cue)i);
        }
        SetTheme(Theme.Title);
    }

    static AudioClip Load(string path)
    {
        var clip=Resources.Load<AudioClip>("Music/"+path);
        if (!clip) Debug.LogWarning("Missing audio: Music/"+path);
        return clip;
    }

    public void SetTheme(Theme theme)
    {
        if (results)
        {
            jingle.Stop();
            results=false;
            musicGain=1;
        }
        int next=(int)theme;
        if (selected==next) return;
        selected=next;
        var clip=Load(Tracks[next]);
        if (!clip) return;
        (previous,current)=(current,previous);
        outgoing=fade;
        fade=0;
        current.Stop();
        current.volume=0;
        current.clip=clip;
        current.Play();
    }

    public void Finish(Result result)
    {
        if (results) return;
        results=true;
        selected=-1;
        jingle.clip=Load(Root+"06_Results/"+result);
        jingle.volume=Music;
        if (jingle.clip) jingle.Play();
    }

    public void Battlefield(float pixelsPerSecond,bool marching,bool underAttack)
    {
        penSpeed=pixelsPerSecond;
        moving=marching;
        warning=underAttack;
    }

    static void Loop(AudioSource source,float volume)
    {
        source.volume=volume;
        if (volume<=0)
        {
            if (source.isPlaying) source.Stop();
        }
        else if (!source.isPlaying && source.clip) source.Play();
    }

    void LateUpdate()
    {
        float dt=Time.unscaledDeltaTime;
        fade=Mathf.Min(1,fade+dt/1.25f);
        // A raid warning ducks both sides of the music crossfade by 5 dB.
        musicGain=Mathf.MoveTowards(musicGain,results ? 0 : warning ? .56234f : 1,dt/.3f);
        current.volume=Music*musicGain*fade;
        previous.volume=Music*musicGain*outgoing*(1-fade);
        if (fade>=1 && previous.clip)
        {
            previous.Stop();
            previous.clip=null;
        }
        if (results && musicGain==0 && current.isPlaying) current.Stop();

        penGain=Mathf.MoveTowards(penGain,penSpeed>0 ? 1 : 0,dt/.04f);
        if (penSpeed>0)
            fastMix=Mathf.MoveTowards(fastMix,Mathf.InverseLerp(130,640,penSpeed),dt/.08f);
        else if (penGain==0) fastMix=0;
        Loop(penSlow,Effects*.52f*penGain*(1-fastMix));
        Loop(penFast,Effects*.52f*penGain*fastMix);
        footGain=Mathf.MoveTowards(footGain,moving ? 1 : 0,dt/.09f);
        Loop(feet,Effects*.24f*footGain);
    }

    public void Coin(float volume)
    {
        if (Time.unscaledTime-lastCoin<.1f) return;
        lastCoin=Time.unscaledTime;
        Play(Cue.Coin1+coinIndex,volume);
        coinIndex=(coinIndex+1)%3;
    }

    public void Play(Cue cue,float volume=1)
    {
        int i=(int)cue;
        if (!clips[i] || Time.unscaledTime-last[i]<.065f) return;
        last[i]=Time.unscaledTime;
        effects.PlayOneShot(clips[i],volume);
    }
}
