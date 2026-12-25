using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Emberveil.Sim;

/// <summary>Plays bot matches with fixed seeds and measures where heroes go, where they die and what they fight over.</summary>
static class Lab
{
    const int W = 176, H = 112;

    sealed class Result
    {
        public double[] Heat = new double[W * H];
        public Dictionary<string, double> Time = new Dictionary<string, double>();
        public Dictionary<string, double> Jobs = new Dictionary<string, double>();
        public List<Vec2> Kills = new List<Vec2>();
        public List<float> Towers = new List<float>();
        public float Length, FirstKill = -1f;
        public int Winner, Boss, Shrine, Unseen, Hidden, Steps, Blessings;
        /// <summary>Seconds any hero spent near each named place, and what happened how often.</summary>
        public double[] Places = new double[Emberveil.Sim.Places.All.Length];
        public Dictionary<string, int> Used = new Dictionary<string, int>();
        public double StoneTime;
        public double Milliseconds;
        public string Log = "";
    }

    static string Area(Vec2 p)
    {
        if (MapLayout.InBase(p)) return "bases";
        if (MapLayout.DistanceToLane(p, 1) <= 6f) return "middle lane";
        if (MapLayout.DistanceToLane(p, 0) <= 6f) return "north lane";
        if (MapLayout.DistanceToLane(p, 2) <= 6f) return "south lane";
        if (Vec2.Distance(p, MapLayout.BossPosition) <= 10.5f) return "the Maw";
        if (Math.Abs(p.X) <= 8f && p.Y < -13f && p.Y > -32f) return "Sunken Court";
        if (Math.Abs(p.X) <= 9f) return "river";
        return p.Y > 0f ? "Highwood (north forest)" : "Drowned Quarter (south ruins)";
    }

    static bool IsWild(string area) => area != "bases" && !area.EndsWith("lane");

    static string Name(Unit u) => u == null ? "nobody" : u.IsHero ? (u.Team == 0 ? "Dawn " : "Dusk ") + u.Hero.Id : u.Kind.ToString();

    static string Tell(MatchSim sim, SimEvent e)
    {
        string where = " at " + Places.Near(e.Position).Name;
        switch (e.Type)
        {
            case SimEventType.TeamCall: return $"    {(e.Flag ? "Dusk" : "Dawn")} calls {(CallKind)e.Index} {(e.Index == 3 ? "lane " + e.Target : where)}{(e.Value > 0f ? $", opens in {e.Value:F0} s" : "")}";
            case SimEventType.HeroKill: return $"{Name(sim.Find(e.Source))} kills {Name(sim.Find(e.Target))}{where}";
            case SimEventType.ObjectiveTaken: return (e.Index == 0 ? "Dawn" : "Dusk") + (e.Flag ? " takes the Maw" : " takes the Court");
            case SimEventType.StructureDown: return $"    *** {(e.Index == 0 ? "Dawn" : "Dusk")} loses a building{where}";
            case SimEventType.BridgeShift: return e.Index == 0 ? "Day" : "Night";
            default: return null;
        }
    }

    static bool CrossesWall(Vec2 a, Vec2 b, int phase)
    {
        int steps = (int)(Vec2.Distance(a, b) / 0.1f) + 1;
        for (int i = 0; i <= steps; i++) { int cell = MapGrid.IndexOf(Vec2.Lerp(a, b, i / (float)steps)); if (cell >= 0 && MapGrid.KindOf(cell, phase) == GroundKind.Wall) return true; }
        return false;
    }

