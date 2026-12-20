using System;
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
        TestContext.Out.WriteLine("seed,ticks,alive,winner,kills,losses,peak_area");
        for (int seed=1;seed<=durations.Length;seed++)
        {
            var match = new Expansion(seed);
            while (!match.Finished && match.Ticks<18000)
            {
                match.Think(1);
                match.Tick();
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
            TestContext.Out.WriteLine($"{seed},{match.Ticks},{match.Alive},{match.Winner},{kills},{losses},{peak}");
        }
        Array.Sort(durations);
        TestContext.Out.WriteLine($"Median {(durations[14]+durations[15])/2.0}s, in range {inRange}, stalled {stalled}");
        Assert.AreEqual(0,stalled);
    }
}
