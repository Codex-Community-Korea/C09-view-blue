using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class CombatTests
{
    int[] map;
    Expansion game;

    [SetUp]
    public void Setup()
    {
        map = new int[Width*Height];
        Block(1,10,20);
    }

    void Block(int id,int x,int y,int w=10,int h=10)
    {
        for (int row=y; row<y+h; row++)
        for (int col=x; col<x+w; col++) map[row*Width+col]=id;
    }

    void Start(int ants=2,double speed=30)
    {
        game = new Expansion(map,new[]{0,ants,ants,2,2,2,2},speed);
    }

    void Route(int id,params int[] xy)
    {
        int before = game.Trips.Count;
        game.Begin(new Cell(xy[0],xy[1]),id);
        for (int i=2; i<xy.Length; i+=2) game.Drag(new Cell(xy[i],xy[i+1]));
        Assert.AreEqual(before+1,game.Trips.Count);
    }

    void Advance(int ticks)
    {
        for (int i=0;i<ticks;i++) game.Tick();
    }

    void Cross(int x)
    {
        Route(1,19,22,26,22,26,27,19,27);
        Route(2,x,19,x,30,29,30,29,19);
    }

    [Test] public void T03_OnlyVisitedActiveTrailIsVulnerable()
    {
        Block(2,22,10);
        Start();
        Cross(24);
        Advance(3);
        Assert.AreEqual(2,game.Ants(1));
        Advance(2);
        Assert.AreEqual(1,game.Ants(2));
        Assert.AreEqual(2,game.Ants(1));
        Assert.AreEqual(1,game.Trips.Count);
        Advance(30);
        Assert.AreEqual(1,game.Ants(2));
        Route(2,24,19,24,30,29,30,29,19);
        Advance(30);
        Assert.AreEqual(2,game.Ants(1));
        Assert.AreEqual(1,game.Ants(2));
    }

    [TestCase(30)]
    [TestCase(1200)]
    public void T04_DirectContactCancelsBothAtAnySpeed(double speed)
    {
        Block(2,22,10);
        Start(2,speed);
        Cross(22);
        Advance(3);
        Assert.AreEqual(1,game.Ants(1));
        Assert.AreEqual(1,game.Ants(2));
        Assert.IsEmpty(game.Trips);
        Assert.AreEqual(100,game.Area);
    }

    [Test] public void T04_OppositeDiagonalsMeetBetweenCells()
    {
        Block(2,22,20);
        Start();
        Route(1,19,22,20,22,21,23,21,26,19,26);
        Route(2,22,22,21,22,20,23,20,25,22,25);
        Advance(2);
        Assert.IsEmpty(game.Trips);
    }

    [Test] public void T04_HeadOnInsideSharedEdge()
    {
        Block(2,30,20);
        Start();
        Route(1,19,22,28,22,28,26,19,26);
        Route(2,30,22,21,22,21,28,30,28);
        Advance(5);
        Assert.AreEqual(2,game.Trips.Count);
        Advance(1);
        Assert.IsEmpty(game.Trips);
        Assert.AreEqual(1,game.Ants(1));
        Assert.AreEqual(1,game.Ants(2));
    }

    [Test] public void T05_EqualFragmentsKeepLowestIndex()
    {
        Block(2,30,20);
        Start();
        Route(1,19,24,41,24,41,25,19,25);
        Advance(45);
        Assert.AreEqual(40,game.Territory(2));
        Assert.AreEqual(2,game.Owner(new Cell(30,20)));
        Assert.AreEqual(0,game.Owner(new Cell(30,29)));
    }

    void Cut() => Route(1,19,26,41,26,41,27,19,27);

    [Test] public void T05_CutKeepsSixtyAndNeutralizesTwenty()
    {
        Block(2,30,20);
        Start();
        Cut();
        Advance(45);
        Assert.AreEqual(60,game.Territory(2));
        Assert.AreEqual(144,game.Area);
        Assert.AreEqual(0,game.Owner(new Cell(31,28)));
        Assert.AreEqual(1,game.Owner(new Cell(31,27)));
    }

    [Test] public void T06_LostStartAndEndRemoveBothTrips()
    {
        Block(2,30,20);
        Start();
        Route(2,30,29,30,60,32,60,32,29);
        Route(2,39,25,80,25,80,29,39,29);
        Cut();
        Advance(45);
        Assert.IsEmpty(game.Trips);
        Assert.AreEqual(0,game.Ants(2));
        Assert.AreEqual(1,game.Winner);
        Assert.AreEqual(0,game.Territory(2));
    }

    [Test] public void T07_MinimumIsInclusive()
    {
        Block(2,40,10,23,1);
        Block(3,70,10,24,1);
        Start();
        Assert.AreEqual(2,game.Alive);
        Assert.AreEqual(0,game.Territory(2));
        Assert.AreEqual(24,game.Territory(3));
    }

    [Test] public void T07_FinalSimultaneousDeathsDraw()
    {
        Block(2,22,10);
        Start(1);
        Cross(22);
        Advance(3);
        Assert.IsTrue(game.Finished);
        Assert.AreEqual(0,game.Winner);
        Assert.AreEqual(0,game.Alive);
        Assert.AreEqual(1,game.Rank(1));
        Assert.AreEqual(1,game.Rank(2));
    }

    [Test] public void T11_ShieldRechargesAndDoesNotStopDirectContact()
    {
        Block(2,22,10);
        Start();
        game.Grant(2,Card.Shield);
        Cross(24);
        Advance(5);
        Assert.AreEqual(2,game.Ants(2));
        Assert.False(game.Stats(2).Protected);
        Advance(895);
        Assert.True(game.Stats(2).Protected);
        Start();
        game.Grant(2,Card.Shield);
        Cross(22);
        Advance(3);
        Assert.AreEqual(1,game.Ants(2));
        Assert.AreEqual(280,game.Price(2,Upgrade.Ant));
    }

    [Test] public void T11_ActiveKillBonusesAndLaunchSnapshot()
    {
        Block(2,22,10);
        Start();
        game.Grant(1,Card.Hunter);
        game.Grant(1,Card.Bounty);
        game.Grant(2,Card.Relief);
        game.Grant(2,Card.Counter);
        Cross(24);
        Advance(5);
        Assert.AreEqual(3,game.Ants(1));
        Assert.AreEqual(110.25,game.Stats(1).Ink,1e-6);
        Assert.Greater(game.Stats(2).Ink,110);
        Assert.True(game.Stats(2).Charged);
        game.Grant(2,Card.Sprint);
        Route(2,24,19,24,30,29,30,29,19);
        Assert.AreEqual(52.5,game.Trips[1].Velocity);
        Assert.False(game.Stats(2).Charged);
        game.Grant(2,Card.March);
        Assert.AreEqual(52.5,game.Trips[1].Velocity);
        Advance(3);
        Assert.AreEqual(2,game.Ants(1));
        Assert.AreEqual(1,game.Stats(2).Kills);
    }

    [Test] public void T11_TwoKillsWithinCooldownGrantOneAnt()
    {
        Block(2,22,10);
        Start();
        game.Grant(1,Card.Bounty);
        Cross(24);
        Route(2,25,19,25,30,28,30,28,19);
        Advance(6);
        Assert.AreEqual(2,game.Stats(1).Kills);
        Assert.AreEqual(3,game.Ants(1));
    }

    [Test] public void T11_CutPaysOnlyForDetachedCells()
    {
        Block(2,30,20);
        Start();
        game.Grant(1,Card.Cut);
        game.Grant(1,Card.Invasion);
        Cut();
        Advance(45);
        Assert.AreEqual(60+5+6+44*1.5/30+144*.015/30,game.Stats(1).Ink,1e-5);
    }

    [Test] public void T11_LongRouteBoost()
    {
        Block(2,30,20);
        Start();
        game.Grant(1,Card.Marathon);
        Route(1,19,26,100,26,100,27,19,27);
        Assert.AreEqual(40.5,game.Trips[0].Velocity);
    }
}
