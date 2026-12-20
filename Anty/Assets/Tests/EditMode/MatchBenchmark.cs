using System;
using System.Linq;
using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class MatchBenchmark
{
    [Test, Explicit("Runs 30 full AI matches. Select this test for balance QA.")]
    public void T12_MeasureThirtyMatches()
    {
        var durations = new int[30];
        int inRange=0, stalled=0;
        TestContext.Out.WriteLine("seed,ticks,alive,winner,kills,losses,peak_area,map,straight_targets_by_seat,early_no_ants,early_area,early_occupied,early_invaded,first_trips,first_falls,raiders,wiped_raiders,warnings,responses,response_ticks,invaded");
        for (int seed=1;seed<=durations.Length;seed++)
        {
            var match = new Expansion(seed);
            var reachable=new int[7];
            for (int a=1;a<=6;a++)
            for (int b=1;b<=6;b++)
            {
                if (a==b) continue;
                match.BeginRaid(match.StartCell(a),a);
                if (match.DragRaid(match.StartCell(b),a)) reachable[a]++;
                match.CancelRaid(a);
            }
            var early=new int[5];
            var first=new Trip[7];
            var raided=new bool[7];
            int launched=0,falls=0,attackers=0,wiped=0,warnings=0,responses=0,latency=0,invaded=0;
            var pending=new System.Collections.Generic.Dictionary<Trip,int>();
            var responding=new bool[7];
            match.Launched+=t=>{
                if (!t.IsRaid)
                {
                    responding[t.Player]=true;
                    if (first[t.Player]==null) { first[t.Player]=t; launched++; }
                    return;
                }
                if (!raided[t.Player]) attackers++;
                raided[t.Player]=true;
                pending[t]=match.Ticks;
                warnings++;
            };
            match.Eliminated+=(id,cause)=>{
                if (match.Ticks<=900) early[(int)cause]++;
                if (cause==Defeat.Invaded) invaded++;
                if (raided[id] && cause==Defeat.NoAnts) wiped++;
            };
            var active=new bool[7];
            var purchases=new int[7];
            var resolved=new System.Collections.Generic.List<Trip>();
            while (!match.Finished && match.Ticks<18000)
            {
                for (int i=1;i<=6;i++)
                {
                    active[i]=first[i]!=null && match.Trips.Contains(first[i]);
                    purchases[i]=match.Stats(i).AntPurchases;
                    responding[i]=false;
                }
                match.Think(1);
                // Measure observable active responses only. Holding defenders is passive.
                resolved.Clear();
                foreach (var pair in pending)
                {
                    var t=pair.Key;
                    if (!match.Trips.Contains(t)) { resolved.Add(t); continue; }
                    if (purchases[t.Target]==match.Stats(t.Target).AntPurchases &&
                        !responding[t.Target]) continue;
                    resolved.Add(t);
                    responses++;
                    latency+=match.Ticks-pair.Value;
                }
                foreach (var t in resolved) pending.Remove(t);
                match.Tick();
                for (int i=1;i<=6;i++)
                    if (active[i] && (match.Cause(i)==Defeat.Invaded || match.Cause(i)==Defeat.Occupied)) falls++;
            }
            var counts = new int[7];
            for (int n=0;n<Width*Height;n++)
            {
                int owner=match.Owner(new Cell(n%Width,n/Width));
                if (owner>0) counts[owner]++;
            }
            int losses=0,kills=0,peak=0;
            for (int id=1;id<=6;id++)
            {
                Assert.AreEqual(counts[id],match.Territory(id),$"seed {seed}, player {id}");
                Assert.GreaterOrEqual(match.Available(id),0);
                Assert.GreaterOrEqual(match.Stats(id).Ink,0);
                losses+=match.Stats(id).Losses;
                kills+=match.Stats(id).Kills;
                peak=Math.Max(peak,match.Stats(id).Peak);
            }
            if (!match.Finished) stalled++;
            if (match.Ticks>=5400 && match.Ticks<=9000) inRange++;
            durations[seed-1]=match.Ticks/30;
            TestContext.Out.WriteLine($"{seed},{match.Ticks},{match.Alive},{match.Winner},{kills},{losses},{peak},{match.Template},{string.Join("/",reachable.Skip(1))},{early[1]},{early[2]},{early[3]},{early[4]},{launched},{falls},{attackers},{wiped},{warnings},{responses},{latency},{invaded}");
        }
        Array.Sort(durations);
        TestContext.Out.WriteLine($"Median {(durations[14]+durations[15])/2.0}s, in range {inRange}, stalled {stalled}");
        Assert.AreEqual(0,stalled);
    }
}
