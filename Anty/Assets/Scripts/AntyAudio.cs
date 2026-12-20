using UnityEngine;

public sealed class AntyAudio : MonoBehaviour
{
    public enum Cue { Pen, Send, Capture, Hit, Loss, Buy, Offer, Pick, Win, Out, Invalid, Warning }
    public enum Theme { Title, March, Rush, Final }
    static readonly string[] Tracks = { "InkTrilogy", "InkMarch", "InkRush", "LastStand" };
    const int Hz = 22050;
    AudioSource current, previous, effects;
    readonly AudioClip[] clips = new AudioClip[12];
    readonly float[] last = new float[12];
    readonly bool[] generated = new bool[12];
    float fade, outgoing;
    int selected = -1;
    public float Music { get; set; } = .22f;
    public bool Muted
    {
        get => effects.mute;
        set => current.mute=previous.mute=effects.mute=value;
    }
    public float Effects { get => effects.volume; set => effects.volume = value; }

    void Awake()
    {
        current = gameObject.AddComponent<AudioSource>();
        previous = gameObject.AddComponent<AudioSource>();
        effects = gameObject.AddComponent<AudioSource>();
        current.loop = previous.loop = true;
        current.volume = previous.volume = 0;
        Effects = .48f;
        var cut = Load("Cut");
        clips[(int)Cue.Hit] = clips[(int)Cue.Loss] = cut;
        clips[(int)Cue.Capture] = Load("Claim");
        clips[(int)Cue.Buy] = Load("Upgrade");
        clips[(int)Cue.Offer] = Load("Augment");

        int[] keys = {88,69,74,42,50,81,78,83,86,55,46,92};
        for (int i=0;i<keys.Length;i++)
        {
            last[i] = -1;
            if (clips[i]) continue;
            var samples = new float[Hz/2];
            Note(samples,0,keys[i],i==0?.05f:.32f,.55f);
            if (i>0) Note(samples,Hz/9,keys[i]+(i==3 || i==4 || i>=9 ? -5 : 7),.35f,.4f);
            var clip=AudioClip.Create(((Cue)i).ToString(),samples.Length,1,Hz,false);
            clip.SetData(samples,0);
            clips[i]=clip;
            generated[i]=true;
        }
        SetTheme(Theme.Title);
    }

    static AudioClip Load(string name)
    {
        var clip=Resources.Load<AudioClip>("Music/"+name);
        if (!clip) Debug.LogWarning("Missing audio: "+name);
        return clip;
    }

    public void SetTheme(Theme theme)
    {
        int next=(int)theme;
        if (selected==next) return;
        selected=next;
        var clip=Load(Tracks[next]);
        if (!clip) return;
        (previous,current)=(current,previous);
        outgoing=Music>0 ? previous.volume/Music : 0;
        fade=0;
        current.Stop();
        current.volume=0;
        current.clip=clip;
        current.Play();
    }

    void Update()
    {
        fade=Mathf.Min(1,fade+Time.unscaledDeltaTime/1.25f);
        current.volume=Music*fade;
        previous.volume=Music*outgoing*(1-fade);
        if (fade>=1 && previous.clip)
        {
            previous.Stop();
            previous.clip=null;
        }
    }

    static void Note(float[] data,int at,int key,float duration,float gain)
    {
        float pitch = 440*Mathf.Pow(2,(key-69)/12f);
        for (int i=0;i<duration*Hz && at+i<data.Length;i++)
        {
            float t=i/(float)Hz, phase=2*Mathf.PI*pitch*t;
            float envelope=Mathf.Min(1,t*180)*Mathf.Exp(-7*t/duration);
            data[at+i]+=gain*envelope*(Mathf.Sin(phase)+.2f*Mathf.Sin(2*phase));
        }
    }

    public void Play(Cue cue)
    {
        int i=(int)cue;
        if (Time.unscaledTime-last[i]<.12f) return;
        last[i]=Time.unscaledTime;
        effects.PlayOneShot(clips[i]);
    }

    void OnDestroy()
    {
        for (int i=0;i<clips.Length;i++) if (generated[i]) Destroy(clips[i]);
    }
}
