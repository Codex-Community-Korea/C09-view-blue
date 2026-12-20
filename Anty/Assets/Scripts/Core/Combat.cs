using System;
using System.Collections.Generic;

namespace Anty
{
    public sealed partial class Expansion
    {
        const double Epsilon = 1e-8;
        double now;
        public enum Hit { Death, Cut, Shield }
        public event Action<Hit,double,double> Impact;
        double contactTime;

        // The cutting ant is at the crossing. Its victim may already be far away.
        void Report(Hit hit, Trip trip)
        {
            if (Impact==null) return;
            var times=trip.Times;
            int i=Array.BinarySearch(times,contactTime);
            if (i<0) i=~i;
            i=Math.Min(i,times.Length-1);
            int prev=Math.Max(0,i-1);
            Cell a=trip.Path[prev], b=trip.Path[i];
            double t=times[i]==times[prev] ? 0 : Math.Clamp((contactTime-times[prev])/(times[i]-times[prev]),0,1);
            Impact(hit,a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
        }

        enum Kind { Collision, Trail, Arrival }
        readonly struct Contact
        {
            public readonly double Time;
            public readonly Kind Type;
            public readonly Trip Actor, Target;
            public Contact(double time, Kind type, Trip actor, Trip target = null)
            {
                Time = time;
                Type = type;
                Actor = actor;
                Target = target;
            }
        }

        readonly List<Contact> events = new();
        readonly HashSet<Trip> victims = new();
        readonly List<Trip> arrivals = new();

        void Launch(Trip trip)
        {
            trip.Serial=++sequence;
            trip.MaxLength=trip.IsRaid ? double.PositiveInfinity : Limit(trip.Player);
            Launched?.Invoke(trip);
            foreach (var other in trips)
                if (other.Player != trip.Player) Schedule(trip, other);
            trips.Add(trip);
            events.Add(new Contact(trip.Times[^1], Kind.Arrival, trip));
        }

        // Unit grid segments meet at vertices, diagonal midpoints, or along a shared edge.
        // Launch speed is fixed, so times can be computed once, independently of tick rate.
        void Schedule(Trip a, Trip b)
        {
            void Cross(double ta, double tb)
            {
                double time = Math.Max(ta,tb);
                if (time > Math.Min(a.Times[^1],b.Times[^1]) + Epsilon) return;
                if (Math.Abs(ta-tb) <= Epsilon)
                    events.Add(new Contact(time, Kind.Collision, a,b));
                else if (!(ta>tb ? a : b).IsRaid)
                    events.Add(new Contact(time, Kind.Trail, ta > tb ? a : b, ta > tb ? b : a));
            }

            for (int i = 0; i < a.Path.Count; i++)
            for (int j = 0; j < b.Path.Count; j++)
            {
                Cell p = a.Path[i], q = b.Path[j];
                if (p.Index == q.Index) Cross(a.Times[i], b.Times[j]);
                if (i == 0 || j == 0) continue;
                Cell u = a.Path[i-1], v = b.Path[j-1];
                if (u.X+p.X != v.X+q.X || u.Y+p.Y != v.Y+q.Y) continue;
                if (u.Index == q.Index && v.Index == p.Index)
                {
                    double start = Math.Max(a.Times[i-1],b.Times[j-1]);
                    double end = Math.Min(a.Times[i],b.Times[j]);
                    if (start > end + Epsilon) continue;
                    double da = a.Times[i]-a.Times[i-1], db = b.Times[j]-b.Times[j-1];
                    double time = a.Times[i-1] + da*(b.Times[j]-a.Times[i-1])/(da+db);
                    events.Add(new Contact(time,Kind.Collision,a,b));
                }
                else if (p.Index != q.Index)
                    Cross((a.Times[i-1]+a.Times[i])/2,(b.Times[j-1]+b.Times[j])/2);
            }
        }

        public void Tick()
        {
            if (Finished) return;
            now = ++Ticks / 30.0;
            while (events.Count > 0)
            {
                double first = double.PositiveInfinity;
                foreach (var e in events) first = Math.Min(first,e.Time);
                if (first > now + Epsilon) break;
                contactTime=first;
                arrivals.Clear();
                raids.Clear();
                victims.Clear();
                foreach (var e in events)
                    if (e.Type==Kind.Arrival && e.Time<=first+Epsilon && trips.Contains(e.Actor))
                        (e.Actor.IsRaid ? raids : arrivals).Add(e.Actor);
                Resolve(first,Kind.Collision);
                Resolve(first,Kind.Trail);
                foreach (var victim in victims) Kill(victim);
                CaptureBatch(arrivals);
                ResolveRaids(first);
                CheckSurvival();
                Settle(first);
                for (int i = events.Count-1; i >= 0; i--)
                {
                    var e = events[i];
                    if (e.Time <= first + Epsilon || !trips.Contains(e.Actor) ||
                        (e.Target != null && !trips.Contains(e.Target))) events.RemoveAt(i);
                }
                if (Finished) return;
            }
            foreach (var trip in trips) trip.Progress = (now-trip.Times[0])*trip.Velocity;
            EconomyTick();
        }

        void Resolve(double time, Kind kind)
        {
            foreach (var e in events)
            {
                if (e.Type != kind || e.Time > time + Epsilon ||
                    !trips.Contains(e.Actor) || !trips.Contains(e.Target)) continue;
                if (kind == Kind.Trail)
                {
                    if (victims.Contains(e.Target)) continue;
                    var defender = colonies[e.Target.Player];
                    if (defender.Protected)
                    {
                        defender.Protected = false;
                        Report(Hit.Shield,e.Actor);
                    }
                    else
                    {
                        victims.Add(e.Target);
                        colonies[e.Actor.Player].kills++;
                        Report(Hit.Cut,e.Actor);
                    }
                    continue;
                }
                victims.Add(e.Target);
                victims.Add(e.Actor);
            }
        }

        void Kill(Trip trip)
        {
            if (!trips.Remove(trip)) return;
            ants[trip.Player]--;
            colonies[trip.Player].deaths++;
            Report(Hit.Death,trip);
        }
    }
}
