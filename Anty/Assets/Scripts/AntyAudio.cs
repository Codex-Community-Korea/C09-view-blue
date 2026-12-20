using UnityEngine;

public sealed class AntyAudio : MonoBehaviour
{
    public enum Cue
    {
        PenDown, CloseLoop, Cancel, Limit, Danger,
        AntLost, Invasion, BaseHit, BaseFall, ShieldBlock,
        AugmentOffer, Coin1, Coin2, Coin3, Hover, Click, Back,
        Claim, Cut, Upgrade, Augment,
        Deploy, Return, RaidLaunch, NoAnt, InvalidPath,
        RaidStopped, Capture, RivalOut, LastTwo,
        NoGold, Reroll, Rare, Legendary,
        MatchStart, Pause, Resume, PageTurn
    }
    public enum Theme { Title, March, Rush, Final }
    public enum Result { Victory, Defeat, Draw }
    const string Root="Music/InkAudio/", Final="InkFinal/";
    static readonly string[] Tracks={"InkTrilogy","InkMarch","InkRush","LastStand"};
    readonly AudioClip[] clips=new AudioClip[(int)Cue.PageTurn+1];
    readonly float[] last=new float[(int)Cue.PageTurn+1];
    AudioSource current, previous, effects, penSlow, penFast, feet, jingle;
    AudioSource countdown, heartbeat, room, transition, duel;
    AudioClip marchToRush, rushToStand;
    int countingDeadline;
    bool urgent, duelAnnounced;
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
        if (path!=null) source.clip=Load(path);
        return source;
    }

    void Awake()
    {
        current=Source(true);
        previous=Source(true);
        effects=Source();
        penSlow=Source(true,Root+"01_Draw/PenSlow_Loop");
        penFast=Source(true,Root+"01_Draw/PenFast_Loop");
        feet=Source(true,Root+"02_Battle/Feet_Loop");
        jingle=Source();
        countdown=Source(false,Final+"04_Flow/Countdown10");
        heartbeat=Source(true,Final+"06_Ambience/Heartbeat_Loop");
        room=Source(true,Final+"06_Ambience/PaperRoom_Loop");
        transition=Source();
        marchToRush=Load(Final+"05_Music/MarchToRush");
        rushToStand=Load(Final+"05_Music/RushToStand");
        duel=Source(false,Final+"05_Music/FinalDuel");
        channels=new[]{current,previous,effects,penSlow,penFast,feet,jingle,countdown,heartbeat,room,transition,duel};
        Effects=.48f;
        LoadCues(Cue.PenDown,Cue.Danger,Root+"01_Draw/");
        LoadCues(Cue.AntLost,Cue.ShieldBlock,Root+"02_Battle/");
        LoadCues(Cue.AugmentOffer,Cue.Coin3,Root+"03_Reward/");
        LoadCues(Cue.Hover,Cue.Back,Root+"04_UI/");
        // 05_Original is identical to the four original Music clips.
        LoadCues(Cue.Claim,Cue.Augment,"Music/");
        LoadCues(Cue.Deploy,Cue.InvalidPath,Final+"01_Orders/");
        LoadCues(Cue.RaidStopped,Cue.LastTwo,Final+"02_Battle/");
        LoadCues(Cue.NoGold,Cue.Legendary,Final+"03_Augments/");
        LoadCues(Cue.MatchStart,Cue.PageTurn,Final+"04_Flow/");
        SetTheme(Theme.Title);
    }

    void LoadCues(Cue first,Cue end,string folder)
    {
        for (int i=(int)first;i<=(int)end;i++)
        {
            last[i]=-1;
            clips[i]=Load(folder+(Cue)i);
        }
    }

    static AudioClip Load(string path)
    {
        var clip=Resources.Load<AudioClip>(path);
        if (!clip) Debug.LogWarning("Missing audio: "+path);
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
        if (theme==Theme.Title) StopMatch();
        var clip=Load("Music/"+Tracks[next]);
        if (!clip) return;
        (previous,current)=(current,previous);
        outgoing=fade;
        fade=0;
        current.Stop();
        current.volume=0;
        current.clip=clip;
        current.Play();
    }

    public void StartMatch()
    {
        StopMatch();
        duelAnnounced=false;
        SetTheme(Theme.March);
        Play(Cue.MatchStart);
    }

    public void StopMatch()
    {
        Countdown(0,0);
        urgent=false;
        heartbeat.Stop();
        duel.Stop();
        transition.Stop();
        transition.clip=null;
    }

    public void MatchMusic(float seconds,int alive,bool watching,bool undefendedRaid)
    {
        urgent=undefendedRaid;
        if (alive==2 && !duelAnnounced)
        {
            duelAnnounced=true;
            transition.Stop();
            if (watching || Music<=0) Play(Cue.LastTwo);
            else if (duel.clip) { duel.volume=Music; duel.Play(); }
        }
        // Anchor both pickups to the same match clock as the theme changes.
        if (alive>2)
        {
            if (seconds>=58.125f && seconds<60) Pickup(marchToRush,seconds-58.125f);
            if (seconds>=178.5f && seconds<180) Pickup(rushToStand,seconds-178.5f);
        }
        SetTheme(alive<=2 || seconds>=180 ? Theme.Final : seconds>=60 ? Theme.Rush : Theme.March);
    }

    void Pickup(AudioClip clip,float offset)
    {
        if (!clip || transition.clip==clip) return;
        transition.clip=clip;
        transition.time=offset;
        transition.volume=Music;
        transition.Play();
    }

    // The only hard deadline in a match is the local player's augment choice.
    public void Countdown(int deadline,int ticks)
    {
        int left=deadline-ticks;
        if (left<=0 || left>300)
        {
            if (countingDeadline!=0) countdown.Stop();
            countingDeadline=0;
            return;
        }
        if (countingDeadline==deadline || !countdown.clip) return;
        countingDeadline=deadline;
        countdown.volume=Effects*.42f;
        countdown.time=(300-left)/30f;
        countdown.Play();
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
        // Use the stronger attenuation when a duel and raid coincide.
        float gain=results ? 0 : duel.isPlaying ? .398107f : warning ? .56234f : 1;
        musicGain=Mathf.MoveTowards(musicGain,gain,dt/.3f);
        current.volume=Music*musicGain*fade;
        previous.volume=Music*musicGain*outgoing*(1-fade);
        if (fade>=1 && previous.clip)
        {
            previous.Stop();
            previous.clip=null;
        }
        if (results && musicGain==0 && current.isPlaying) current.Stop();
        Loop(room,selected==(int)Theme.Title ? Effects*.16f : 0);
        Loop(heartbeat,urgent ? Effects*.38f : 0);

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
