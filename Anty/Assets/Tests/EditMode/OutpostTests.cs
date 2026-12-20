using Anty;
using NUnit.Framework;
using static Anty.Expansion;

public class OutpostTests
{
    Expansion game;
    Cell[] homes={default,new Cell(20,50),new Cell(68,50),new Cell(100,50)};

    [SetUp]
    public void Start()
    {
        var map=new int[Width*Height];
        for (int id=1;id<=3;id++)
        {
            int r=id==2 ? 15 : 5;
            for (int y=-r;y<r;y++)
            for (int x=-r;x<r;x++) map[homes[id].Index+x+y*Width]=id;
        }
        game=new Expansion(map,new[]{0,3,1,5,0,0,0},25,homes,76);
        Wave(1,2,2);
        Tick(72);
    }

    void Wave(int player,int site,int count)
    {
        for (int i=0;i<count;i++) Assert.True(game.Invade(site,player));
    }
    void Tick(int ticks)
    {
        for (int i=0;i<ticks;i++) game.Tick();
    }

    [Test] public void H05_ConquestOnlyTakesDefenderLandInsideRadius()
    {
        Assert.True(game.IsOutpost(2));
        Assert.AreEqual(1,game.SiteOwner(2));
        Assert.AreEqual(0,game.Ants(2));
        Assert.AreEqual(1,game.Owner(new Cell(80,50)));
        Assert.AreEqual(0,game.Owner(new Cell(81,50)));
        Assert.AreEqual(0,game.Owner(new Cell(77,59)));
        Assert.AreEqual(541,game.Area);
        Assert.AreEqual(541*.015,game.Rate(1),1e-8);
        Assert.AreEqual(2,game.Idle);
    }

    [Test] public void T01_OutpostExpandsAndSharesAntsWithHome()
    {
        game.Begin(new Cell(68,62));
        game.Drag(new Cell(68,67));
        game.Drag(new Cell(71,67));
        game.Drag(new Cell(71,61));
        Assert.AreEqual(1,game.Idle);
        Assert.False(game.Invade(2));
        Wave(1,3,1);
        Assert.AreEqual(0,game.Idle);
        Assert.AreEqual(2,game.Trips[1].Source);
        Assert.AreEqual(32,game.Trips[1].Length);
        Assert.AreEqual(1.6,game.RaidDuration(3),1e-8);
        Tick(20);
        Assert.AreEqual(1,game.Owner(new Cell(69,64)));
        Assert.AreEqual(1,game.Idle);
    }

    [Test] public void H11_RecaptureLeavesOriginalHomeAliveAndChangesLaunchSource()
    {
        Wave(3,2,3);
        Assert.AreEqual(1,game.Threat(1).Target);
        Assert.AreEqual(2,game.Threat(1).Destination);
        // Both idle defenders would die. Keep one ant on an expansion at home.
        game.Begin(new Cell(20,54));
        game.Drag(new Cell(20,84));
        game.Drag(new Cell(24,84));
        game.Drag(new Cell(24,54));
        Tick(48);
        Assert.AreEqual(3,game.SiteOwner(2));
        Assert.AreEqual(1,game.SiteOwner(1));
        Assert.AreEqual(1,game.Ants(1));
        Assert.False(game.Finished);
        Assert.AreEqual(100,game.Area);
        Assert.AreEqual(1,game.RaidSource(3));
        Assert.AreEqual(2,game.RaidSource(1,3));
    }

    [Test] public void H05_HomeDefeatNeutralizesRemainingOutposts()
    {
        Wave(3,1,3);
        Tick(120);
        Assert.AreEqual(Defeat.Invaded,game.Cause(1));
        Assert.AreEqual(3,game.SiteOwner(1));
        Assert.AreEqual(0,game.SiteOwner(2));
        Assert.AreEqual(0,game.Owner(homes[2]));
        Assert.AreEqual(3,game.Winner);
    }

    [Test] public void H11_SharedDefenderProtectsHomeFirstOnSimultaneousArrivals()
    {
        Wave(3,1,1);
        Tick(72);
        game.Begin(new Cell(20,54));
        game.Drag(new Cell(20,84));
        game.Drag(new Cell(24,84));
        game.Drag(new Cell(24,54));
        Assert.AreEqual(1,game.Idle);
        Wave(3,2,1);
        Tick(48);
        Assert.AreEqual(1,game.SiteOwner(1));
        Assert.AreEqual(3,game.SiteOwner(2));
        Assert.AreEqual(1,game.Ants(1));
        Assert.AreEqual(4,game.Ants(3));
    }
}
