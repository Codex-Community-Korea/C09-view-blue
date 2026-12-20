using NUnit.Framework;
using Anty;
using UnityEngine;
using static Anty.Expansion;

public class TutorialTests
{
    [Test] public void S21_S22_OnlyStartingASoloMatchMarksTheTutorialSeen()
    {
        string key="Anty.Tutorial."+System.Guid.NewGuid().ToString("N");
        try
        {
            var history=MatchHistory.Load(key);
            history.Save();
            Assert.False(MatchHistory.Load(key).tutorialPlayed);
            history.Begin();
            Assert.True(MatchHistory.Load(key).tutorialPlayed);
        }
        finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
    }

    [Test] public void T01_T02_S21_DemonstrationCapturesLandOnEveryTemplate()
    {
        for (int seed=1;seed<=40;seed++)
        {
            var g=new Expansion(seed);
            var path=FirstMatchTutorial.Example(g.StartCell(1));
            g.Begin(path[0]);
            for (int i=1;i<path.Length;i++) g.Drag(path[i]);
            Assert.AreEqual(1,g.Trips.Count,$"seed {seed}");
            for (int i=0;i<60;i++) g.Tick();
            Assert.Greater(g.Area,100,$"seed {seed}");
        }
    }

    [Test] public void S21_PenFeedbackDoesNotSkipPracticeOrRepeat()
    {
        var guide=new FirstMatchTutorial(100);
        guide.Next(); guide.Next(); guide.Next();
        Assert.AreEqual(Lesson.Practice,guide.Step);
        guide.Observe(100,true);
        Assert.False(guide.Talking);
        guide.InvalidStroke(null,true);
        Assert.AreEqual(Lesson.TooLong,guide.Step);
        guide.Next();
        Assert.AreEqual(Lesson.Income,guide.Step);
        guide.Next();
        guide.InvalidStroke(null,true);
        Assert.AreEqual(Lesson.Practice,guide.Step);
        guide.InvalidStroke(new Cell(10,10),false);
        Assert.AreEqual(Lesson.Blocked,guide.Step);
        guide.Next();
        guide.Launched();
        guide.InvalidStroke(new Cell(9,10),false);
        Assert.AreEqual(Lesson.Play,guide.Step);
        guide.Observe(150,true);
        foreach (var expected in new[]{Lesson.Gained,Lesson.Ways,Lesson.Capture,Lesson.Shrink,Lesson.Raid,Lesson.Exchange})
        {
            Assert.AreEqual(expected,guide.Step);
            guide.Next();
        }
        guide.Observe(150,false);
        Assert.False(guide.Talking);
        guide.Observe(150,true);
        Assert.AreEqual(Lesson.Upgrade,guide.Step);
        guide.Next();
        guide.Observe(160,true);
        Assert.False(guide.Talking);
    }

    [Test] public void S06_S21_ObstacleContactIncludesDiagonalCornersAndClearsOnRetry()
    {
        int[] map=new int[Width*Height];
        for (int i=0;i<100;i++)
        {
            map[new Cell(10+i%10,10+i/10).Index]=1;
            map[new Cell(60+i%10,10+i/10).Index]=2;
        }
        var wall=new Cell(22,16);
        map[wall.Index]=-1;
        var g=new Expansion(map,new[]{0,1,1,0,0,0,0},25,maxLength:12);
        g.Begin(new Cell(19,16));
        g.Drag(new Cell(32,16));
        Assert.AreEqual(wall,g.BlockedAt);
        Assert.False(g.ExceededLimit);
        g.Begin(new Cell(19,15));
        g.Drag(new Cell(21,15));
        g.Drag(new Cell(22,16));
        Assert.AreEqual(wall,g.BlockedAt);
        g.Begin(new Cell(19,15));
        g.Drag(new Cell(21,15));
        g.Drag(new Cell(21,16));
        g.Drag(new Cell(22,17));
        Assert.AreEqual(wall,g.BlockedAt);
        g.Begin(new Cell(19,13));
        g.Drag(new Cell(32,13));
        Assert.True(g.ExceededLimit);
        Assert.IsNull(g.BlockedAt);
        g.Begin(new Cell(19,13));
        g.Drag(new Cell(23,13));
        g.Drag(new Cell(21,13));
        Assert.IsNull(g.BlockedAt);
        Assert.False(g.ExceededLimit);
        Assert.AreEqual(0,g.Draft.Count);
    }

    [Test] public void T13_S21_NarrationAndSugarSheetAreAvailable()
    {
        var panel=Resources.Load<Texture2D>("Narration");
        Assert.NotNull(panel);
        Assert.AreEqual(3.04f,panel.width/(float)panel.height,.05f);
        var sheet=Resources.Load<Texture2D>("sugar-sprite") ?? Resources.Load<Texture2D>("Sugar sprite");
        Assert.NotNull(sheet);
        Assert.AreEqual(1.5f,sheet.width/(float)sheet.height,.01f);
    }
}
