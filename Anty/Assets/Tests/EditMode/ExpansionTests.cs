using NUnit.Framework;
using Anty;
using static Anty.Expansion;

public class ExpansionTests
{
    Expansion game;
    int x, y;

    [SetUp]
    public void Setup()
    {
        game = new Expansion(42,30,12);
        for (y = 0; y < Height; y++)
        for (x = 0; x < Width; x++)
            if (game.Owner(new Cell(x,y)) == 1) return;
        Assert.Fail("Missing player");
    }

    void Launch(int offset)
    {
        game.Begin(new Cell(x+offset,y));
        game.Drag(new Cell(x+offset,y-4));
        game.Drag(new Cell(x+offset+4,y-4));
        game.Drag(new Cell(x+offset+4,y+2));
    }

    [Test] public void T01_ReturnAtLimitCapturesOnlyOnArrival()
    {
        Launch(0);
        for (int i = 0; i < 11; i++) game.Tick();
        Assert.AreEqual(100,game.Area);
        game.Tick();
        Assert.AreEqual(120,game.Area);
        Assert.AreEqual(1,game.Idle);
    }

    [Test] public void T01_CancelAndLimitPreserveAnts()
    {
        game.Begin(new Cell(x,y));
        game.Drag(new Cell(x,y-3));
        Assert.IsFalse(game.ExceededLimit);
        game.Cancel();
        game.Begin(new Cell(x,y));
        game.Drag(new Cell(x,y-12));
        Assert.IsTrue(game.ExceededLimit);
        Assert.IsEmpty(game.Draft);
        Assert.AreEqual(1,game.Idle);
    }

    [Test] public void T02_ConcurrentRoutesReleaseIndependently()
    {
        game.Grant(1,Card.Recruit);
        Launch(0);
        game.Tick();
        Launch(5);
        Launch(2);
        Assert.AreEqual(0,game.Idle);
        for (int i = 0; i < 11; i++) game.Tick();
        Assert.AreEqual(1,game.Idle);
        game.Tick();
        Assert.AreEqual(2,game.Idle);
    }

    [TestCase(42),TestCase(1234),TestCase(0)]
    public void T12_EqualReproducibleStarts(int seed)
    {
        var a = new Expansion(seed);
        var b = new Expansion(seed);
        var counts = new int[7];
        for (int i = 0; i < Width*Height; i++)
        {
            var c = new Cell(i%Width,i/Width);
            int id = a.Owner(c);
            if (id != b.Owner(c)) Assert.Fail($"Mismatch at {i}");
            if (id > 0) counts[id]++;
        }
        for (int id = 1; id <= 6; id++) Assert.AreEqual(100,counts[id]);
    }
}
