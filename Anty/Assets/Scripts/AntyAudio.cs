using UnityEngine;

// Original four-bar loop and short pen / plucked-string cues.
public sealed class AntyAudio : MonoBehaviour
{
    public enum Cue { Pen, Send, Capture, Hit, Loss, Buy, Offer, Pick, Win, Out }
    const int Hz = 22050;
    AudioSource music, effects;
    AudioClip fallback;
    readonly AudioClip[] clips = new AudioClip[10];
    readonly float[] last = new float[10];
    public float Music { get => music.volume; set => music.volume = value; }
    public float Effects { get => effects.volume; set => effects.volume = value; }

    void Awake()
    {
        music = gameObject.AddComponent<AudioSource>();
        effects = gameObject.AddComponent<AudioSource>();
        Music = .2f;
        Effects = .48f;
        music.clip=Resources.Load<AudioClip>("Music/InkTrilogy");
        if (!music.clip)
        {
            int[] melody = { 62,69,74,76,78,76,74,69,59,66,71,74,78,74,71,66,
                             55,62,67,71,74,71,67,62,57,64,69,73,76,73,69,64 };
            var loop = new float[Hz*12];
            for (int i=0;i<melody.Length;i++)
            {
                int at = i*loop.Length/32;
                Note(loop,at,melody[i],.7f,i%4==0?.35f:.18f);
                if (i%8==0) Note(loop,at,melody[i]-12,2,.38f);
            }
            fallback=Clip("Paper waltz",loop);
            music.clip=fallback;
        }
        music.loop = true;
        int[] keys = {88,69,74,42,50,81,78,83,86,55};
        for (int i=0;i<keys.Length;i++)
        {
            var samples = new float[Hz/2];
            Note(samples,0,keys[i],i==0?.05f:.32f,.55f);
            if (i>0) Note(samples,Hz/9,keys[i]+(i==3 || i==4 || i==9 ? -5 : 7),.35f,.4f);
            clips[i] = Clip(((Cue)i).ToString(),samples);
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

    static AudioClip Clip(string name,float[] samples)
    {
        var clip=AudioClip.Create(name,samples.Length,1,Hz,false);
        clip.SetData(samples,0);
        return clip;
    }

    public void Play(Cue cue)
    {
        if (!music.isPlaying) music.Play();
        int i=(int)cue;
        if (Time.unscaledTime-last[i]<.12f) return;
        last[i]=Time.unscaledTime;
        effects.PlayOneShot(clips[i]);
    }

    void OnDestroy()
    {
        if (fallback) Destroy(fallback);
        foreach (var clip in clips) Destroy(clip);
    }
}