    static Result Play(int seed, BotLevel dawn, BotLevel dusk, bool tell = false)
    {
        var sim = new MatchSim(new MatchConfig { Seed = seed * 7919, BotLevels = new[] { dawn, dusk } });
        var r = new Result();
        var clock = Stopwatch.StartNew();
        var unseenAt = new float[10]; var hiddenAt = new float[10];
        for (int i = 0; i < 10; i++) unseenAt[i] = hiddenAt[i] = -99f;
        var dashFrom = new Vec2?[10];
        while (sim.Winner < 0 && sim.Time < 2400f)
        {
            var started = (Vec2?[])dashFrom.Clone();
            sim.Step();
            r.Steps++;
            foreach (var u in sim.Heroes)
            {
                if (u.DashTime <= 0f) dashFrom[u.HeroSlot] = null; else if (dashFrom[u.HeroSlot] == null) dashFrom[u.HeroSlot] = u.Position;
                if (!u.Alive) continue;
                if (!u.VisibleTo[1 - u.Team]) unseenAt[u.HeroSlot] = sim.Time;
                if (sim.IsHidden(u)) hiddenAt[u.HeroSlot] = sim.Time;
                if (r.Steps % 6 != 0) continue;
                int x = (int)(u.Position.X + 88f), y = (int)(u.Position.Y + 56f);
                if (x >= 0 && y >= 0 && x < W && y < H) r.Heat[y * W + x] += 0.2;
                string area = Area(u.Position);
                r.Time[area] = r.Time.GetValueOrDefault(area) + 0.2;
                for (int i = 0; i < r.Places.Length; i++) if (Vec2.SqrDistance(u.Position, Places.All[i].Center) < 25f) r.Places[i] += 0.2;
                string job = sim.IntentOf(u) + (area == "middle lane" ? "|middle" : "|elsewhere");
                r.Jobs[job] = r.Jobs.GetValueOrDefault(job) + 0.2;
            }
            if (r.Steps % 30 == 0) r.StoneTime += sim.Spots.Count(s => s.Owner >= 0) / 4.0;
            foreach (var e in sim.Events)
            {
                void Count(string what) => r.Used[what] = r.Used.GetValueOrDefault(what) + 1;
                if (e.Type == SimEventType.StoneTurned) Count("stone at " + Places.Near(e.Position).Name);
                if (e.Type == SimEventType.SpotUsed) Count((sim.Spots[e.Index].Kind == SpotKind.Rune ? "rune at " : "spring at ") + Places.Near(e.Position).Name);
                if (e.Type == SimEventType.Cast && sim.Find(e.Source).Hero.Abilities[e.Index].Kind == AbilityKind.Dash) Count("dash");
                if (e.Type == SimEventType.DashEnd && started[sim.Find(e.Source).HeroSlot] is Vec2 start && CrossesWall(start, e.Position, sim.Nav.Phase))
                {
                    Count("dash through a wall");
                    Count("wall dash near " + Places.Near(Vec2.Lerp(start, e.Position, 0.5f)).Name);
                }
                if (e.Type == SimEventType.Blessed) r.Blessings++;
                if (e.Type == SimEventType.TeamCall && e.Index == (int)CallKind.Push) Count("push " + new[] { "north", "middle", "south" }[e.Target]);
                if (e.Type == SimEventType.StructureDown) { Unit fallen = sim.Find(e.Target); if (fallen != null && fallen.Lane >= 0) Count("tower lost " + new[] { "north", "middle", "south" }[fallen.Lane]); }
                if (e.Type == SimEventType.Death && sim.Find(e.Target) is Unit fell && fell.IsHero && sim.Find(e.Source) is Unit by2 && !by2.IsHero) Count("hero killed by " + (by2.IsMonster ? "monster" : by2.IsStructure ? "tower" : "minion"));
                if (e.Type == SimEventType.Death && sim.Find(e.Target) is Unit dead && dead.Kind == UnitKind.Camp) Count($"{dead.Camp} at {Places.Near(dead.Home).Name}{(sim.Find(e.Source) is Unit by && by.IsHero && (by.Team == 0) != dead.Home.X < 0f ? " (stolen)" : "")}");
                if (tell && Tell(sim, e) is string line) Console.WriteLine($"{(int)sim.Time / 60}:{(int)sim.Time % 60:00} {line}");
                if (e.Type == SimEventType.ObjectiveTaken) { if (e.Flag) r.Boss++; else r.Shrine++; }
                if (e.Type == SimEventType.StructureDown) r.Towers.Add(sim.Time / 60f);
                if (e.Type != SimEventType.HeroKill) continue;
                r.Kills.Add(e.Position);
                if (r.FirstKill < 0f) r.FirstKill = sim.Time;
                Unit killer = sim.Find(e.Source);
                if (killer == null || !killer.IsHero) continue;
                if (sim.Time - unseenAt[killer.HeroSlot] < 4f) r.Unseen++;
                if (sim.Time - hiddenAt[killer.HeroSlot] < 4f) r.Hidden++;
            }
        }
        r.Milliseconds = clock.Elapsed.TotalMilliseconds;
        r.Length = sim.Time / 60f;
        r.Winner = sim.Winner;
        return r;
    }

