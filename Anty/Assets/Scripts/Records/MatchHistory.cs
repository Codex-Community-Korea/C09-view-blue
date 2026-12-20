using System;
using System.Collections.Generic;
using Anty;
using UnityEngine;

[Serializable]
public sealed class MatchHistory
{
    const string Key="Anty.history.v1";
    [NonSerialized] string storageKey=Key;
    [Serializable]
    public sealed class Entry
    {
        public string id, date;
        public int map, seed, rank, seconds, peak, kills, losses;
        public Expansion.Difficulty difficulty;
        public string outcome;
    }

    public int version=1, started, completed, wins, draws, ranks, best, peak, kills, losses, seconds, hints;
    public bool tutorialPlayed;
    public int[] upgrades=new int[3], cards=new int[18];
    public List<Entry> recent=new();
    public string current;
    [NonSerialized] public bool failed;

    public static MatchHistory Load(string key=Key)
    {
        try
        {
            string raw=PlayerPrefs.GetString(key,"");
            if (raw.Length==0) return new MatchHistory {storageKey=key};
            var h=JsonUtility.FromJson<MatchHistory>(raw);
            if (h!=null) h.storageKey=key;
            if (h!=null && h.version==1 && h.recent!=null && h.cards?.Length==18 &&
                h.upgrades?.Length==3 && h.completed>=0 && h.started>=h.completed &&
                h.recent.Count<=30 && !h.recent.Exists(e=>e==null)) return h;
        }
        catch (Exception ex) { Debug.LogWarning(ex.Message); }
        return new MatchHistory {storageKey=key};
    }

    public void Save()
    {
        try
        {
            PlayerPrefs.SetString(storageKey,JsonUtility.ToJson(this));
            PlayerPrefs.Save();
            failed=false;
        }
        catch (Exception ex) { failed=true; Debug.LogWarning(ex.Message); }
    }

    public string Begin()
    {
        tutorialPlayed=true;
        current=Guid.NewGuid().ToString("N");
        started++;
        Save();
        return current;
    }

    public void Record(string id,int seed,Expansion game)
    {
        if (string.IsNullOrEmpty(id) || id!=current || game.Rank(1)==0) return;
        current=null;
        var c=game.Stats(1);
        bool win=game.Winner==1, draw=game.Alive==0 && game.Rank(1)==1;
        var result=new Entry {
            id=id, date=DateTime.Now.ToString("yyyy-MM-dd HH:mm"), seed=seed, map=game.Template, difficulty=game.Level,
            rank=game.Rank(1), seconds=game.Ticks/30, peak=c.Peak, kills=c.Kills, losses=c.Losses,
            outcome=win?"승리":draw?"무승부":"패배"
        };
        recent.Insert(0,result);
        if (recent.Count>30) recent.RemoveAt(30);
        completed++;
        if (win) wins++;
        if (draw) draws++;
        ranks+=result.rank;
        best=best==0?result.rank:Math.Min(best,result.rank);
        peak=Math.Max(peak,c.Peak);
        kills+=c.Kills;
        losses+=c.Losses;
        seconds+=result.seconds;
        upgrades[0]+=c.AntPurchases;
        upgrades[1]+=c.SpeedLevel;
        upgrades[2]+=c.LengthLevel;
        for (int i=0;i<cards.Length;i++) cards[i]+=c.Count((Card)i);
        Save();
    }
}
