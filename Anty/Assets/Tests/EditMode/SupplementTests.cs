using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class SupplementTests
{
    [Test] public void S22_InterruptedAndDuplicateResultsDoNotCount()
    {
        string key="Anty.Test."+System.Guid.NewGuid().ToString("N");
        try
        {
            var history=MatchHistory.Load(key);
            string interrupted=history.Begin();
            var match=new Expansion(17,difficulty:Difficulty.Normal);
            history.Record(interrupted,17,match);
            Assert.AreEqual(0,history.completed);
            string id=history.Begin();
            while (!match.Finished && match.Ticks<18000) { match.Think(1); match.Tick(); }
            history.Record(id,17,match);
            history=MatchHistory.Load(key);
            history.Record(id,17,match);
            Assert.AreEqual(2,history.started);
            Assert.AreEqual(1,history.completed);
            Assert.AreEqual(1,history.recent.Count);
            Assert.AreEqual(match.Rank(1),history.recent[0].rank);
            Assert.AreEqual(Difficulty.Normal,history.recent[0].difficulty);
            Assert.AreEqual(60,new Expansion(17).Stats(1).Ink);
        }
        finally { UnityEngine.PlayerPrefs.DeleteKey(key); UnityEngine.PlayerPrefs.Save(); }
    }

    [Test] public void S01_S02_S14_S15_ProtectedSpawns()
    {
        var seen=new bool[4];
        for (int seed=1;seed<=40;seed++)
        {
            var g=new Expansion(seed);
            seen[g.Template]=true;
            Assert.GreaterOrEqual(g.Playable,2*240*144);
            Assert.Less(g.Playable,Width*Height-500);
            Assert.That(g.Obstacles.Count,Is.InRange(2,4));
            foreach (var obstacle in g.Obstacles)
            {
                var center=obstacle.center;
                Assert.AreEqual(-1,g.Owner(center));
                Assert.AreEqual(-1,g.Owner(new Cell(center.X+obstacle.radius-1,center.Y)));
                Assert.GreaterOrEqual(g.Owner(new Cell(center.X+obstacle.radius+1,center.Y)),0);
            }
            for (int id=1;id<=6;id++)
            {
                Cell p=g.StartCell(id);
                Assert.AreEqual(1,g.Available(id));
                Assert.AreEqual(280,g.Price(id,Upgrade.Ant));
                for (int j=1;j<id;j++) Assert.GreaterOrEqual(Cell.Distance(p,g.StartCell(j)),72);
                for (int x=-13;x<13;x++)
                for (int y=-13;y<13;y++)
                    if (g.Owner(new Cell(p.X+x,p.Y+y))<0) Assert.Fail("Blocked spawn");
            }
        }
        Assert.True(seen[1] && seen[2] && seen[3]);
    }

    [Test] public void T12_DifficultyChangesOpeningPaceWithoutChangingStartingResources()
    {
        int previous=0;
        var baseline=new Expansion(1);
        foreach (var level in new[]{Difficulty.Easy,Difficulty.Normal,Difficulty.Hard})
        {
            var g=new Expansion(1,difficulty:level);
            Assert.AreEqual(level,g.Level);
            for (int id=1;id<=6;id++)
            {
                Assert.AreEqual(baseline.StartCell(id),g.StartCell(id));
                Assert.AreEqual(baseline.Profile(id),g.Profile(id));
                Assert.AreEqual(baseline.Stats(id).Ink,g.Stats(id).Ink);
                Assert.AreEqual(baseline.Limit(id),g.Limit(id));
                Assert.AreEqual(baseline.Speed(id),g.Speed(id));
            }
            int launches=0;
            g.Launched+=t=>launches++;
            for (int tick=0;tick<900;tick++) { g.Think(1); g.Tick(); }
            Assert.Greater(launches,previous);
            previous=launches;
        }
    }

    static void Block(int[] map,int x,int y,int id)
    {
        for (int dx=0;dx<10;dx++)
        for (int dy=0;dy<10;dy++) map[x+dx+(y+dy)*Width]=id;
    }

    static void Route(Expansion g,int id,params int[] points)
    {
        g.Begin(new Cell(points[0],points[1]),id);
        for (int i=2;i<points.Length;i+=2) g.Drag(new Cell(points[i],points[i+1]));
    }

    [Test] public void S10_EqualFragmentsPreferClosestPreCutCentroid()
    {
        var map=new int[Width*Height];
        Block(map,10,20,1);
        Block(map,30,20,2);
        map[40+25*Width]=2;
        var g=new Expansion(map,new[]{0,2,2,0,0,0,0},30);
        Route(g,1,19,24,41,24,41,25,19,25);
        for (int i=0;i<45;i++) g.Tick();
        Assert.AreEqual(40,g.Territory(2));
        Assert.AreEqual(2,g.Owner(new Cell(30,29)));
        Assert.AreEqual(0,g.Owner(new Cell(30,20)));
    }

    [Test] public void S13_SimultaneousArrivalSurvivesEarlierOverwrite()
    {
        var map=new int[Width*Height];
        Block(map,10,20,1);
        for (int x=30;x<40;x++)
        for (int y=22;y<=27;y++) map[x+y*Width]=2;
        var g=new Expansion(map,new[]{0,2,2,0,0,0,0},30);
        Route(g,1,19,20,45,20,45,29,19,29);
        for (int i=0;i<46;i++) g.Tick();
        Route(g,2,30,22,24,22,24,25,30,25);
        for (int i=0;i<15;i++) g.Tick();
        Assert.AreEqual(2,g.Owner(new Cell(24,22)));
        Assert.AreEqual(1,g.Owner(new Cell(39,26)));
        Assert.AreEqual(2,g.Ants(2));
        Assert.IsEmpty(g.Trips);
    }

    [Test] public void S03_S06_ObstacleAndSelfIntersection()
    {
        var map=new int[Width*Height];
        Block(map,10,20,1);
        Block(map,70,20,2);
        map[22+23*Width]=-1;
        var g=new Expansion(map,new[]{0,1,1,0,0,0,0},30);
        Route(g,1,19,23,30,23);
        Assert.IsEmpty(g.Draft);
        Route(g,1,19,21,25,21,25,25,24,25,24,20);
        Assert.IsEmpty(g.Draft);
        Assert.AreEqual(1,g.Idle);
        Route(g,1,19,21,25,21,25,25,19,25);
        Assert.AreEqual(0,g.Idle);
        Assert.AreEqual(2,g.Alive);
        for (int i=0;i<16;i++) g.Tick();
        Assert.AreEqual(-1,g.Owner(new Cell(22,23)));
        Assert.AreEqual(129,g.Area);
    }

    [TestCase(8,100,1)]
    [TestCase(9,115,1)]
    [TestCase(10,115,2)]
    public void S11_S16_AttackRelativeToArrival(int delay,int area,int ants)
    {
        var map=new int[Width*Height];
        Block(map,10,20,1);
        Block(map,22,10,2);
        var g=new Expansion(map,new[]{0,2,2,0,0,0,0},30);
        Route(g,1,19,22,24,22,24,24,19,24);
        for (int i=0;i<delay;i++) g.Tick();
        Route(g,2,24,19,24,28,28,28,28,19);
        for (int i=delay;i<13;i++) g.Tick();
        Assert.AreEqual(area,g.Area);
        Assert.AreEqual(ants,g.Ants(1));
        Assert.AreEqual(60+.65+(ants==1 ? 25 : 0),g.Stats(2).Ink,1e-6);
    }

    [Test] public void S12_ContactAtArrivalStillCaptures()
    {
        var map=new int[Width*Height];
        Block(map,10,20,1);
        Block(map,16,36,2);
        var g=new Expansion(map,new[]{0,2,2,0,0,0,0},30);
        Route(g,1,19,22,24,22,24,24,19,24);
        Route(g,2,19,36,19,24,16,24,16,36);
        for (int i=0;i<12;i++) g.Tick();
        Assert.AreEqual(115,g.Area);
        Assert.AreEqual(1,g.Ants(1));
        Assert.AreEqual(1,g.Ants(2));
        Assert.AreEqual(0,g.Stats(2).Kills);
    }

    [Test] public void S19_S20_PublicDrawingsAndDistinctProfiles()
    {
        var g=new Expansion(17);
        var styles=new System.Collections.Generic.HashSet<Style>();
        for (int id=2;id<=6;id++) styles.Add(g.Profile(id));
        Assert.AreEqual(5,styles.Count);
        g.Think();
        Assert.IsEmpty(g.Trips);
        int visible=0;
        for (int id=2;id<=6;id++) if (g.Drawing(id).Count>0) visible++;
        Assert.Greater(visible,0);
        for (int i=0;i<200;i++)
        {
            g.Tick();
            g.Think();
            for (int id=2;id<=6;id++) Assert.LessOrEqual(g.Ants(id)-g.Available(id),2);
        }
    }
}
