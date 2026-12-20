using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class InvasionTests
{
    Expansion g;
    Cell[] homes;
    void Setup(int attackers=2,int defenders=1,int distance=48,int third=0,bool wall=false,bool sealedMap=false)
    {
        homes=new[]{default, new Cell(20,50),new Cell(20+distance,50),new Cell(40,65)};
        int[] counts={0,attackers,defenders,third,0,0,0};
        int[] map=new int[Width*Height];
        for (int id=1;id<=3;id++)
        {
            if (counts[id]==0) continue;
            for (int y=-5;y<5;y++)
            for (int x=-5;x<5;x++)
                map[homes[id].Index+x+y*Width]=id;
        }
        if (wall) map[40+50*Width]=-1;
        if (sealedMap)
            for (int y=0;y<Height;y++) map[40+y*Width]=-1;
        g=new Expansion(map,counts,25,homes,76);
    }

    void Tick(int count)
    {
        for (int i=0;i<count;i++) g.Tick();
    }

    void Send(int from=1,int to=2)
    {
        Assert.True(g.Invade(to,from));
    }

    void Expand(int id,int x,int y,int depth,int width)
    {
        g.Begin(new Cell(x,y),id);
        g.Drag(new Cell(x,y+depth));
        g.Drag(new Cell(x+width,y+depth));
        g.Drag(new Cell(x+width,y));
    }

    [Test] public void H08_HomeAlertCountsAllFactionsAndRemovesACutRaid()
    {
        Setup(2,4,48,2);
        Send();
        Tick(25);
        Expand(3,40,60,-12,3);
        Send();
        Send(3,2);
        Assert.AreEqual(3,g.HomeAttackers(2));
        Assert.AreEqual(0,g.HomeAttackers(1));
        Tick(13);
        Assert.AreEqual(2,g.HomeAttackers(2));
        Tick(150);
        Assert.AreEqual(0,g.HomeAttackers(2));
    }

    [Test] public void H01_OneClickLaunchesBeyondTheExpansionLimit()
    {
        Setup(1,2,300);
        Assert.AreEqual(76,g.Limit(1));
        Assert.AreEqual(15,g.RaidDuration(2),1e-8);
        Assert.IsEmpty(g.Trips);
        Send();
        Assert.AreEqual(homes[1],g.Trips[0].Path[0]);
        Assert.AreEqual(homes[2],g.Trips[0].Path[^1]);
        Assert.AreEqual(300,g.Trips[0].Length);
        Assert.AreEqual(0,g.Idle);
        Assert.False(g.Invade(2));
        Tick(449);
        Assert.AreEqual(2,g.Available(2));
        Tick(1);
        Assert.AreEqual(1,g.Available(2));
    }

    [Test] public void H02_InvalidTargetsSpendNothing()
    {
        Setup();
        Assert.False(g.Invade(0));
        Assert.False(g.Invade(1));
        Assert.False(g.Invade(3));
        Assert.False(g.Invade(7));
        Assert.False(g.Invade(2,0));
        Assert.AreEqual(2,g.Idle);
        Assert.IsEmpty(g.Trips);
    }

    [Test] public void H02_RouteDetoursAroundWallsWithoutCuttingCorners()
    {
        Setup(distance:110,wall:true);
        var path=g.RaidPath(2);
        double eta=g.RaidDuration(2);
        Send();
        Assert.Greater(g.Trips[0].Length,110);
        Assert.AreEqual(eta,g.Trips[0].Arrival,1e-8);
        CollectionAssert.AreEqual(path,g.Trips[0].Path);
        for (int i=1;i<path.Count;i++)
        {
            var a=path[i-1];
            var b=path[i];
            Assert.LessOrEqual(Cell.Distance(a,b),1.415);
            Assert.GreaterOrEqual(g.Owner(b),0);
            Assert.GreaterOrEqual(g.Owner(new Cell(a.X,b.Y)),0);
            Assert.GreaterOrEqual(g.Owner(new Cell(b.X,a.Y)),0);
        }
    }

    [Test] public void H02_SealedBaseCannotSpendAnAnt()
    {
        Setup(sealedMap:true);
        Assert.IsNull(g.RaidPath(2));
        Assert.False(g.Invade(2));
        Assert.AreEqual(2,g.Idle);
    }

    [Test] public void H08_OppositeDirectRaidsCollideBeforeEitherArrival()
    {
        Setup(2,2,160);
        Send();
        Send(2,1);
        Tick(120);
        Assert.IsEmpty(g.Trips);
        Assert.AreEqual(1,g.Ants(1));
        Assert.AreEqual(1,g.Ants(2));
        Assert.False(g.Finished);
    }

    [Test] public void H02_AllGeneratedBasesAreReachableWithoutLengthUpgrades()
    {
        for (int seed=1;seed<=3;seed++)
        {
            var match=new Expansion(seed,limit:1);
            for (int from=1;from<=6;from++)
            for (int to=1;to<=6;to++)
            {
                if (from==to) continue;
                var path=match.RaidPath(to,from);
                Assert.AreEqual(match.StartCell(from),path[0]);
                Assert.AreEqual(match.StartCell(to),path[^1]);
            }
        }
    }

    [TestCase(48,72)]
    [TestCase(76,114)]
    public void H03_H14_ExchangeHasNoCaptureOrBounty(int distance,int ticks)
    {
        Setup(2,3,distance);
        g.Grant(1,Card.Bounty);
        g.Grant(1,Card.Hunter);
        Send();
        Assert.AreEqual(1,g.Idle);
        Assert.AreEqual(20,g.Trips[0].Velocity);
        Tick(ticks-1);
        Assert.AreEqual(3,g.Available(2));
        Tick(1);
        Assert.AreEqual(2,g.Available(2));
        Assert.AreEqual(1,g.Ants(1));
        Assert.AreEqual(100,g.Area);
        Assert.AreEqual(100,g.Territory(2));
        Assert.AreEqual(60+ticks*.05,g.Stats(1).Ink,1e-6);
        Assert.IsEmpty(g.Trips);
    }

    [Test] public void H04_LastSecondPurchaseDefends()
    {
        Setup();
        Expand(2,68,54,30,4);
        Send();
        Tick(71);
        Assert.AreEqual(0,g.Available(2));
        g.Stats(2).Ink=280;
        Assert.True(g.Buy(2,Upgrade.Ant));
        Tick(1);
        Assert.AreEqual(1,g.Ants(2));
        Assert.AreEqual(0,g.Available(2));
        Assert.AreEqual(1,g.Ants(1));
    }

    [Test] public void H05_LaunchBeforeArrivalExposesBase()
    {
        Setup();
        Send();
        Tick(60);
        Expand(2,68,54,30,4);
        Tick(12);
        Assert.AreEqual(Defeat.Invaded,g.Cause(2));
        Assert.AreEqual(2,g.Idle);
        Assert.AreEqual(0,g.Territory(2));
        Assert.IsEmpty(g.Trips);
    }

    [Test] public void H06_LastDefenderDoesNotAlsoLoseBase()
    {
        Setup(2,3);
        Expand(2,68,54,30,4);
        Expand(2,67,54,30,-3);
        Send();
        Tick(72);
        Assert.AreEqual(2,g.Ants(2));
        Assert.AreEqual(0,g.Available(2));
        Assert.False(g.Finished);
    }

    [Test] public void H07_LastAntExchangeDraws()
    {
        Setup(1,1);
        Send();
        Tick(72);
        Assert.AreEqual(0,g.Alive);
        Assert.AreEqual(0,g.Winner);
    }

    [Test] public void H08_RaidCannotCutVisitedTrail()
    {
        Setup(2,2,48,1);
        Expand(3,40,60,-23,3);
        Send();
        Tick(31);
        Assert.AreEqual(1,g.Ants(3));
        Assert.AreEqual(2,g.Trips.Count);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void H08_H09_OnlyFirstAttackIsShielded(bool shield)
    {
        Setup(2,2,48,1);
        if (shield) g.Grant(1,Card.Shield);
        var hits=new System.Collections.Generic.List<(Hit kind,double x,double y)>();
        g.Impact+=(kind,x,y)=>hits.Add((kind,x,y));
        Send();
        Tick(25);
        Expand(3,40,60,-12,3);
        Tick(13);
        Assert.AreEqual(shield?1:2,hits.Count);
        Assert.AreEqual(shield?Hit.Shield:Hit.Cut,hits[0].kind);
        Assert.AreEqual(40,hits[0].x,1e-6);
        Assert.AreEqual(50,hits[0].y,1e-6);
        Assert.AreEqual(shield?2:1,g.Ants(1));
        Tick(12);
        Assert.AreEqual(shield?3:2,hits.Count);
        Assert.AreEqual(Hit.Cut,hits[^2].kind);
        Assert.AreEqual(shield?43:40,hits[^2].x,1e-6);
        Assert.AreEqual(Hit.Death,hits[^1].kind);
        Assert.Greater(hits[^1].x,hits[^2].x);
        Assert.AreEqual(50,hits[^1].y,1e-6);
        Assert.AreEqual(1,g.Ants(1));
        Assert.AreEqual(1,g.Stats(3).Kills);
        Assert.False(g.Stats(1).Protected);
    }

    [Test] public void H10_ExpansionOverBaseIgnoresDefense()
    {
        Setup(2,5,25);
        g.Grant(2,Card.Shield);
        g.Begin(new Cell(24,47));
        g.Drag(new Cell(50,47));
        g.Drag(new Cell(50,53));
        g.Drag(new Cell(24,53));
        Tick(70);
        Assert.AreEqual(Defeat.Occupied,g.Cause(2));
        Assert.AreEqual(1,g.SiteOwner(2));
        Assert.IsTrue(g.IsOutpost(2));
        Assert.AreEqual(1,g.Winner);
    }

    [TestCase(2,1)]
    [TestCase(3,0)]
    public void H11_OnlyExcessRaidersBreakThrough(int attackers,int remaining)
    {
        Setup(4,3);
        Expand(2,68,54,30,4);
        for (int i=0;i<attackers;i++) Send();
        Tick(72);
        Assert.AreEqual(remaining,g.Ants(2));
        Assert.AreEqual(2,g.Idle);
        Assert.AreEqual(2,g.Stats(1).Losses);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void H12_ExactReturnCanDefendButLateReturnCannot(int delay)
    {
        Setup();
        Send();
        Tick(delay);
        Expand(2,68,54,28,4);
        Tick(72-delay);
        Assert.AreEqual(1+delay,g.Ants(1));
        Assert.AreEqual(1,g.Stats(2).Losses);
        Assert.AreEqual(delay==0?Defeat.NoAnts:Defeat.Invaded,g.Cause(2));
    }

    [TestCase(59,2)]
    [TestCase(60,1)]
    [TestCase(61,1)]
    public void H12_CutAroundArrival(int delay,int defenders)
    {
        Setup(2,2,48,1);
        Send();
        Tick(delay);
        Expand(3,40,60,-12,3);
        Tick(74-delay);
        Assert.AreEqual(defenders,g.Ants(2));
        Assert.AreEqual(1,g.Stats(1).Losses);
        Assert.AreEqual(delay<=60?1:0,g.Stats(3).Kills);
    }

    [Test] public void H13_RecallWhenTargetDiesEarlier()
    {
        Setup(2,1,48,2);
        Send();
        Send(3,2);
        Tick(50);
        Assert.AreEqual(0,g.Ants(2));
        Assert.AreEqual(2,g.Idle);
        Assert.IsEmpty(g.Trips);
    }

    [Test] public void H13_SimultaneousUnprotectedBasesFall()
    {
        // Four attacks around a square arrive together without head-on collisions.
        homes=new[]{default,new Cell(20,20),new Cell(68,20),new Cell(68,68),new Cell(20,68)};
        int[] map=new int[Width*Height];
        for (int id=1;id<=4;id++)
        for (int y=-5;y<5;y++)
        for (int x=-5;x<5;x++) map[homes[id].Index+x+y*Width]=id;
        g=new Expansion(map,new[]{0,1,1,1,1,0,0},25,homes);
        for (int id=1;id<=4;id++) Send(id,id%4+1);
        Tick(72);
        Assert.AreEqual(0,g.Alive);
        for (int id=1;id<=4;id++) Assert.AreEqual(Defeat.Invaded,g.Cause(id));
    }
}
