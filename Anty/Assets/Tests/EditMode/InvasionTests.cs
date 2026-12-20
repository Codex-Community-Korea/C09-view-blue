using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class InvasionTests
{
    Expansion g;
    Cell[] homes;
    void Setup(int attackers=2,int defenders=1,int distance=48,int third=0,bool wall=false)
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
        g=new Expansion(map,counts,25,homes,76);
    }

    void Tick(int count)
    {
        for (int i=0;i<count;i++) g.Tick();
    }

    void Send(int from=1,int to=2)
    {
        Assert.True(g.BeginRaid(homes[from],from));
        Assert.True(g.FinishRaid(homes[to],from));
    }

    void Expand(int id,int x,int y,int depth,int width)
    {
        g.Begin(new Cell(x,y),id);
        g.Drag(new Cell(x,y+depth));
        g.Drag(new Cell(x+width,y+depth));
        g.Drag(new Cell(x+width,y));
    }

    [Test] public void H01_CurvedPathDoesNotLaunchOnReentry()
    {
        Setup();
        Assert.True(g.BeginRaid(new Cell(21,51)));
        Assert.True(g.DragRaid(new Cell(20,57)));
        Assert.True(g.DragRaid(new Cell(23,57)));
        Assert.True(g.DragRaid(new Cell(23,53)));
        Assert.IsEmpty(g.Trips);
        Assert.Greater(g.RaidDraft(1).Count,1);
        Assert.True(g.FinishRaid(new Cell(69,51)));
        Assert.AreEqual(homes[1],g.Trips[0].Path[0]);
        Assert.AreEqual(homes[2],g.Trips[0].Path[^1]);
        Assert.Greater(g.Trips[0].Length,48);
        g.CancelRaid();
        Assert.AreEqual(1,g.Trips.Count);
    }

    [Test] public void H02_InvalidCommandsSpendNothing()
    {
        Setup(wall:true);
        Assert.False(g.BeginRaid(new Cell(14,50)));
        Assert.True(g.BeginRaid(homes[1]));
        Assert.False(g.FinishRaid(homes[2]));
        Assert.True(g.BeginRaid(homes[1]));
        Assert.False(g.FinishRaid(new Cell(30,52)));
        Assert.True(g.BeginRaid(homes[1]));
        Assert.False(g.FinishRaid(homes[1]));
        Assert.True(g.BeginRaid(homes[1]));
        Assert.True(g.DragRaid(new Cell(30,50)));
        Assert.False(g.DragRaid(new Cell(22,50)));
        Assert.AreEqual(2,g.Idle);
        Setup(distance:77);
        Assert.True(g.BeginRaid(homes[1]));
        Assert.False(g.FinishRaid(homes[2]));
        Assert.AreEqual(2,g.Idle);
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
        Send();
        Tick(25);
        Expand(3,40,60,-12,3);
        Tick(13);
        Assert.AreEqual(shield?2:1,g.Ants(1));
        Tick(12);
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
        Setup(1,1);
        g.BeginRaid(homes[1]);
        g.DragRaid(new Cell(44,60));
        g.FinishRaid(homes[2]);
        g.BeginRaid(homes[2],2);
        g.DragRaid(new Cell(44,40),2);
        g.FinishRaid(homes[1],2);
        Tick(78);
        Assert.AreEqual(0,g.Alive);
        Assert.AreEqual(Defeat.Invaded,g.Cause(1));
        Assert.AreEqual(Defeat.Invaded,g.Cause(2));
    }
}
