using static Anty.Expansion;

namespace Anty
{
    public enum Lesson
    {
        Goal, Pen, Loop, Practice, Play, Gained, Ways, Capture, Shrink, Raid, Exchange,
        TooLong, Income, Blocked, Upgrade
    }

    // A guide observes one real match. No bonus resources, AI orders or scripted captures.
    public sealed class FirstMatchTutorial
    {
        public Lesson Step { get; private set; } = Lesson.Goal;
        public bool Talking => Step!=Lesson.Practice && Step!=Lesson.Play;
        public Cell Obstacle { get; private set; }
        readonly int startingArea;
        bool expanded, upgradeShown, lengthShown, obstacleShown;
        Lesson resume;

        public FirstMatchTutorial(int area) => startingArea=area;

        public void Next()
        {
            Step=Step switch
            {
                Lesson.Goal=>Lesson.Pen,
                Lesson.Pen=>Lesson.Loop,
                Lesson.Loop=>Lesson.Practice,
                Lesson.Gained=>Lesson.Ways,
                Lesson.Ways=>Lesson.Capture,
                Lesson.Capture=>Lesson.Shrink,
                Lesson.Shrink=>Lesson.Raid,
                Lesson.Raid=>Lesson.Exchange,
                Lesson.Exchange or Lesson.Upgrade=>Lesson.Play,
                Lesson.TooLong=>Lesson.Income,
                Lesson.Income or Lesson.Blocked=>resume,
                _=>Step
            };
        }

        public void Launched()
        {
            if (Step==Lesson.Practice) Step=Lesson.Play;
        }

        public void Observe(int area,bool canUpgrade)
        {
            if (Step!=Lesson.Play) return;
            if (!expanded && area>startingArea)
            {
                expanded=true;
                Step=Lesson.Gained;
            }
            else if (canUpgrade && !upgradeShown)
            {
                upgradeShown=true;
                Step=Lesson.Upgrade;
            }
        }

        public void InvalidStroke(Cell? obstacle,bool tooLong)
        {
            if (Talking) return;
            resume=Step;
            if (obstacle.HasValue)
            {
                if (obstacleShown) return;
                obstacleShown=true;
                Obstacle=obstacle.Value;
                Step=Lesson.Blocked;
            }
            else if (tooLong && !lengthShown)
            {
                lengthShown=true;
                Step=Lesson.TooLong;
            }
        }

        // Map generation reserves the 26x26 cells around each home.
        public static Cell[] Example(Cell home)
        {
            int side=home.X<Width/2 ? 1 : -1;
            Cell At(int x,int y) => new(home.X+side*x,home.Y+y);
            return new[]{At(3,-3),At(12,-8),At(12,8),At(3,3)};
        }
    }
}
