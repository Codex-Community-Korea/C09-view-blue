using Anty;
using NUnit.Framework;
using static Anty.Expansion;

public class MultiplayerTests
{
    const int Two=(1<<1)|(1<<2);

    [Test]
    public void MP01_OrdersRejectUnassignedPlayersAndBadArguments()
    {
        var game=new Expansion(15);
        int before=game.MatchStamp();
        foreach (var order in new[]{new MatchOrder(3,Order.Raid,1),new MatchOrder(2,Order.Buy,99),
            new MatchOrder(0,Order.Cancel),new MatchOrder(2,Order.Drag,-1),
            new MatchOrder(2,Order.Begin,Width*Height),new MatchOrder(2,Order.Choose,3),
            new MatchOrder(2,Order.Raid,7),new MatchOrder(2,(Order)200)})
            Assert.False(game.ApplyOrder(order,Two));
        Assert.False(game.ApplyOrder(new MatchOrder(2,Order.Begin,game.StartCell(1).Index),Two));
        Assert.AreEqual(before,game.MatchStamp());
    }

    [Test]
    public void MP02_ConcurrentPensAndReleasedSeatsAreIndependent()
    {
        var game=new Expansion(42);
        for (int i=1;i<=2;i++)
            Assert.True(game.ApplyOrder(new MatchOrder(i,Order.Begin,game.StartCell(i).Index),Two));
        Assert.True(game.ApplyOrder(new MatchOrder(2,Order.Cancel),Two));
        Assert.IsNotEmpty(game.Drawing(1));
        Assert.IsEmpty(game.Drawing(2));
        Assert.True(game.ApplyOrder(new MatchOrder(2,Order.Begin,game.StartCell(2).Index),Two));
        game.StepOnline(Two);
        game.StepOnline(1<<1);
        Assert.IsNotEmpty(game.Drawing(1));
        Assert.IsFalse(game.ApplyOrder(new MatchOrder(2,Order.Raid,1),1<<1));
    }

    [Test]
    public void MP03_ReplayingHostOrdersPreservesChoicesEconomyAndConquest()
    {
        var host=new Expansion(2);
        var guest=new Expansion(2);
        const int everyone=126;
        void Send(int seat,Order kind,int arg)
        {
            var cmd=new MatchOrder(seat,kind,arg);
            Assert.True(host.ApplyOrder(cmd,everyone));
            Assert.True(guest.ApplyOrder(cmd,everyone));
        }
        void Advance(int ticks)
        {
            for (int i=0;i<ticks;i++)
            {
                host.StepOnline(everyone);
                guest.StepOnline(everyone);
                if (i%30==0) Assert.AreEqual(host.MatchStamp(),guest.MatchStamp());
            }
        }
        Advance(900);
        Assert.IsEmpty(host.Trips);
        Assert.Greater(host.Stats(2).Deadline,0);
        host.Grant(2,Card.Swarm);
        guest.Grant(2,Card.Swarm);
        Send(2,Order.Buy,(int)Upgrade.Speed);
        Send(2,Order.Choose,0);
        Send(2,Order.Raid,1);
        Send(2,Order.Raid,1);
        Send(2,Order.Raid,1);
        Advance(650);
        Assert.AreEqual(2,host.SiteOwner(1));
        Assert.AreEqual(host.MatchStamp(),guest.MatchStamp());
        Assert.AreEqual(host.Rank(1),guest.Rank(1));
    }

    [Test]
    public void MP04_AIOnlyFillsEmptySeats()
    {
        var game=new Expansion(7);
        int launches=0;
        game.Launched+=t=>{ Assert.Greater(t.Player,2); launches++; };
        for (int i=0;i<140;i++) game.StepOnline(Two);
        Assert.Greater(launches,0);
        Assert.AreEqual(1,game.Available(2));
    }

    [Test]
    public void MP05_InterleavedStrokesLaunchAndCaptureForTheirOwnSeat()
    {
        var map=new int[Width*Height];
        for (int seat=1;seat<=2;seat++)
            for (int y=40;y<50;y++)
                for (int x=0;x<10;x++) map[new Cell(seat*80+x,y).Index]=seat;
        var game=new Expansion(map,new[]{0,1,1,0,0,0,0},30);
        void Both(Order kind,int x,int y)
        {
            for (int seat=1;seat<=2;seat++)
                Assert.True(game.ApplyOrder(new MatchOrder(seat,kind,new Cell(seat*80+x,y).Index),Two));
        }
        Both(Order.Begin,0,40);
        Both(Order.Drag,0,36);
        game.StepOnline(Two);
        Both(Order.Drag,4,36);
        Both(Order.Drag,4,40);
        Assert.AreEqual(2,game.Trips.Count);
        Assert.AreEqual(0,game.Available(2));
        for (int i=0;i<12;i++) game.StepOnline(Two);
        for (int seat=1;seat<=2;seat++)
        {
            Assert.AreEqual(120,game.Territory(seat));
            Assert.AreEqual(1,game.Available(seat));
        }
    }
}
