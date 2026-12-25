using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        /// <summary>Where a team last saw an enemy hero, and in what state.</summary>
        sealed class Sighting
        {
            public Unit Hero;
            public Vec2 Position, Heading;
            public float SeenAt, Health = 1f;
        }

        /// <summary>The waves of one lane as a team sees them.</summary>
        struct LaneView
        {
            /// <summary>Enemy minions in sight, and the one closest to our base.</summary>
            public int Enemies;
            public Vec2 EnemyFront, OurFront;
            public bool HasFront;
        }

        /// <summary>
        /// What one team knows and plans. It is fed only by what its heroes see and by what the game announces to everyone,
        /// so bots can be surprised, misled and ambushed like people.
        /// </summary>
        sealed class TeamMind
        {
            public int Team;
            public BotLevel Level;
            public readonly List<Sighting> Enemies = new List<Sighting>();
            /// <summary>When the team believes each camp is back.</summary>
            public readonly float[] CampBackAt = new float[ShrineCamp + 1];
            public readonly LaneView[] Lanes = new LaneView[MapLayout.LaneCount];
            public readonly TeamCall Call = new TeamCall();
            public float NextReview;
            public readonly float[] PushedAt = { -99f, -99f, -99f };
            /// <summary>When a teammate last stood near each named place.</summary>
            public readonly float[] SeenAt = new float[Places.All.Length];

            /// <summary>How long a sighting is worth anything, in seconds.</summary>
            public float Memory => Level == BotLevel.Easy ? 5f : Level == BotLevel.Normal ? 14f : 26f;
            /// <summary>How far ahead the team prepares for a tide or a waking lair.</summary>
            public float Foresight => Level == BotLevel.Easy ? 0f : Level == BotLevel.Normal ? 12f : 20f;
        }

        const float WalkingSpeed = 5.4f;
        readonly TeamMind[] _minds = new TeamMind[2];

        void SetUpMinds()
        {
            for (int team = 0; team < 2; team++)
            {
                var mind = _minds[team] = new TeamMind { Team = team, Level = Config.BotLevels[team] };
                // Everyone knows where the others start.
                foreach (var hero in Heroes) if (hero.Team != team) mind.Enemies.Add(new Sighting { Hero = hero, Position = hero.Position });
                Array.Copy(_campRespawnAt, mind.CampBackAt, _campRespawnAt.Length);
            }
        }

        void UpdateMinds()
        {
            foreach (var mind in _minds)
            {
                foreach (var s in mind.Enemies) Remember(mind, s);
                for (int i = 0; i < BossCamp; i++) if (mind.CampBackAt[i] <= Time && LooksEmpty(mind, i)) mind.CampBackAt[i] = Time + 30f;
                WatchLanes(mind);
                foreach (var ally in Heroes)
                {
                    if (!ally.Alive || ally.Team != mind.Team) continue;
                    for (int i = 0; i < Places.All.Length; i++) if (Vec2.SqrDistance(ally.Position, Places.All[i].Center) < 25f) mind.SeenAt[i] = Time;
                }
            }
        }

        void Remember(TeamMind mind, Sighting s)
        {
            Unit hero = s.Hero;
            if (!hero.Alive)
            {
                // Deaths and return times are on everyone's screen.
                (s.Position, s.Heading, s.SeenAt, s.Health) = (MapLayout.SpawnPoint(hero.Team), Vec2.Zero, hero.RespawnAt, 1f);
                return;
            }
            if (!hero.VisibleTo[mind.Team]) return;
            Vec2 step = hero.Position - s.Position;
            if (Time - s.SeenAt < 0.3f) { if (step.SqrLength > 0.002f) s.Heading = step.Normalized; else if (s.Heading.SqrLength > 0f) s.Heading = s.Heading * 0.9f; }
            else s.Heading = Vec2.Zero;
            (s.Position, s.SeenAt, s.Health) = (hero.Position, Time, hero.HpFraction);
        }

        /// <summary>True if a teammate stands at a camp that should be awake and nobody is home.</summary>
        bool LooksEmpty(TeamMind mind, int camp)
        {
            bool looking = false;
            foreach (var ally in Heroes) looking |= ally.Alive && ally.Team == mind.Team && Vec2.SqrDistance(ally.Position, MapLayout.Camps[camp].Center) < 49f;
            return looking && _campRespawnAt[camp] != float.MaxValue;
        }

        /// <summary>The team that took a camp knows when it returns. The boss and the shrine are announced to all.</summary>
        void NoteCampTaken(Unit monster, Unit killer)
        {
            foreach (var mind in _minds)
                if (monster.Kind != UnitKind.Camp || (killer != null && killer.Team == mind.Team)) mind.CampBackAt[monster.CampIndex] = _campRespawnAt[monster.CampIndex];
        }

        void WatchLanes(TeamMind mind)
        {
            for (int i = 0; i < mind.Lanes.Length; i++) mind.Lanes[i] = default;
            foreach (var u in Units)
            {
                if (u.Kind != UnitKind.Minion || !u.Alive) continue;
                ref LaneView lane = ref mind.Lanes[u.Lane];
                float progress = Progress(u.Position, mind.Team);
                if (u.Team == mind.Team) { if (!lane.HasFront || progress > Progress(lane.OurFront, mind.Team)) { lane.OurFront = u.Position; lane.HasFront = true; } }
                else if (u.VisibleTo[mind.Team]) { if (lane.Enemies++ == 0 || progress < Progress(lane.EnemyFront, mind.Team)) lane.EnemyFront = u.Position; }
            }
        }

        // ---- Guessing ----------------------------------------------------------------------

        static float Strength(Unit hero, float health) => (hero.Level + 5f + hero.Items.Count) * (0.35f + 0.65f * health);

        /// <summary>An enemy's likely strength. Out of sight they recover, as far as anyone can tell.</summary>
        float Strength(Sighting s) => Strength(s.Hero, Math.Min(1f, s.Health + Math.Max(0f, Time - s.SeenAt) * 0.02f));

        bool Remembers(TeamMind mind, Sighting s) => Time - s.SeenAt <= mind.Memory;

        /// <summary>How likely an enemy is within a radius of a point some seconds from now, from 0 to 1.</summary>
        float Chance(TeamMind mind, Sighting s, Vec2 p, float radius, float ahead)
        {
            float since = Time + ahead - s.SeenAt;
            if (since < 0f) return 0f;
            if (!Remembers(mind, s)) return mind.Level == BotLevel.Easy ? 0f : 0.08f;
            float walked = since * WalkingSpeed, reach = radius + walked;
            float gap = Vec2.Distance(p, s.Position + s.Heading * Math.Min(walked * 0.5f, 12f));
            if (gap >= reach) return 0f;
            return radius / (radius + walked * 0.45f) * Math.Min(1f, (reach - gap) / radius);
        }

        /// <summary>The enemy strength to expect around a point some seconds from now.</summary>
        float Danger(TeamMind mind, Vec2 p, float ahead)
        {
            float danger = 0f;
            foreach (var s in mind.Enemies) danger += Strength(s) * Chance(mind, s, p, 9f, ahead);
            return danger;
        }

        /// <summary>How dangerous a team believes a spot is, from what it has seen: 0 is safe, and one healthy hero is about 6 to 20.</summary>
        public float BelievedDanger(int team, Vec2 p) => Danger(_minds[team], p, 0f);

        /// <summary>Which way an enemy was seen moving.</summary>
        Vec2 HeadingOf(int team, Unit enemy)
        {
            foreach (var s in _minds[team].Enemies) if (s.Hero == enemy) return s.Heading;
            return Vec2.Zero;
        }

        /// <summary>The tide in force some seconds from now.</summary>
        int PhaseIn(float seconds) => Time + seconds < NextShiftAt ? Nav.Phase : 1 - Nav.Phase;

        /// <summary>Seconds to walk to a named place, or infinity if its door stays closed.</summary>
        float WalkTime(Unit u, Place place) => place.WalkFrom(u.Position, Nav.Phase) / Math.Max(3f, u.MoveSpeed);
    }
}
