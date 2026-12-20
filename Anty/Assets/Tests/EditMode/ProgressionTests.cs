using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class ProgressionTests
{
    Expansion game;
    Colony c;
    [SetUp] public void Start()
    {
        game = new Expansion(42);
        c = game.Stats(1);
    }

    void Run(int ticks)
    {
        for (int i=0;i<ticks;i++) game.Tick();
    }

    [Test] public void T08_ProductionAndPrices()
    {
        Assert.False(game.Buy(1,Upgrade.Speed));
        Run(200);
        Assert.AreEqual(70,c.Ink,1e-6);
        Assert.True(game.Buy(1,Upgrade.Speed));
        Assert.AreEqual(93,game.Price(1,Upgrade.Speed));
        Assert.AreEqual(26.5,game.Speed(1));
        c.Ink = 500;
        Assert.True(game.Buy(1,Upgrade.Length));
        Assert.AreEqual(115,game.Price(1,Upgrade.Length));
        Assert.AreEqual(80,game.Limit(1));
        Assert.True(game.Buy(1,Upgrade.Ant));
        Assert.AreEqual(340,game.Price(1,Upgrade.Ant));
        Assert.AreEqual(2,game.Idle);
    }

    [Test] public void T09_GapIsLockedForRound()
    {
        var map = new int[Width*Height];
        for (int i=0;i<140;i++) map[i] = i<40 ? 1 : 2;
        game = new Expansion(map,new[]{0,2,2,0,0,0,0},25);
        Run(900);
        c = game.Stats(1);
        Assert.AreEqual(.7,game.Stats(2).Probability(0),1e-6);
        Assert.AreEqual(.46,c.Probability(0),1e-6);
        Assert.AreEqual(.40,c.Probability(1),1e-6);
        game.Begin(new Cell(0,0));
        game.Drag(new Cell(0,3));
        game.Drag(new Cell(5,3));
        game.Drag(new Cell(5,0));
        Run(30);
        Assert.Greater(game.Area,40);
        Assert.True(game.Reroll(1));
        Assert.AreEqual(.14,c.Probability(2),1e-6);
    }

    [Test] public void T10_ChoiceEffectFiresOnceAfterConfirmedSelection()
    {
        Run(900);
        int notifications=0;
        game.AugmentChosen+=(seat,card,automatic)=>
        {
            Assert.AreEqual(1,seat);
            Assert.AreEqual(Card.Shield,card);
            Assert.False(automatic);
            Assert.AreEqual(1,c.Count(card));
            notifications++;
        };
        Assert.True(game.Reroll(1));
        c.choices[1]=Card.Shield;
        Assert.AreEqual(0,notifications);
        Assert.False(game.Choose(1,3));
        var choose=new MatchOrder(1,Order.Choose,1);
        Assert.True(game.ApplyOrder(choose,2));
        Assert.False(game.ApplyOrder(choose,2));
        Assert.AreEqual(1,notifications);
    }

    [Test] public void T10_TimeoutReportsTheActualCardOnceForEachSeat()
    {
        int[] counts=new int[7];
        game.AugmentChosen+=(seat,card,automatic)=>
        {
            Assert.True(automatic);
            Assert.AreEqual(1,game.Stats(seat).Count(card));
            counts[seat]++;
        };
        Run(1351);
        for (int seat=1;seat<=6;seat++) Assert.AreEqual(1,counts[seat]);
    }

    [Test] public void T10_RollTimeoutAndReset()
    {
        Run(900);
        Assert.True(game.Reroll(1));
        Assert.AreEqual(110,c.RollCost);
        Assert.False(game.Reroll(1));
        Assert.AreEqual(1350,c.Deadline);
        Run(450);
        Assert.AreEqual(0,c.Deadline);
        int total=0;
        foreach (int n in c.stacks) total+=n;
        Assert.AreEqual(1,total);
        Run(450);
        Assert.AreEqual(55,c.RollCost);
        Assert.True(game.Choose(1,2));
        Assert.False(game.Choose(1,0));
    }

    [Test] public void T10_UniqueChoicesWithDepletedPools()
    {
        for (int i=0;i<18;i++) game.Grant(1,(Card)i);
        for (int n=0;n<500;n++)
        {
            game.Draw(c);
            CollectionAssert.AllItemsAreUnique(c.choices);
            foreach (var card in c.choices)
                Assert.True((int)card<5 || ((int)card>=6 && (int)card<=8) || card==Card.Swarm);
        }
    }

    [Test] public void T11_PassivesStack()
    {
        foreach (var card in new[]{Card.Step,Card.Step,Card.March,Card.InkLine,Card.Stroke,
            Card.Recruit,Card.Swarm,Card.Paper,Card.Harvest,Card.Discount,Card.Discount})
            game.Grant(1,card);
        Assert.AreEqual(34,game.Speed(1));
        Assert.AreEqual(97,game.Limit(1));
        Assert.AreEqual(4,game.Ants(1));
        Assert.AreEqual(2.025,game.Rate(1),1e-6);
        Assert.AreEqual(416,game.Price(1,Upgrade.Ant));
    }

    [Test] public void T12_SixPlayersFinish()
    {
        while (!game.Finished && game.Ticks<18000)
        {
            game.Think(1);
            game.Tick();
        }
        Assert.True(game.Finished);
        for (int id=1;id<=6;id++) Assert.Greater(game.Rank(id),0);
    }
}