    static void Main(string[] args)
    {
        int matches = int.Parse(args[0]);
        string Option(string name, string fallback) => args.Skip(2).Where(a => a.StartsWith(name + "=")).Select(a => a.Substring(name.Length + 1)).FirstOrDefault() ?? fallback;
        BotLevel Level(string name) => (BotLevel)Enum.Parse(typeof(BotLevel), Option(name, "normal"), true);
        BotLevel dawn = Level("dawn"), dusk = Level("dusk");
        int first = int.Parse(Option("first", "1"));
        // One match, told as a story.
        if (Option("tell", "") != "") { Play(int.Parse(Option("tell", "1")), dawn, dusk, true); return; }
        // Only the rules, on one thread, to see what a step costs.
        if (Option("speed", "") != "")
        {
            long steps = 0;
            var ready = Stopwatch.StartNew();
            new MatchSim(new MatchConfig()).Step();
            Console.WriteLine($"first match ready after {ready.Elapsed.TotalMilliseconds:F0} ms");
            var watch = Stopwatch.StartNew();
            for (int seed = 1; seed <= matches; seed++) { var sim = new MatchSim(new MatchConfig { Seed = seed * 7919 }); while (sim.Winner < 0 && sim.Time < 2400f) { sim.Step(); steps++; } }
            Console.WriteLine($"{watch.Elapsed.TotalMilliseconds * 1000 / steps:F0} us a step");
            return;
        }
        var clock = Stopwatch.StartNew();
        var all = new Result[matches];
        Parallel.For(0, matches, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Option("threads", "6")) }, i => all[i] = Play(first + i, dawn, dusk));

        var grid = new NavGrid();
        bool Ground(int i) { Vec2 c = MapGrid.CenterOf(i); return grid.IsWalkable(c, 0) || grid.IsWalkable(c, 1); }
        var heat = new double[W * H];
        foreach (var r in all) for (int i = 0; i < heat.Length; i++) heat[i] += r.Heat[i] / matches;
        var kills = all.SelectMany(r => r.Kills).ToList();
        double Mean(Func<Result, double> f) => all.Average(f);
        float[] length = all.Select(r => r.Length).OrderBy(x => x).ToArray();

        var outside = Enumerable.Range(0, W * H).Where(i => Ground(i) && Area(MapGrid.CenterOf(i)) != "bases").Select(i => heat[i]).OrderByDescending(x => x).ToArray();
        double total = outside.Sum(), sum = 0; int most = 0;
        while (sum < total * 0.8) sum += outside[most++];
        double spread = 100.0 * most / outside.Length, untouched = 100.0 * outside.Count(v => v < 0.1) / outside.Length;
        double wild = 100.0 * kills.Count(p => IsWild(Area(p))) / Math.Max(1, kills.Count), shrine = Mean(r => r.Shrine);

        string Mark(bool ok) => ok ? "ok" : "--";
        Console.WriteLine($"{Path.GetFileNameWithoutExtension(args[1])}: {matches} matches, {dawn} against {dusk}, {clock.Elapsed.TotalSeconds:F0} s");
        Console.WriteLine($"  [{Mark(spread >= 40)}] ground that carries 80% of hero time  {spread:F1}%  (at least 40)");
        Console.WriteLine($"  [{Mark(untouched < 15)}] ground nearly untouched               {untouched:F1}%  (under 15)");
        Console.WriteLine($"  [{Mark(wild >= 40)}] kills away from lanes and bases       {wild:F1}%  (at least 40)");
        Console.WriteLine($"  [{Mark(shrine >= 2 && shrine <= 4)}] shrine captures a match               {shrine:F2}  (2 to 4)");
        // A named place counts as used when heroes spent at least three seconds there.
        var places = Enumerable.Range(0, Places.All.Length).Select(i => (Places.All[i], Share: 100.0 * all.Count(r => r.Places[i] >= 3) / matches)).OrderBy(x => x.Share).ToArray();
        Console.WriteLine($"  [{Mark(places[0].Share > 50)}] named places used in most matches     {places.Count(x => x.Share > 50)} of {places.Length}; least used: {string.Join(", ", places.Take(4).Select(x => $"{x.Item1.Name} ({x.Item1.Center.X:F0}, {x.Item1.Center.Y:F0}) {x.Share:F0}%"))}");
        double share = 100.0 * all.Count(r => r.Winner == 0) / matches;
        Console.WriteLine($"  [{Mark(share >= 48 && share <= 52)}] Dawn wins                             {share:F1}%  (48 to 52; luck alone gives +-{100.0 / Math.Sqrt(matches):F1})");
        Console.WriteLine($"  [{Mark(all.Count(r => r.Length < 8) * 20 <= matches)}] matches under 8 min                   {100.0 * all.Count(r => r.Length < 8) / matches:F1}%  (at most 5), under 9 min {100.0 * all.Count(r => r.Length < 9) / matches:F1}%, over 20 min {100.0 * all.Count(r => r.Length > 20) / matches:F1}%, longest {length[matches - 1]:F1}");
        Console.WriteLine($"  length {length[matches / 10]:F1} / {length[matches / 2]:F1} / {length[matches * 9 / 10]:F1} min (10%, half, 90%); Dawn {all.Count(r => r.Winner == 0)}, Dusk {all.Count(r => r.Winner == 1)}, unfinished {all.Count(r => r.Winner < 0)}");
        Console.WriteLine($"  kills {Mean(r => r.Kills.Count):F1}, first after {Mean(r => r.FirstKill):F0} s; boss {Mean(r => r.Boss):F2}; killer unseen in the last 4 s {100.0 * all.Sum(r => r.Unseen) / Math.Max(1, kills.Count):F0}%, from brush {100.0 * all.Sum(r => r.Hidden) / Math.Max(1, kills.Count):F0}%; step {1000 * all.Sum(r => r.Milliseconds) / all.Sum(r => (double)r.Steps):F0} us");
        Console.WriteLine("  buildings fall after " + string.Join(", ", Enumerable.Range(0, 12).Where(n => all.Count(r => r.Towers.Count > n) * 2 > matches).Select(n => $"{all.Where(r => r.Towers.Count > n).Average(r => r.Towers[n]):F1}")) + " min");
        if (Option("areas", "1") == "1")
        {
            double time = all.Sum(r => r.Time.Values.Sum());
            double Job(string name) => 100 * all.Sum(r => r.Jobs.GetValueOrDefault(name)) / time;
            Console.WriteLine("  time by job (of it in the middle lane): " + string.Join(", ", all.SelectMany(r => r.Jobs.Keys).Select(k => k.Split('|')[0]).Distinct()
                .OrderByDescending(j => Job(j + "|middle") + Job(j + "|elsewhere")).Select(j => $"{j} {Job(j + "|middle") + Job(j + "|elsewhere"):F0}% ({Job(j + "|middle"):F0})")));
            Console.WriteLine("  used a match: " + string.Join(", ", all.SelectMany(r => r.Used.Keys).Distinct().OrderBy(k => k).Select(k => $"{k} {Mean(r => r.Used.GetValueOrDefault(k)):F1}"))
                + $"; blessings {Mean(r => r.Blessings):F1}; stones lit {100 * all.Sum(r => r.StoneTime) / all.Sum(r => r.Length * 60.0):F0}% of the time");
            int ground = Enumerable.Range(0, W * H).Count(Ground);
            foreach (var g in Enumerable.Range(0, W * H).Where(Ground).GroupBy(i => Area(MapGrid.CenterOf(i))).OrderByDescending(g => g.Count()))
                Console.WriteLine($"  {g.Key,-30} ground {100.0 * g.Count() / ground,5:F1}%  time {100 * all.Sum(r => r.Time.GetValueOrDefault(g.Key)) / time,5:F1}%  kills {100.0 * kills.Count(p => Area(p) == g.Key) / Math.Max(1, kills.Count),5:F1}%");
        }
        using var file = new StreamWriter(args[1]);
        var killsAt = new int[W * H];
        foreach (var p in kills) { int i = MapGrid.IndexOf(p); if (i >= 0) killsAt[i]++; }
        for (int i = 0; i < W * H; i++) { Vec2 c = MapGrid.CenterOf(i); file.WriteLine($"{i % W},{i / W},{(grid.IsWalkable(c, 0) ? 1 : 0) + (grid.IsWalkable(c, 1) ? 2 : 0)},{heat[i]:F4},{killsAt[i]}"); }
    }
}
