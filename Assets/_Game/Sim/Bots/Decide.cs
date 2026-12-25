using System;

namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        /// <summary>What one bot is busy with.</summary>
        enum Job { Lane, Camp, Ambush, Watch, Spot, Call }

        struct Choice
        {
            public Job Job;
            /// <summary>The lane, the camp, the patch of grass, the place or the spot, by its number.</summary>
            public int Index;
            public float Score;
        }

        const float LaningEndsAt = 270f;

        /// <summary>
        /// Compares everything a hero could do next as gold a second: what it brings, how sure it is, and how long it takes
        /// with the walk. A part in the team's call comes first, because the call was weighed the same way for the whole team.
        /// </summary>
        void Decide(Bot bot)
        {
            Unit u = bot.Hero;
            TeamMind mind = _minds[u.Team];
            bot.DecideAt = Time + (bot.Level == BotLevel.Easy ? 2.4f : bot.Level == BotLevel.Normal ? 1.1f : 0.7f);
            if (mind.Call.Roles[u.HeroSlot] != Role.None) { bot.Choice = new Choice { Job = Job.Call, Index = (int)mind.Call.Kind }; return; }

            var best = new Choice { Job = Job.Lane, Index = bot.Lane >= 0 ? bot.Lane : MapLayout.Middle, Score = 0f };
            for (int lane = 0; lane < MapLayout.LaneCount; lane++) Weigh(bot, ref best, Job.Lane, lane, LaneScore(bot, mind, lane));
            for (int camp = 0; camp < BossCamp; camp++) Weigh(bot, ref best, Job.Camp, camp, CampScore(bot, mind, camp));
            for (int patch = 0; patch < MapLayout.Brush.Length; patch++) Weigh(bot, ref best, Job.Ambush, patch, AmbushScore(bot, mind, patch));
            for (int place = 0; place < Places.All.Length; place++) Weigh(bot, ref best, Job.Watch, place, WatchScore(bot, mind, place));
            for (int spot = 0; spot < Spots.Length; spot++) Weigh(bot, ref best, Job.Spot, spot, SpotScore(bot, mind, spot));
            if (best.Job != bot.Choice.Job || best.Index != bot.Choice.Index) bot.ChosenAt = Time;
            bot.Choice = best;
        }

        void Weigh(Bot bot, ref Choice best, Job job, int index, float score)
        {
            if (score <= 0f) return;
            // Changing one's mind costs time, so the current job gets a head start.
            if (bot.Choice.Job == job && bot.Choice.Index == index) score *= 1.25f;
            if (bot.Level == BotLevel.Easy) score *= _random.Range(0.6f, 1.4f);
            if (score > best.Score) best = new Choice { Job = job, Index = index, Score = score };
        }

        bool Taken(Bot bot, Job job, int index)
        {
            foreach (var other in _bots)
                if (other != bot && other.Hero.Team == bot.Hero.Team && other.Hero.Alive && other.Choice.Job == job && other.Choice.Index == index) return true;
            return false;
        }

        /// <summary>Teammates already in a lane, a person included.</summary>
        int Company(Bot bot, int lane)
        {
            int count = 0;
            foreach (var other in _bots)
                if (other != bot && other.Hero.Team == bot.Hero.Team && other.Hero.Alive && !other.Retreating && other.Choice.Job == Job.Lane && other.Choice.Index == lane) count++;
            if (Config.PlayerSlot < 0 || Config.Autopilot) return count;
            Unit player = Heroes[Config.PlayerSlot];
            return player.Team == bot.Hero.Team && player.Alive && MapLayout.DistanceToLane(player.Position, lane) < 8f && !MapLayout.InBase(player.Position) ? count + 1 : count;
        }

        /// <summary>How much of a job's worth is left once the enemies likely to be there are counted, from 0 to 1.</summary>
        float Safety(Bot bot, TeamMind mind, Vec2 p, float ahead)
        {
            float theirs = Danger(mind, p, ahead);
            if (theirs <= 0f) return 1f;
            Unit u = bot.Hero;
            float ours = StrengthNear(u.Team, p, 11f);
            if (Vec2.Distance(u.Position, p) >= 11f) ours += Strength(u, u.HpFraction);
            float safety = Math.Min(1f, ours * 1.05f / theirs);
            // On low health the dark is no place to be.
            return u.HpFraction < 0.5f ? safety * safety * safety : safety * safety;
        }

        float LaneScore(Bot bot, TeamMind mind, int lane)
        {
            Unit u = bot.Hero;
            LaneView view = mind.Lanes[lane];
            Unit anchor = LaneAnchor(u.Team, lane);
            Vec2 spot = view.HasFront ? view.OurFront : anchor.Position;
            float walk = Vec2.Distance(u.Position, spot) * 1.2f / u.MoveSpeed;
            int company = Company(bot, lane);
            float income = (view.Enemies > 0 ? 4.5f + 1.35f * Math.Min(7, view.Enemies) : 4f) / (1f + 0.9f * company);
            // Somebody has to stop a wave that has reached a tower, above all one of the inner ones.
            if (view.Enemies > 0 && company == 0 && Vec2.Distance(view.EnemyFront, anchor.Position) < 13f) income += anchor.Kind == UnitKind.Tower && anchor.Tier == 0 ? 5f : 9f;
            if (lane == bot.Lane) income *= Time < LaningEndsAt ? 1.5f : 1.25f;
            else if (Time < LaningEndsAt && company > 0) income *= 0.5f;
            return income * 18f / (18f + walk) * Safety(bot, mind, spot, Math.Min(walk, 5f));
        }

        float CampScore(Bot bot, TeamMind mind, int camp)
        {
            Unit u = bot.Hero;
            Vec2 at = MapLayout.Camps[camp].Center;
            CampKind kind = MapLayout.Camps[camp].Kind;
            float walk = Vec2.Distance(u.Position, at) * 1.25f / u.MoveSpeed;
            float wait = Math.Max(0f, mind.CampBackAt[camp] - Time - walk);
            if (wait > 6f || u.HpFraction < 0.35f || Taken(bot, Job.Camp, camp)) return 0f;
            bool theirs = Progress(at, u.Team) > 0.5f;
            if (theirs && (bot.Level == BotLevel.Easy || Time < 75f)) return 0f;
            // Two small beasts take turns to hit, so a pack costs as much time as one large beast.
            float fight = (kind == CampKind.Elder ? 1550f : 900f) * (1f + 0.08f * Time / 60f) / DamageRate(u);
            float worth = kind == CampKind.Pack ? 144f : kind == CampKind.Lone ? 151f : 188f + (u.Has(BuffKind.Blessing) ? 0f : BlessingWorth);
            if (kind == CampKind.Elder && (u.HpFraction < 0.6f || u.Level < 2)) return 0f;
            float income = (worth + (1f - u.HpFraction) * 40f) / (walk + wait + fight + 1f);
            if (bot.Lane < 0) income *= 1.35f;
            return income * Safety(bot, mind, at, walk) * (theirs ? 0.95f : 1f);
        }

        /// <summary>Waiting in tall grass beside the way of an enemy who was seen a moment ago.</summary>
        float AmbushScore(Bot bot, TeamMind mind, int patch)
        {
            Unit u = bot.Hero;
            if (bot.Level == BotLevel.Easy || Time < bot.NextAmbushAt || u.Level < 3 || u.HpFraction < 0.65f || u.Mana < u.Stats.Mana * 0.35f) return 0f;
            if (bot.Choice.Job == Job.Ambush && bot.Choice.Index == patch && Time - bot.ChosenAt > 16f) { bot.NextAmbushAt = Time + 20f; return 0f; }
            Vec2 grass = MapLayout.Brush[patch].Center;
            float walk = Vec2.Distance(u.Position, grass) * 1.25f / u.MoveSpeed;
            if (walk > 11f || IsUnderTower(grass, u.Team) || Taken(bot, Job.Ambush, patch)) return 0f;

            float best = 0f;
            foreach (var s in mind.Enemies)
            {
                if (!s.Hero.Alive || !Remembers(mind, s)) continue;
                float away = Vec2.Distance(grass, s.Position + s.Heading * 7f);
                if (away > 13f) continue;
                float ours = StrengthNear(u.Team, s.Position, 13f);
                if (Vec2.Distance(u.Position, s.Position) >= 13f) ours += Strength(u, u.HpFraction);
                float chance = 0.6f * Odds(ours * 1.2f, Danger(mind, s.Position, 2f)) * (1.2f - 0.5f * s.Health) * (1f - away / 26f);
                best = Math.Max(best, KillWorth * chance / (walk + 5f));
            }
            return u.Hero.Role == HeroRole.Assassin ? best * 1.4f : best;
        }

        /// <summary>
        /// Knowing what goes on somewhere. It is worth little, but more the longer nobody looked, so heroes with nothing
        /// better to do walk the forest and the river instead of standing behind a wave.
        /// </summary>
        float WatchScore(Bot bot, TeamMind mind, int index)
        {
            Unit u = bot.Hero;
            Place place = Places.All[index];
            float dark = Time - mind.SeenAt[index];
            if (dark < 8f || u.HpFraction < 0.5f || place.Kind == PlaceKind.Lane || !place.IsOpen(Nav.Phase) || Taken(bot, Job.Watch, index)) return 0f;
            float walk = WalkTime(u, place);
            if (walk > 14f) return 0f;
            float ahead = Progress(place.Center, u.Team);
            if (ahead > 0.72f || (bot.Level == BotLevel.Easy && ahead > 0.52f)) return 0f;
            float worth = 3f + Math.Min(7f, dark * 0.07f);
            if (place.Kind == PlaceKind.Hill || place.Kind == PlaceKind.River) worth *= 1.2f;
            return worth * 9f / (9f + walk) * Safety(bot, mind, place.Center, walk);
        }

        const float BlessingWorth = 130f, RuneWorth = 210f, StoneWorth = 85f;

        /// <summary>A watch stone to turn, a spring to drink from or a rune to catch.</summary>
        float SpotScore(Bot bot, TeamMind mind, int index)
        {
            Unit u = bot.Hero;
            Spot spot = Spots[index];
            if (Taken(bot, Job.Spot, index)) return 0f;
            float walk = Vec2.Distance(u.Position, spot.Position) * 1.25f / u.MoveSpeed, wait = 0f, worth;
            if (walk > 13f) return 0f;
            float ahead = Progress(spot.Position, u.Team);
            if (spot.Kind == SpotKind.Stone)
            {
                if (spot.Owner == u.Team || u.HpFraction < 0.45f || spot.SealedUntil > Time + walk) return 0f;
                if (bot.Level == BotLevel.Easy && ahead > 0.52f) return 0f;
                // An enemy stone both blinds us and helps them. Before a lair opens, eyes beside it are worth double.
                worth = spot.Owner < 0 ? StoneWorth : StoneWorth * 1.4f;
                float opens = mind.CampBackAt[spot.Position.Y > 0f ? BossCamp : ShrineCamp] - Time;
                if (opens < 25f && opens > -30f) worth *= 1.6f;
                wait = StoneTime;
            }
            else
            {
                wait = Math.Max(0f, spot.KnownReadyAt[u.Team] - Time - walk);
                if (spot.Kind == SpotKind.Spring)
                {
                    float thirst = Math.Min(SpringHealth, 1f - u.HpFraction) * 420f + Math.Min(SpringMana, 1f - u.Mana / u.Stats.Mana) * 110f;
                    if (wait > 3f || thirst < 45f) return 0f;
                    worth = thirst * (1.6f - u.HpFraction);
                }
                else
                {
                    if (wait > Math.Min(8f, mind.Foresight) || u.HpFraction < 0.4f) return 0f;
                    worth = RuneWorth;
                }
            }
            return worth / (walk + wait + 3f) * Safety(bot, mind, spot.Position, walk);
        }

        /// <summary>What a bot is up to in a word, for tests and measurements. Empty for a person.</summary>
        public string IntentOf(Unit hero)
        {
            foreach (var bot in _bots)
                if (bot.Hero == hero) return bot.Retreating ? "Retreat" : bot.Choice.Job == Job.Call ? _minds[hero.Team].Call.Kind.ToString() : bot.Choice.Job.ToString();
            return "";
        }

        // ---- Doing it ----------------------------------------------------------------------

        void CarryOut(Bot bot)
        {
            Unit u = bot.Hero;
            Role role = _minds[u.Team].Call.Roles[u.HeroSlot];
            switch (bot.Choice.Job)
            {
                case Job.Call when role != Role.None: FollowCall(bot, role); return;
                case Job.Camp: Hunt(bot, MapLayout.Camps[bot.Choice.Index].Center); return;
                case Job.Spot: VisitSpot(bot, Spots[bot.Choice.Index]); return;
                case Job.Ambush: LieInWait(bot); return;
                case Job.Watch: Head(bot, Places.All[bot.Choice.Index].Center); return;
                case Job.Lane: HoldLane(bot, bot.Choice.Index); return;
                default: bot.DecideAt = 0f; HoldLane(bot, bot.Lane >= 0 ? bot.Lane : MapLayout.Middle); return;
            }
        }

        void VisitSpot(Bot bot, Spot spot)
        {
            Unit u = bot.Hero;
            bool stone = spot.Kind == SpotKind.Stone;
            if (stone && spot.Owner == u.Team) bot.DecideAt = 0f;
            u.Input.Attack = Vec2.Distance(u.Position, spot.Position) > StoneReach || u.LastDamagedAt > Time - 2f;
            float near = stone ? StoneReach * 0.7f : 0.8f;
            if (Vec2.Distance(u.Position, spot.Position) > near) Head(bot, spot.Position);
            else if (stone) bot.StandStill = true;
            else if (spot.KnownReadyAt[u.Team] > Time) Weave(bot, spot.Position, 1.5f);
            else bot.DecideAt = 0f;
        }

        void LieInWait(Bot bot)
        {
            Unit u = bot.Hero;
            Disc grass = MapLayout.Brush[bot.Choice.Index];
            u.Input.Attack = false;
            if (Vec2.Distance(u.Position, grass.Center) > grass.Radius * 0.6f) Head(bot, grass.Center); else bot.StandStill = true;
        }

        /// <summary>
        /// Walks to a point. A long way is picked among those that are not much longer than the shortest, away from where
        /// enemies may be, and not always the same one. The tide counts as it will be when the hero gets there.
        /// </summary>
        void Head(Bot bot, Vec2 goal)
        {
            Unit u = bot.Hero;
            float distance = Vec2.Distance(u.Position, goal);
            if (distance < 14f) { bot.Via = null; bot.RouteGoal = goal; bot.Goal = goal; return; }
            if (Vec2.SqrDistance(goal, bot.RouteGoal) > 64f || Time > bot.RouteUntil || bot.RoutePhase != Nav.Phase) PickRoute(bot, goal);
            if (bot.Via != null && (Vec2.Distance(u.Position, bot.ViaSpot) < 3f || Vec2.Distance(bot.Via.Center, goal) > distance + 12f)) bot.Via = null;
            bot.Goal = bot.Via != null ? bot.ViaSpot : goal;
        }

        void PickRoute(Bot bot, Vec2 goal)
        {
            Unit u = bot.Hero;
            TeamMind mind = _minds[u.Team];
            (bot.RouteGoal, bot.RoutePhase, bot.RouteUntil, bot.Via) = (goal, Nav.Phase, Time + 14f, null);
            float speed = Math.Max(3f, u.MoveSpeed), shortest = float.PositiveInfinity;
            for (int pass = 0; pass < 2; pass++)
            {
                float best = float.MaxValue;
                foreach (var place in Places.All)
                {
                    float first = place.WalkFrom(u.Position, Nav.Phase);
                    if (first < 5f) continue;
                    int tide = mind.Foresight > 0f ? PhaseIn(first / speed) : Nav.Phase;
                    float length = first + place.WalkFrom(goal, tide);
                    if (pass == 0) { shortest = Math.Min(shortest, length); continue; }
                    if (float.IsInfinity(length) || length > shortest * 1.25f + 4f) continue;
                    float risk = Danger(mind, place.Center, first / speed) / (Strength(u, 1f) + 1f) * (u.HpFraction < 0.5f ? 0.8f : 0.3f);
                    float score = length / shortest + risk + _random.Value() * 0.3f;
                    if (score < best) { best = score; bot.Via = place; }
                }
            }
            if (bot.Via == null) return;
            // Doors are narrow, but a lane or a clearing can be crossed anywhere.
            bot.ViaSpot = bot.Via.Center + new Vec2(_random.Range(-3.5f, 3.5f), _random.Range(-3.5f, 3.5f));
            if (!Nav.IsWalkable(bot.ViaSpot)) bot.ViaSpot = bot.Via.Center;
        }

        /// <summary>Small steps around a point, as a person makes who is waiting or trading hits.</summary>
        void Weave(Bot bot, Vec2 around, float room)
        {
            if (Time >= bot.WeaveUntil || Vec2.Distance(bot.WeaveSpot, around) > room + 0.5f)
            {
                float angle = _random.Range(0f, 6.283f), reach = room * (float)Math.Sqrt(_random.Value());
                bot.WeaveSpot = around + new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle)) * reach;
                if (!Nav.IsWalkable(bot.WeaveSpot)) bot.WeaveSpot = around;
                bot.WeaveUntil = Time + _random.Range(0.7f, 2f);
            }
            bot.Goal = bot.WeaveSpot;
        }
    }
}
