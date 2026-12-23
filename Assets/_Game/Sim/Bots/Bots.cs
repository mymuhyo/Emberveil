using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    public enum BotLevel { Easy, Normal, Hard }

    public sealed partial class MatchSim
    {
        /// <summary>One bot's memory. Bots act only through <see cref="HeroInput"/>, exactly like a player.</summary>
        sealed class Bot
        {
            public Unit Hero;
            public BotLevel Level;
            public int Lane;
            public Vec2 Goal;
            public bool Retreating, StandStill;
        }

        /// <summary>What a team is grouping for once the laning phase ends.</summary>
        sealed class TeamPlan { public int PushLane = MapLayout.Middle; public bool TakeBoss; public float NextReview; }

        const float LaningEndsAt = 270f;
        readonly List<Bot> _bots = new List<Bot>();
        readonly TeamPlan[] _plans = { new TeamPlan(), new TeamPlan() };

        void SetUpBots()
        {
            for (int team = 0; team < 2; team++)
            {
                // Two heroes north, one middle, one south and one roaming the forest.
                var open = new List<int> { MapLayout.North, MapLayout.North, MapLayout.Middle, MapLayout.South, -1 };
                var waiting = new List<Unit>();
                foreach (var hero in Heroes)
                {
                    if (hero.Team != team) continue;
                    if (open.Remove(hero.Hero.PreferredLane)) hero.Lane = hero.Hero.PreferredLane; else waiting.Add(hero);
                }
                foreach (var hero in waiting) { hero.Lane = open[0]; open.RemoveAt(0); }
            }
            foreach (var hero in Heroes)
                if (hero.HeroSlot != Config.PlayerSlot || Config.Autopilot)
                    _bots.Add(new Bot { Hero = hero, Level = Config.BotLevels[hero.Team], Lane = hero.Lane, Goal = hero.Position });
        }

        void TickBots()
        {
            for (int team = 0; team < 2; team++) if (Time >= _plans[team].NextReview) ReviewPlan(team);
            foreach (var bot in _bots)
            {
                Unit u = bot.Hero;
                int interval = bot.Level == BotLevel.Easy ? 14 : bot.Level == BotLevel.Normal ? 7 : 4;
                if ((_tick + u.HeroSlot) % interval == 0) Think(bot);
                if (!u.Alive) continue;
                u.Input.Move = bot.StandStill || Vec2.Distance(u.Position, bot.Goal) < 0.7f ? Vec2.Zero : SteerTo(u, bot.Goal);
            }
        }

        void ReviewPlan(int team)
        {
            TeamPlan plan = _plans[team];
            plan.NextReview = Time + 6f;
            int allies = 0, enemies = 0;
            foreach (var hero in Heroes) if (hero.Alive && hero.HpFraction > 0.45f) { if (hero.Team == team) allies++; else enemies++; }

            plan.TakeBoss = Time > 210f && _campRespawnAt[4] == float.MaxValue && allies >= 3 && allies >= enemies;

            // Push where the enemy has the fewest structures left, then where our minions are furthest ahead.
            float best = float.MinValue;
            for (int lane = 0; lane < MapLayout.LaneCount; lane++)
            {
                float score = lane == plan.PushLane ? 0.6f : 0f;
                if (!StructureAlive(1 - team, UnitKind.Tower, lane, 0)) score += 1.5f;
                if (!StructureAlive(1 - team, UnitKind.Tower, lane, 1)) score += 1.5f;
                Unit front = FrontMinion(team, lane);
                if (front != null) score += Progress(front.Position, team) * 2f;
                if (score > best) { best = score; plan.PushLane = lane; }
            }
        }

        /// <summary>How far across the map a point is for a team: 0 at its own edge, 1 at the enemy's.</summary>
        static float Progress(Vec2 p, int team) => 0.5f + (team == 0 ? p.X : -p.X) / (MapLayout.HalfWidth * 2f);

        Unit FrontMinion(int team, int lane)
        {
            Unit best = null;
            float furthest = float.MinValue;
            foreach (var u in Units)
            {
                if (u.Kind != UnitKind.Minion || u.Team != team || u.Lane != lane || !u.Alive) continue;
                float progress = Progress(u.Position, team);
                if (progress > furthest) { furthest = progress; best = u; }
            }
            return best;
        }

        void Think(Bot bot)
        {
            Unit u = bot.Hero;
            HeroInput input = u.Input;
            int wanted = RecommendedItem(u);
            if (wanted >= 0 && CanBuy(u, wanted)) input.BuyItem = wanted;
            if (!u.Alive) { bot.Retreating = false; return; }

            input.Attack = true;
            input.HoldPosition = true;
            input.Focus = AttackFocus.Nearest;
            bot.StandStill = false;

            float ours = 0f, theirs = 0f, nearestEnemy = float.MaxValue;
            Unit prey = null;
            float preyScore = float.MaxValue;
            foreach (var hero in Heroes)
            {
                if (!hero.Alive) continue;
                float distance = Vec2.Distance(hero.Position, u.Position);
                float strength = (hero.Level + 5f) * (0.35f + 0.65f * hero.HpFraction);
                if (hero.Team == u.Team) { if (distance < 12f) ours += strength; continue; }
                if (!hero.VisibleTo[u.Team]) continue;
                if (distance < 14f) theirs += strength;
                nearestEnemy = Math.Min(nearestEnemy, distance);
                float score = distance + hero.HpFraction * 6f;
                if (distance < 12f && score < preyScore) { preyScore = score; prey = hero; }
            }

            if (DecideRetreat(bot, nearestEnemy)) return;

            Unit tower = ThreateningTower(u);
            if (tower != null && !(prey != null && prey.HpFraction < 0.2f && u.HpFraction > 0.6f))
            {
                input.Attack = false;
                bot.Goal = AwayFrom(u, tower.Position, 6f);
                return;
            }

            float courage = bot.Level == BotLevel.Easy ? 1.15f : 0.85f;
            // With the base under attack there is nowhere left to fall back to.
            bool lastStand = prey != null && u.HpFraction > 0.4f && Vec2.Distance(u.Position, MapLayout.SpawnPoint(u.Team)) < 14f;
            if (lastStand) { Fight(bot, prey); return; }
            if (prey != null && ours >= theirs * courage && !IsUnderTower(prey.Position, u.Team)) { Fight(bot, prey); return; }
            if (prey != null && theirs > ours * 1.35f && nearestEnemy < 9f)
            {
                TryCastAt(bot, prey, 0.4f);
                bot.Goal = AwayFrom(u, prey.Position, 7f);
                return;
            }
            FollowOrders(bot);
        }

        bool DecideRetreat(Bot bot, float nearestEnemy)
        {
            Unit u = bot.Hero;
            float threshold = bot.Level == BotLevel.Easy ? 0.16f : bot.Level == BotLevel.Normal ? 0.25f : 0.3f;
            if (u.HpFraction < threshold) bot.Retreating = true;
            if (u.HpFraction > 0.92f && u.Mana > u.Stats.Mana * 0.7f) bot.Retreating = false;
            if (!bot.Retreating) return false;

            Vec2 home = MapLayout.SpawnPoint(u.Team);
            bool safe = nearestEnemy > 15f && Time - u.LastDamagedAt > 2.5f;
            u.Input.Attack = !safe && nearestEnemy > 8f;
            bot.Goal = home;
            if (Vec2.Distance(u.Position, home) < 4f) { bot.StandStill = true; return true; }
            if (u.RecallLeft > 0f && safe) { u.Input.Attack = false; bot.StandStill = true; return true; }
            if (safe && Vec2.Distance(u.Position, home) > 26f)
            {
                u.Input.Attack = false;
                u.Input.Recall = true;
                bot.StandStill = true;
                return true;
            }
            // Escape with a dash if one is ready.
            for (int slot = 0; slot < 3 && nearestEnemy < 7f; slot++)
                if (u.Hero.Abilities[slot].Kind == AbilityKind.Dash && CanCast(u, slot))
                {
                    u.Input.CastSlot = slot;
                    u.Input.Aim = SteerTo(u, home) * u.Hero.Abilities[slot].Range;
                    break;
                }
            return true;
        }

        void Fight(Bot bot, Unit prey)
        {
            Unit u = bot.Hero;
            u.Input.Focus = AttackFocus.Heroes;
            TryCastAt(bot, prey, bot.Level == BotLevel.Easy ? 0.35f : bot.Level == BotLevel.Normal ? 0.75f : 1f);
            float distance = Vec2.Distance(u.Position, prey.Position);
            if (u.Ranged && distance < u.AttackRange * 0.6f) bot.Goal = AwayFrom(u, prey.Position, 3f);
            else if (distance - prey.Radius > u.AttackRange * 0.9f) bot.Goal = prey.Position;
            else bot.StandStill = true;
        }

        void TryCastAt(Bot bot, Unit target, float eagerness)
        {
            Unit u = bot.Hero;
            if (_random.Value() > eagerness) return;
            float distance = Vec2.Distance(u.Position, target.Position);
            for (int slot = 2; slot >= 0; slot--)
            {
                if (!CanCast(u, slot)) continue;
                AbilityDef a = u.Hero.Abilities[slot];
                if (slot == 2 && target.IsHero && target.HpFraction > 0.8f && a.Kind != AbilityKind.Nova && a.Kind != AbilityKind.Area) continue;
                if (slot == 2 && !target.IsHero) continue;

                float reach = a.Kind == AbilityKind.Nova ? a.Radius : a.Kind == AbilityKind.Empower ? u.AttackRange + 2.5f : Math.Min(a.Range, 13f);
                if (distance > reach) continue;
                float travel = a.Kind == AbilityKind.Skillshot ? distance / a.ProjectileSpeed + a.CastTime : a.Kind == AbilityKind.Area ? a.Delay + a.CastTime : 0f;
                float error = bot.Level == BotLevel.Easy ? 2.2f : bot.Level == BotLevel.Normal ? 1f : 0.35f;
                bool walking = target.IsHero && target.Input.Move.SqrLength > 0.01f;
                Vec2 lead = walking ? target.Input.Move * (target.MoveSpeed * travel * 0.8f) : Vec2.Zero;
                u.Input.CastSlot = slot;
                u.Input.Aim = target.Position + lead - u.Position + new Vec2(_random.Range(-error, error), _random.Range(-error, error));
                return;
            }
        }

        void FollowOrders(Bot bot)
        {
            Unit u = bot.Hero;
            TeamPlan plan = _plans[u.Team];
            if (plan.TakeBoss && Vec2.Distance(u.Position, MapLayout.BossPosition) < 60f) { Hunt(bot, MapLayout.BossPosition); return; }

            bool grouped = Time > LaningEndsAt;
            if (bot.Lane < 0 && !grouped && HuntNearestCamp(bot)) return;
            int lane = grouped ? (u.HeroSlot % 5 == 1 && Time < 480f ? MapLayout.South : plan.PushLane) : bot.Lane >= 0 ? bot.Lane : plan.PushLane;
            HoldLane(bot, lane);
        }

        void Hunt(Bot bot, Vec2 place)
        {
            Unit u = bot.Hero;
            u.Input.Focus = AttackFocus.Minions;
            Unit monster = null;
            foreach (var other in Units) if (other.IsMonster && other.Alive && Vec2.Distance(other.Home, place) < 2f) monster = other;
            if (monster == null) { bot.Goal = place; return; }
            float distance = Vec2.Distance(u.Position, monster.Position) - monster.Radius;
            if (distance <= u.AttackRange * 0.9f)
            {
                bot.StandStill = true;
                if (u.Mana > u.Stats.Mana * 0.4f) TryCastAt(bot, monster, 0.5f);
            }
            else bot.Goal = monster.Position;
        }

        bool HuntNearestCamp(Bot bot)
        {
            Unit u = bot.Hero;
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                if (CampRespawnIn(i) > 4f || Progress(MapLayout.Camps[i], u.Team) > 0.5f) continue;
                float distance = Vec2.Distance(u.Position, MapLayout.Camps[i]);
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            if (best < 0) return false;
            Hunt(bot, MapLayout.Camps[best]);
            return true;
        }

        void HoldLane(Bot bot, int lane)
        {
            Unit u = bot.Hero;
            Unit front = FrontMinion(u.Team, lane);
            Unit anchor = FindStructure(u.Team, UnitKind.Tower, lane, 0) ?? FindStructure(u.Team, UnitKind.Tower, lane, 1)
                ?? FindStructure(u.Team, UnitKind.Guardian, -1, 0) ?? FindStructure(u.Team, UnitKind.Core, -1, 0);
            Vec2 back = new Vec2(u.Team == 0 ? -1f : 1f, 0f);

            Unit structure = SiegeTarget(u);
            if (structure != null)
            {
                u.Input.Focus = AttackFocus.Structures;
                if (InAttackRange(u, structure)) bot.StandStill = true; else bot.Goal = structure.Position;
                return;
            }

            bool frontIsUseful = front != null && Progress(front.Position, u.Team) > Progress(anchor.Position, u.Team) - 0.12f;
            if (!frontIsUseful)
            {
                // Wait behind a tower, but in front of the base structures where there is room to stand.
                Vec2 spread = new Vec2(0f, (u.HeroSlot % 5 - 2) * 1.5f);
                bot.Goal = anchor.Kind == UnitKind.Tower ? anchor.Position + back * 2.5f : anchor.Position - back * 4f + spread;
                return;
            }

            u.Input.Focus = AttackFocus.Minions;
            Unit wave = PickTarget(u, u.AttackRange + 3.5f, AttackFocus.Minions);
            if (wave != null && wave.Kind == UnitKind.Minion && Vec2.Distance(front.Position, wave.Position) < 7f)
            {
                if (InAttackRange(u, wave)) bot.StandStill = true; else bot.Goal = wave.Position;
                if (u.Mana > u.Stats.Mana * 0.55f) TryCastAt(bot, wave, 0.12f);
                return;
            }
            bot.Goal = front.Position + back * (u.Ranged ? 3.5f : 1.2f);
        }

        /// <summary>An enemy structure that allied minions are already tanking.</summary>
        Unit SiegeTarget(Unit u)
        {
            foreach (var other in Units)
            {
                if (!other.IsStructure || other.Team == u.Team || !other.Alive || !IsVulnerable(other)) continue;
                if (Vec2.Distance(u.Position, other.Position) > 13f) continue;
                if (other.Kind == UnitKind.Core || AlliesTanking(other, u.Team) >= 2) return other;
            }
            return null;
        }

        int AlliesTanking(Unit tower, int team)
        {
            int count = 0;
            foreach (var other in Units)
                if (other.Kind == UnitKind.Minion && other.Team == team && other.Alive && InAttackRange(tower, other)) count++;
            return count;
        }

        /// <summary>A tower that is shooting this hero, or would be because no minions are in front.</summary>
        Unit ThreateningTower(Unit u)
        {
            foreach (var other in Units)
            {
                if (!other.IsStructure || other.Kind == UnitKind.Core || other.Team == u.Team || !other.Alive) continue;
                if (Vec2.Distance(u.Position, other.Position) > other.AttackRange + 1.2f) continue;
                bool shooting = other.TargetId == u.Id && other.HeatStacks >= 1;
                if (shooting || AlliesTanking(other, u.Team) == 0) return other;
            }
            return null;
        }

        bool IsUnderTower(Vec2 p, int team)
        {
            foreach (var other in Units)
                if (other.IsStructure && other.Kind != UnitKind.Core && other.Team != team && other.Alive && Vec2.Distance(p, other.Position) < other.AttackRange) return true;
            return false;
        }

        /// <summary>A point on the way home that also gains distance from a threat.</summary>
        Vec2 AwayFrom(Unit u, Vec2 threat, float distance)
        {
            Vec2 away = (u.Position - threat).Normalized;
            Vec2 home = (MapLayout.SpawnPoint(u.Team) - u.Position).Normalized;
            Vec2 point = u.Position + (away + home * 0.7f).Normalized * distance;
            return Nav.IsWalkable(point) ? point : MapLayout.SpawnPoint(u.Team);
        }
    }
}
