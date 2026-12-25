using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    /// <summary>What a team has agreed to do together.</summary>
    public enum CallKind { None, Court, Maw, Push, Defend, Hunt }

    public sealed partial class MatchSim
    {
        /// <summary>A hero's part in a call: the starter takes the hits, strikers help, and the guard watches the door.</summary>
        enum Role { None, Starter, Striker, Guard }

        /// <summary>The one thing a team does together right now. Everyone without a role keeps the lanes and camps going.</summary>
        sealed class TeamCall
        {
            public CallKind Kind;
            public Vec2 Spot, Gather, Door;
            /// <summary>The lane to push, the lair's camp number, or the hero slot being hunted.</summary>
            public int Index = -1;
            /// <summary>True once enough heroes have gathered to begin.</summary>
            public bool Going;
            public float Since;
            public Role[] Roles = new Role[10];
        }

        /// <summary>A call under consideration, with the heroes who would answer it.</summary>
        sealed class Proposal
        {
            public readonly TeamCall Call = new TeamCall();
            public readonly List<Unit> Crew = new List<Unit>();
            public float Worth;
        }

        // Rewards in gold, counting experience at 0.6 of a gold piece, so everything can be compared as income per second.
        const float CourtWorth = 560f, MawWorth = 1250f, TowerWorth = 1300f, KillWorth = 420f;
        /// <summary>What one hero earns alone in a lane or the forest. A call has to beat this for everyone it takes away.</summary>
        const float UsualIncome = 6.5f;
        const float PushFrom = 240f;

        Proposal _draft = new Proposal(), _best = new Proposal();
        readonly List<Unit> _able = new List<Unit>();

        void ReviewCall(TeamMind mind)
        {
            mind.NextReview = Time + (mind.Level == BotLevel.Easy ? 5f : mind.Level == BotLevel.Normal ? 2f : 1.2f);
            _able.Clear();
            foreach (var bot in _bots)
                if (bot.Hero.Team == mind.Team && bot.Hero.Alive && !bot.Retreating && bot.Hero.HpFraction > 0.45f) _able.Add(bot.Hero);

            _best.Call.Kind = CallKind.None;
            _best.Worth = 0f;
            ProposeLair(mind, CallKind.Court);
            ProposeLair(mind, CallKind.Maw);
            for (int lane = 0; lane < MapLayout.LaneCount; lane++) ProposePush(mind, lane);
            ProposeDefence(mind);
            foreach (var s in mind.Enemies) ProposeHunt(mind, s);
            Adopt(mind);
        }

        void Adopt(TeamMind mind)
        {
            TeamCall call = mind.Call, next = _best.Call;
            bool same = call.Kind == next.Kind && (call.Index == next.Index || next.Kind == CallKind.None);
            if (!same) { call.Going = false; call.Since = Time; }
            (call.Kind, call.Index, call.Spot, call.Gather, call.Door) = (next.Kind, next.Index, next.Spot, next.Gather, next.Door);
            if (call.Kind == CallKind.Push) mind.PushedAt[call.Index] = Time;
            Array.Clear(call.Roles, 0, call.Roles.Length);
            if (call.Kind == CallKind.None) return;

            AssignRoles(mind, _best.Crew);
            if (!same) Emit(SimEventType.TeamCall, target: call.Index, position: call.Spot, value: OpensIn(mind, call), index: (int)call.Kind, flag: mind.Team == 1);
        }

        /// <summary>The toughest hero starts. In a lair, the one who adds the least damage watches the door, if anyone may come.</summary>
        void AssignRoles(TeamMind mind, List<Unit> crew)
        {
            TeamCall call = mind.Call;
            Unit starter = null, guard = null;
            foreach (var u in crew)
            {
                // Beginners often do not hear a call.
                if (mind.Level == BotLevel.Easy && _random.Value() < 0.35f) continue;
                call.Roles[u.HeroSlot] = Role.Striker;
                if (starter == null || Toughness(u) > Toughness(starter)) starter = u;
            }
            if (starter == null) return;
            call.Roles[starter.HeroSlot] = Role.Starter;
            bool lair = call.Kind == CallKind.Court || call.Kind == CallKind.Maw;
            if (!lair || crew.Count < 3 || mind.Level == BotLevel.Easy || EnemiesAlive(mind) < 2) return;
            foreach (var u in crew) if (u != starter && (guard == null || DamageRate(u) < DamageRate(guard))) guard = u;
            call.Roles[guard.HeroSlot] = Role.Guard;
        }

        static float Toughness(Unit u) => u.Hp * (100f + u.Armor);
        /// <summary>Rough damage a second against a monster, skills included.</summary>
        static float DamageRate(Unit u) => (u.Stats.Attack * u.AttackSpeed * (1f + 0.75f * u.Stats.Crit) + u.Stats.Power * 0.35f + 12f + 4f * u.Level) * 0.8f;

        int EnemiesAlive(TeamMind mind)
        {
            int count = 0;
            foreach (var s in mind.Enemies) if (s.Hero.Alive) count++;
            return count;
        }

        float OpensIn(TeamMind mind, TeamCall call) =>
            call.Kind == CallKind.Court || call.Kind == CallKind.Maw ? Math.Max(0f, mind.CampBackAt[call.Index] - Time) : 0f;

        /// <summary>Starts a new draft with nobody in it yet.</summary>
        Proposal Draft(CallKind kind, int index, Vec2 spot)
        {
            _draft.Crew.Clear();
            _draft.Worth = 0f;
            (_draft.Call.Kind, _draft.Call.Index, _draft.Call.Spot, _draft.Call.Gather, _draft.Call.Door) = (kind, index, spot, spot, spot);
            return _draft;
        }

        /// <summary>Keeps the draft if it is worth more than the best so far, after what its crew would earn elsewhere.</summary>
        void Submit(TeamMind mind, float reward, float chance, float seconds)
        {
            float income = reward * chance / Math.Max(4f, seconds);
            // A call already under way is only dropped for something clearly better.
            if (mind.Call.Kind == _draft.Call.Kind && mind.Call.Index == _draft.Call.Index) income *= mind.Call.Going || Time - mind.Call.Since < 8f ? 1.8f : 1.35f;
            _draft.Worth = income - UsualIncome * _draft.Crew.Count;
            if (_draft.Worth <= _best.Worth) return;
            (_best, _draft) = (_draft, _best);
        }

        /// <summary>Chance to come out ahead when one group meets another: even at equal strength, certain at double.</summary>
        static float Odds(float ours, float theirs) => theirs <= 0f ? 1f : Math.Max(0f, Math.Min(1f, (ours / (ours + theirs) - 0.32f) / 0.36f));

        /// <summary>Takes the nearest heroes into the draft's crew, up to a number and a walking time. Returns the slowest walk.</summary>
        float Enlist(int most, float longest, Func<Unit, float> seconds)
        {
            float slowest = 0f;
            while (_draft.Crew.Count < most)
            {
                Unit next = null;
                float nearest = longest;
                foreach (var u in _able)
                {
                    if (_draft.Crew.Contains(u)) continue;
                    float t = seconds(u);
                    if (t < nearest) { nearest = t; next = u; }
                }
                if (next == null) break;
                _draft.Crew.Add(next);
                slowest = nearest;
            }
            return slowest;
        }

        float CrewStrength()
        {
            float sum = 0f;
            foreach (var u in _draft.Crew) sum += Strength(u, u.HpFraction);
            return sum;
        }

        // ---- The two lairs -----------------------------------------------------------------

        void ProposeLair(TeamMind mind, CallKind kind)
        {
            bool maw = kind == CallKind.Maw;
            int camp = maw ? BossCamp : ShrineCamp;
            float opensIn = Math.Max(0f, mind.CampBackAt[camp] - Time);
            if (opensIn > mind.Foresight + 14f) return;

            Place lair = maw ? Places.Maw : Places.Court;
            Proposal p = Draft(kind, camp, lair.Center);
            int least = maw ? 3 : 2, most = maw ? (Time > 420f ? 5 : 4) : 3;
            // The way in may change before anyone arrives, so walking times are read for the tide that will be running then.
            int tide = mind.Foresight > 0f ? PhaseIn(8f) : Nav.Phase;
            float walk = Enlist(most, 17f, u => lair.WalkFrom(u.Position, tide) / Math.Max(3f, u.MoveSpeed));
            if (p.Crew.Count < least || opensIn > walk + mind.Foresight) return;

            float growth = 1f + 0.08f * Time / 60f, damage = 0f, missing = 0f;
            foreach (var u in p.Crew) { damage += DamageRate(u); missing += 1f - u.HpFraction; }
            float fight = (maw ? 4200f : 1900f) * growth / damage;
            float chance = Odds(CrewStrength() * 1.1f, Danger(mind, lair.Center, walk));
            float reward = maw ? MawWorth + Math.Max(0f, Time - 300f) : CourtWorth + missing * 160f;

            Place door = LikelyDoor(mind, lair, tide);
            p.Call.Door = door.Center;
            p.Call.Gather = GatherFor(mind.Team, lair, tide);
            Submit(mind, reward, chance, Math.Max(walk, opensIn) + fight + 3f);
        }

        /// <summary>The door enemies would reach first, judging by where they were last seen.</summary>
        Place LikelyDoor(TeamMind mind, Place lair, int tide)
        {
            Place best = null;
            float nearest = float.MaxValue;
            foreach (var door in Places.DoorsOf(lair))
            {
                if (!door.IsOpen(tide)) continue;
                float sum = 0f;
                foreach (var s in mind.Enemies)
                    sum += Math.Min(60f, door.WalkFrom(Remembers(mind, s) ? s.Position : MapLayout.BasePosition(1 - mind.Team), tide));
                if (sum < nearest) { nearest = sum; best = door; }
            }
            return best;
        }

        /// <summary>Where a team meets before entering a lair: the hill over the Maw, or the hall beside the court.</summary>
        static Vec2 GatherFor(int team, Place lair, int tide)
        {
            Vec2 dawn = lair == Places.Court ? new Vec2(-12.5f, -22f) : tide == 0 ? new Vec2(-17.5f, 21f) : new Vec2(-8f, 11f);
            return MapLayout.Mirror(dawn, team);
        }

        // ---- Lanes and bases ---------------------------------------------------------------

        void ProposePush(TeamMind mind, int lane)
        {
            Unit goal = FindStructure(1 - mind.Team, UnitKind.Tower, lane, 0) ?? FindStructure(1 - mind.Team, UnitKind.Tower, lane, 1)
                ?? FindStructure(1 - mind.Team, UnitKind.Guardian, -1, 0) ?? FindStructure(1 - mind.Team, UnitKind.Core, -1, 0);
            int alive = EnemiesAlive(mind);
            if (goal == null || (Time < PushFrom && alive > 3)) return;

            Proposal p = Draft(CallKind.Push, lane, goal.Position);
            LaneView view = mind.Lanes[lane];
            float walk = Enlist(Time > 540f || alive < 3 ? 5 : Time > 400f ? 4 : 3, 20f, u => Vec2.Distance(u.Position, view.HasFront ? view.OurFront : goal.Position) * 1.15f / u.MoveSpeed);
            if (p.Crew.Count < 2) return;

            // The wave has to get there too: without minions in front, the tower shoots the heroes.
            float wave = view.HasFront ? Math.Max(0f, Vec2.Distance(view.OurFront, goal.Position) - 8f) / 4.1f : 20f;
            float reward = goal.Kind == UnitKind.Core ? 4000f : goal.Kind == UnitKind.Guardian ? 3200f : TowerWorth + goal.Tier * 700f;
            if (IsWarded(1 - mind.Team)) reward *= 0.3f;
            if (_mightUntil[mind.Team] > Time) reward *= 1.4f;
            // Whoever is close enough to come and help counts as half a defender, which makes the outer lanes easier to take.
            float defenders = Danger(mind, goal.Position, walk + 6f);
            foreach (var s in mind.Enemies) if (s.Hero.Alive) defenders += Strength(s) * 0.5f * Math.Max(0f, 1f - Vec2.Distance(s.Position, goal.Position) / 50f);
            // The same road twice in a row is easy to prepare for.
            if (Time - mind.PushedAt[lane] < 45f && !(mind.Call.Kind == CallKind.Push && mind.Call.Index == lane)) reward *= 0.75f;
            // Heroes do less than half their damage to stone; the wave adds the rest.
            float damage = 90f + Time * 0.1f;
            foreach (var u in p.Crew) damage += DamageRate(u) * 0.42f;
            Submit(mind, reward, Odds(CrewStrength(), defenders * 1.15f), Math.Max(walk, wave) + goal.Hp / damage + 4f);
        }

        void ProposeDefence(TeamMind mind)
        {
            foreach (var structure in Units)
            {
                if (!structure.IsStructure || structure.Team != mind.Team || !structure.Alive || !IsVulnerable(structure)) continue;
                int attackers = 0;
                foreach (var s in mind.Enemies) if (s.Hero.Alive && Time - s.SeenAt < 4f && Vec2.Distance(s.Position, structure.Position) < 15f) attackers++;
                bool home = structure.Kind != UnitKind.Tower;
                if (attackers < (home ? 1 : 2)) continue;

                float theirs = Danger(mind, structure.Position, 0f);
                Proposal p = Draft(CallKind.Defend, structure.Id, structure.Position);
                Vec2 at = structure.Position;
                float walk = Enlist(home ? 5 : Math.Min(5, attackers + 1), home ? 40f : 14f, u => Vec2.Distance(u.Position, at) * 1.2f / u.MoveSpeed);
                if (p.Crew.Count == 0) continue;
                Vec2 back = (MapLayout.SpawnPoint(mind.Team) - at).Normalized;
                p.Call.Gather = home ? MapLayout.SpawnPoint(mind.Team) : at + back * 9f;
                float reward = (structure.Kind == UnitKind.Core ? 5000f : home ? 2400f : TowerWorth) * (1.5f - 0.5f * structure.HpFraction);
                Submit(mind, reward, Math.Max(home ? 0.4f : 0f, Odds(CrewStrength() * 1.25f, theirs)), walk + 8f);
            }
        }

        // ---- Catching someone alone ---------------------------------------------------------

        void ProposeHunt(TeamMind mind, Sighting s)
        {
            if (!s.Hero.Alive || Time - s.SeenAt > (mind.Level == BotLevel.Hard ? 5f : 3f) || Time < 60f) return;
            if (IsUnderTower(s.Position, mind.Team) || Progress(s.Position, mind.Team) > 0.8f) return;

            Proposal p = Draft(CallKind.Hunt, s.Hero.HeroSlot, s.Position + s.Heading * 4f);
            float walk = Enlist(s.Health < 0.4f ? 2 : 3, 8f, u => Vec2.Distance(u.Position, s.Position) * 1.2f / u.MoveSpeed);
            if (p.Crew.Count == 0) return;
            float theirs = Danger(mind, s.Position, 2f);
            float chance = Odds(CrewStrength(), theirs * 1.2f) * (0.8f - 0.5f * s.Health);
            Submit(mind, KillWorth + Math.Min(5, s.Hero.Streak) * 50f, chance, walk * 1.5f + 4f);
        }

        // ---- Carrying a call out ------------------------------------------------------------

        void FollowCall(Bot bot, Role role)
        {
            Unit u = bot.Hero;
            TeamMind mind = _minds[u.Team];
            TeamCall call = mind.Call;
            switch (call.Kind)
            {
                case CallKind.Push: HoldLane(bot, call.Index); return;
                case CallKind.Hunt:
                    // One goes straight at them, the others cut off the way home.
                    Vec2 home = (MapLayout.SpawnPoint(1 - u.Team) - call.Spot).Normalized;
                    Head(bot, role == Role.Starter || Vec2.Distance(u.Position, call.Spot) < 7f ? call.Spot : call.Spot + home * 6f);
                    return;
                case CallKind.Defend: Defend(bot, call); return;
                default: TakeLair(bot, mind, call, role); return;
            }
        }

        void TakeLair(Bot bot, TeamMind mind, TeamCall call, Role role)
        {
            Unit u = bot.Hero;
            float opensIn = OpensIn(mind, call);
            if (!call.Going)
            {
                int here = 0, crew = 0;
                foreach (var ally in Heroes)
                {
                    if (call.Roles[ally.HeroSlot] == Role.None || ally.Team != u.Team) continue;
                    crew++;
                    if (Vec2.Distance(ally.Position, call.Gather) < 9f || Vec2.Distance(ally.Position, call.Spot) < 11f) here++;
                }
                call.Going = opensIn < 2f && (here >= crew || here >= (call.Kind == CallKind.Maw ? 3 : 2));
            }
            if (!call.Going)
            {
                if (Vec2.Distance(u.Position, call.Gather) > 5f) { Head(bot, call.Gather + bot.Offset); return; }
                Weave(bot, call.Gather, 3f);
                return;
            }
            if (role == Role.Guard)
            {
                // Watch the door from just inside, and lend a hand if the fight is short of damage.
                Vec2 post = Vec2.Lerp(call.Door, call.Spot, 0.3f);
                if (Vec2.Distance(u.Position, post) > 4.5f) Head(bot, post); else Weave(bot, post, 2.2f);
                u.Input.Focus = AttackFocus.Heroes;
                return;
            }
            if (bot.DoorSince != call.Since)
            {
                bot.DoorSince = call.Since;
                bot.Door = role == Role.Striker && Danger(mind, call.Spot, 0f) > 4f ? SecondDoor(u, call.Kind == CallKind.Maw ? Places.Maw : Places.Court) : null;
            }
            if (bot.Door != null && (!bot.Door.IsOpen(Nav.Phase) || Vec2.Distance(u.Position, bot.Door.Center) < 3f)) bot.Door = null;
            if (bot.Door != null) { bot.Goal = bot.Door.Center; return; }
            Hunt(bot, call.Spot);
        }

        /// <summary>When enemies are already inside, strikers come from another side than the starter. Null if that way is too long.</summary>
        Place SecondDoor(Unit u, Place lair)
        {
            Place first = null, second = null;
            float shortest = float.MaxValue, next = float.MaxValue;
            foreach (var door in Places.DoorsOf(lair))
            {
                if (!door.IsOpen(Nav.Phase)) continue;
                float walk = door.WalkFrom(u.Position, Nav.Phase) + door.WalkFrom(lair.Center, Nav.Phase);
                if (walk < shortest) { (second, next) = (first, shortest); (first, shortest) = (door, walk); }
                else if (walk < next) (second, next) = (door, walk);
            }
            return next < shortest + 16f ? second : null;
        }

        void Defend(Bot bot, TeamCall call)
        {
            Unit u = bot.Hero, structure = Find(call.Index);
            if (structure == null) { bot.Goal = call.Gather; return; }
            // Going out one by one only feeds the enemy, so wait for company unless the Core itself is falling.
            float ours = StrengthNear(u.Team, u.Position, 13f), theirs = Danger(_minds[u.Team], structure.Position, 0f);
            bool enough = ours > theirs * 0.75f || (structure.Kind == UnitKind.Core && structure.HpFraction < 0.6f);
            if (!enough) { if (Vec2.Distance(u.Position, call.Gather) > 4f) Head(bot, call.Gather + bot.Offset * 0.5f); else Weave(bot, call.Gather, 2.5f); return; }
            Vec2 back = (MapLayout.SpawnPoint(u.Team) - structure.Position).Normalized;
            Vec2 post = structure.Position + back * (u.Ranged ? 4f : 2.5f);
            if (Vec2.Distance(u.Position, post) > 4f) Head(bot, post); else Weave(bot, post, 2.5f);
        }

        float StrengthNear(int team, Vec2 p, float radius)
        {
            float sum = 0f;
            foreach (var hero in Heroes) if (hero.Alive && hero.Team == team && Vec2.Distance(hero.Position, p) < radius) sum += Strength(hero, hero.HpFraction);
            return sum;
        }
    }
}
