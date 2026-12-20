using System;

namespace Anty
{
    public enum Order : byte { Begin, Drag, Cancel, Raid, Buy, Choose, Reroll }

    public readonly struct MatchOrder
    {
        public readonly int Seat, Value;
        public readonly Order Kind;
        public MatchOrder(int seat,Order kind,int value=0)
        {
            Seat=seat;
            Kind=kind;
            Value=value;
        }

        public bool Valid(int humans) => Seat>=1 && Seat<=6 && (humans & (1<<Seat))!=0 && Kind switch
        {
            Order.Begin or Order.Drag => (uint)Value<Expansion.Width*Expansion.Height,
            Order.Raid => Value>=1 && Value<=6,
            Order.Buy or Order.Choose => (uint)Value<3,
            Order.Cancel or Order.Reroll => Value==0,
            _=>false
        };
    }

    public sealed partial class Expansion
    {
        int lastHumans;
        public double PenRemaining(int seat) => Limit(seat)-plans[seat].distance;

        // Network players use independent sketches. Only the seat assigned by the host
        // is switched into the existing single-player input rules for this command.
        public bool ApplyOrder(MatchOrder order,int humans)
        {
            int id=order.Seat, value=order.Value;
            if (Finished || !order.Valid(humans) || ants[id]==0) return false;
            var plan=plans[id];
            var saved=draft;
            int player=drawingPlayer;
            double distance=length;
            try
            {
                draft=plan.points;
                drawingPlayer=id;
                length=plan.distance;
                var cell=new Cell(value%Width,value/Width);
                switch (order.Kind)
                {
                    case Order.Begin: Begin(cell,id); return draft.Count>0;
                    case Order.Drag:
                        if (draft.Count==0) return false;
                        int before=Available(id);
                        Drag(cell);
                        return draft.Count!=0 || Available(id)<before;
                    case Order.Cancel: Cancel(); return true;
                    case Order.Raid: return Invade(value,id);
                    case Order.Buy: return Buy(id,(Upgrade)value);
                    case Order.Choose: return Choose(id,value);
                    case Order.Reroll: return Reroll(id);
                    default: return false;
                }
            }
            finally
            {
                plan.distance=length;
                draft=saved;
                drawingPlayer=player;
                length=distance;
            }
        }

        public void StepOnline(int humans)
        {
            for (int id=1;id<=6;id++)
            {
                int bit=1<<id;
                var p=plans[id];
                if ((lastHumans & ~humans & bit)!=0 ||
                    ((humans & bit)!=0 && p.points.Count>0 && Owner(p.points[0])!=id))
                {
                    p.points.Clear();
                    p.samples.Clear();
                    p.distance=p.credit=0;
                }
            }
            lastHumans=humans;
            Think(1,humans);
            Tick();
        }

        // Cheap periodic drift check for ordered replays across different runtimes.
        public int MatchStamp()
        {
            unchecked
            {
                int result=Ticks;
                void Mix(int n) => result=result*31+n;
                foreach (int n in owners) Mix(n);
                for (int id=1;id<=6;id++)
                {
                    var c=colonies[id];
                    Mix(ants[id]); Mix(ranks[id]); Mix(siteOwners[id]);
                    Mix((int)Math.Round(c.Ink*100)); Mix(c.SpeedLevel); Mix(c.LengthLevel);
                    Mix(c.Deadline); Mix(c.Kills); Mix(c.Losses);
                    foreach (int n in c.stacks) Mix(n);
                    if (c.Deadline>0) foreach (Card card in c.choices) Mix((int)card);
                }
                foreach (var t in trips) { Mix(t.Serial); Mix(t.Player); Mix(t.Destination); }
                return result;
            }
        }
    }
}
