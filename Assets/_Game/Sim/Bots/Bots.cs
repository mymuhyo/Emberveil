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

            /// <summary>What the bot decided to do, and when it thinks about that again.</summary>
            public Choice Choice;
            public float ChosenAt, DecideAt, NextAmbushAt;

            /// <summary>The place a longer walk leads through first.</summary>
            public Place Via;
            public Vec2 ViaSpot, RouteGoal = new Vec2(1000f, 0f);
            public float RouteUntil;
            public int RoutePhase = -1;

            /// <summary>The lair door this bot takes during the call that began at DoorSince.</summary>
            public Place Door;
            public float DoorSince = -1f;

            public Vec2 WeaveSpot, Offset;
            public float WeaveUntil;
        }

        readonly List<Bot> _bots = new List<Bot>();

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
                    _bots.Add(new Bot { Hero = hero, Level = Config.BotLevels[hero.Team], Lane = hero.Lane, Goal = hero.Position,
                        Choice = new Choice { Job = Job.Lane, Index = hero.Lane >= 0 ? hero.Lane : MapLayout.Middle }, Offset = SpawnSpot(0, hero.HeroSlot) - MapLayout.SpawnPoint(0) });
            SetUpMinds();
        }

        void TickBots()
        {
            if (_tick % 3 == 0) UpdateMinds();
            foreach (var mind in _minds) if (Time >= mind.NextReview) ReviewCall(mind);
            foreach (var bot in _bots)
            {
                Unit u = bot.Hero;
                int interval = bot.Level == BotLevel.Easy ? 17 : bot.Level == BotLevel.Normal ? 7 : 4;
                if ((_tick + u.HeroSlot) % interval == 0) { Think(bot); TakeShortcut(bot); }
                if (!u.Alive) continue;
                u.Input.Move = bot.StandStill || Vec2.Distance(u.Position, bot.Goal) < 0.7f ? Vec2.Zero : SteerTo(u, bot.Goal);
            }
        }

        /// <summary>How far across the map a point is for a team: 0 at its own edge, 1 at the enemy's.</summary>
        static float Progress(Vec2 p, int team) => 0.5f + (team == 0 ? p.X : -p.X) / (MapLayout.HalfWidth * 2f);

        void Think(Bot bot)
        {
            Unit u = bot.Hero;
            HeroInput input = u.Input;
            int wanted = RecommendedItem(u);
            if (wanted >= 0 && CanBuy(u, wanted)) input.BuyItem = wanted;
            if (!u.Alive) { bot.Retreating = false; bot.DecideAt = 0f; return; }

            input.Attack = true;
            input.HoldPosition = true;
            input.Focus = AttackFocus.Nearest;
            bot.StandStill = false;

            TeamMind mind = _minds[u.Team];
            float ours = 0f, theirs = 0f, nearestEnemy = float.MaxValue;
            Unit prey = null;
            float preyScore = float.MaxValue;
            foreach (var ally in Heroes) if (ally.Alive && ally.Team == u.Team && Vec2.Distance(ally.Position, u.Position) < 12f) ours += Strength(ally, ally.HpFraction);
            foreach (var s in mind.Enemies)
            {
                Unit hero = s.Hero;
                if (!hero.Alive) continue;
                // Those out of sight still count, as far as the team remembers them.
                if (!hero.VisibleTo[u.Team]) { theirs += Strength(s) * Chance(mind, s, u.Position, 8f, 1f); continue; }
                float distance = Vec2.Distance(hero.Position, u.Position);
                if (distance < 14f) theirs += Strength(hero, hero.HpFraction);
                nearestEnemy = Math.Min(nearestEnemy, distance);
                float score = distance + hero.HpFraction * 6f - Helpers(hero, u) * (bot.Level == BotLevel.Easy ? 0f : bot.Level == BotLevel.Normal ? 1f : 2.5f);
                if (distance < 12f && score < preyScore) { preyScore = score; prey = hero; }
            }

            if (DecideRetreat(bot, nearestEnemy)) return;
            if (StepOutOfFire(bot)) return;

            Unit tower = ThreateningTower(u);
            if (tower != null && !(prey != null && prey.HpFraction < 0.2f && u.HpFraction > 0.6f))
            {
                input.Attack = false;
                bot.Goal = AwayFrom(u, tower.Position, 6f);
                return;
            }

            bool hidden = bot.Choice.Job == Job.Ambush && IsHidden(u);
            // From the grass, let them come close first.
            if (hidden && prey != null && nearestEnemy > Math.Max(u.AttackRange + 1.5f, 6f)) { LieInWait(bot); return; }

            float courage = bot.Level == BotLevel.Easy ? 1.15f : hidden ? 0.75f : 1f;
            // A hurt hero does not start a fight against a healthier one.
            if (prey != null && u.HpFraction < 0.5f && prey.HpFraction > u.HpFraction) courage *= 1.25f;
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
            if (Time >= bot.DecideAt || (bot.Choice.Job == Job.Call) != (mind.Call.Roles[u.HeroSlot] != Role.None)) Decide(bot);
            CarryOut(bot);
        }

        /// <summary>Teammates already attacking the same enemy.</summary>
        int Helpers(Unit enemy, Unit u)
        {
            int count = 0;
            foreach (var ally in Heroes) if (ally != u && ally.Alive && ally.Team == u.Team && ally.TargetId == enemy.Id) count++;
            return count;
        }

        /// <summary>Steps aside from a skill flying this way. Only the best are quick enough.</summary>
        bool Sidestep(Bot bot)
        {
            Unit u = bot.Hero;
            foreach (var shot in Projectiles)
            {
                if (shot.Team == u.Team || shot.Ability == null || shot.TargetId >= 0) continue;
                Vec2 offset = u.Position - shot.Position;
                float ahead = Vec2.Dot(offset, shot.Direction), side = offset.X * -shot.Direction.Y + offset.Y * shot.Direction.X;
                float reach = shot.Radius + u.Radius + 0.3f;
                if (ahead < 0f || ahead > Math.Min(shot.RangeLeft, 14f) || Math.Abs(side) > reach) continue;
                Vec2 step = new Vec2(-shot.Direction.Y, shot.Direction.X) * (side >= 0f ? 1f : -1f);
                Vec2 spot = u.Position + step * 2.5f;
                if (!Nav.IsWalkable(spot)) continue;
                bot.Goal = spot;
                return true;
            }
            return false;
        }

        /// <summary>Leaves a marked circle before it strikes. Beginners do not notice in time.</summary>
        bool StepOutOfFire(Bot bot)
        {
            if (bot.Level == BotLevel.Easy) return false;
            if (bot.Level == BotLevel.Hard && Sidestep(bot)) return true;
            Unit u = bot.Hero;
            foreach (var zone in Zones)
            {
                float reach = zone.Ability.Radius + u.Radius + 0.4f, distance = Vec2.Distance(u.Position, zone.Position);
                if (zone.Team == u.Team || distance >= reach) continue;
                if (bot.Level == BotLevel.Normal && zone.HitsLeft == zone.Ability.Hits && zone.NextHit - Time > zone.Ability.Delay - 0.25f) continue;
                Vec2 outward = distance > 0.1f ? (u.Position - zone.Position) * (1f / distance) : (MapLayout.SpawnPoint(u.Team) - u.Position).Normalized;
                Vec2 spot = zone.Position + outward * (reach + 1f);
                bot.Goal = Nav.IsWalkable(spot) ? spot : AwayFrom(u, zone.Position, reach);
                return true;
            }
            return false;
        }

        bool DecideRetreat(Bot bot, float nearestEnemy)
        {
            Unit u = bot.Hero;
            float threshold = bot.Level == BotLevel.Easy ? 0.16f : bot.Level == BotLevel.Normal ? 0.28f : 0.33f;
            if (u.HpFraction < threshold) bot.Retreating = true;
            if (u.HpFraction > 0.92f && u.Mana > u.Stats.Mana * 0.7f) bot.Retreating = false;
            if (!bot.Retreating) return false;

            // A drink on the way is often quicker than the whole walk home.
            Vec2 home = MapLayout.SpawnPoint(u.Team);
            foreach (var spot in Spots)
            {
                if (spot.Kind != SpotKind.Spring || spot.KnownReadyAt[u.Team] > Time + 1f || Progress(spot.Position, u.Team) > 0.45f) continue;
                float detour = Vec2.Distance(u.Position, spot.Position) + Vec2.Distance(spot.Position, home) - Vec2.Distance(u.Position, home);
                if (detour > 9f || Danger(_minds[u.Team], spot.Position, 2f) > Strength(u, 1f)) continue;
                u.Input.Attack = false;
                bot.Goal = spot.Position;
                return true;
            }
            bool safe = nearestEnemy > 15f && Time - u.LastDamagedAt > 2.5f && Danger(_minds[u.Team], u.Position, 3f) < Strength(u, 1f) * 0.6f;
            u.Input.Attack = !safe && nearestEnemy > 8f;
            bot.Goal = home;
            if (Vec2.Distance(u.Position, home) < 4f) { bot.StandStill = true; return true; }
            if (u.RecallLeft > 0f && safe) { u.Input.Attack = false; bot.StandStill = true; return true; }
            if (safe && Vec2.Distance(u.Position, home) > 26f)
            {
                u.Input.Attack = false;
                // Tall grass close by hides the way home.
                if (bot.Level != BotLevel.Easy && u.Brush < 0 && ClosestGrass(u.Position, 7f, out Vec2 grass)) { bot.Goal = grass; return true; }
                u.Input.Recall = true;
                bot.StandStill = true;
                return true;
            }
            // Escape with a dash if one is ready and no wall cuts it short.
            int dash = nearestEnemy < 7f ? ReadyDash(u) : -1;
            if (dash >= 0)
            {
                Vec2 way = SteerTo(u, home);
                float range = u.Hero.Abilities[dash].Range;
                if (Vec2.Distance(u.Position, Nav.DashEnd(u.Position, way, range)) > range * 0.5f) { u.Input.CastSlot = dash; u.Input.Aim = way * range; }
            }
            return true;
        }

        /// <summary>The slot of a dash that can be used now, or -1.</summary>
        int ReadyDash(Unit u)
        {
            for (int slot = 0; slot < 3; slot++) if (u.Hero.Abilities[slot].Kind == AbilityKind.Dash && CanCast(u, slot)) return slot;
            return -1;
        }

        readonly List<Vec2> _detour = new List<Vec2>();

        float WalkLength(Vec2 from, Vec2 to)
        {
            if (!Nav.FindPath(from, to, _detour)) return float.PositiveInfinity;
            float length = 0f;
            foreach (var p in _detour) { length += Vec2.Distance(from, p); from = p; }
            return length;
        }

        /// <summary>
        /// Goes through a thin wall at a marked spot when that shortens the whole way. The dash itself saves time too, so a little
        /// is enough. Beginners do not know the spots.
        /// </summary>
        void TakeShortcut(Bot bot)
        {
            Unit u = bot.Hero;
            if (!u.Alive || bot.Level == BotLevel.Easy || bot.StandStill || u.Input.CastSlot >= 0) return;
            int slot = ReadyDash(u);
            // Without a hurry, keep enough mana for a fight.
            if (slot < 0 || (!bot.Retreating && u.Mana < u.Stats.Mana * 0.4f)) return;
            // On a long way the next goal is only a place to pass, so look at where it leads.
            Vec2 goal = bot.Via != null && bot.Goal.Equals(bot.ViaSpot) ? bot.RouteGoal : bot.Goal;
            const float reach = 12f, saved = 2f;
            float best = float.MaxValue;
            Vec2 near = Vec2.Zero, through = Vec2.Zero;
            for (int i = 0; i < Places.DashSides.Length; i++)
            {
                Place here = Places.DashSides[i], there = Places.DashSides[i ^ 1];
                float first = here.WalkFrom(u.Position, Nav.Phase);
                if (first > reach) continue;
                float length = first + Vec2.Distance(here.Center, there.Center) + there.WalkFrom(goal, Nav.Phase);
                if (length < best) (best, near, through) = (length, here.Center, there.Center);
            }
            if (best == float.MaxValue || WalkLength(u.Position, goal) - best < saved) return;
            if (Danger(_minds[u.Team], through, 1f) > StrengthNear(u.Team, u.Position, 11f)) return;

            // Go as soon as the dash gets through from here, otherwise walk up to the wall first.
            Vec2 offset = through - u.Position;
            if (offset.Length <= u.Hero.Abilities[slot].Range && Vec2.Distance(Nav.DashEnd(u.Position, offset.Normalized, offset.Length), through) < 0.5f) { u.Input.CastSlot = slot; u.Input.Aim = offset; }
            else bot.Goal = near;
        }

        static bool ClosestGrass(Vec2 p, float reach, out Vec2 grass)
        {
            grass = p;
            foreach (var patch in MapLayout.Brush)
            {
                float distance = Vec2.Distance(p, patch.Center);
                if (distance < reach) { reach = distance; grass = patch.Center; }
            }
            return !grass.Equals(p);
        }

        void Fight(Bot bot, Unit prey)
        {
            Unit u = bot.Hero;
            u.Input.Focus = AttackFocus.Heroes;
            TryCastAt(bot, prey, bot.Level == BotLevel.Easy ? 0.35f : bot.Level == BotLevel.Normal ? 0.75f : 1f);
            float distance = Vec2.Distance(u.Position, prey.Position);
            if (u.Ranged && distance < u.AttackRange * 0.6f) bot.Goal = AwayFrom(u, prey.Position, 3f);
            else if (distance - prey.Radius > u.AttackRange * 0.9f) bot.Goal = prey.Position;
            else if (u.Ranged && u.AttackTimer > 0.15f) Weave(bot, prey.Position + (u.Position - prey.Position).Normalized * (u.AttackRange * 0.8f), 1.6f);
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
                // A leap at someone behind a wall would end in front of it.
                Vec2 gap = target.Position - u.Position;
                if (a.Kind == AbilityKind.Dash && Vec2.Distance(Nav.DashEnd(u.Position, gap.Normalized, distance), target.Position) > 1.5f) continue;
                float travel = a.Kind == AbilityKind.Skillshot ? distance / a.ProjectileSpeed + a.CastTime : a.Kind == AbilityKind.Area ? a.Delay + a.CastTime : 0f;
                float error = bot.Level == BotLevel.Easy ? 2.2f : bot.Level == BotLevel.Normal ? 1f : 0.35f;
                Vec2 lead = target.IsHero ? HeadingOf(u.Team, target) * (target.MoveSpeed * travel * 0.8f) : Vec2.Zero;
                u.Input.CastSlot = slot;
                u.Input.Aim = target.Position + lead - u.Position + new Vec2(_random.Range(-error, error), _random.Range(-error, error));
                return;
            }
        }

        void Hunt(Bot bot, Vec2 place)
        {
            Unit u = bot.Hero;
            u.Input.Focus = AttackFocus.Minions;
            Unit monster = null;
            foreach (var other in Units) if (other.IsMonster && other.Alive && Vec2.Distance(other.Home, place) < 2f) monster = other;
            if (monster == null) { if (Vec2.Distance(u.Position, place) > 5f) Head(bot, place); else Weave(bot, place, 3f); return; }
            float distance = Vec2.Distance(u.Position, monster.Position) - monster.Radius;
            if (distance <= u.AttackRange * 0.9f)
            {
                bot.StandStill = true;
                if (u.Mana > u.Stats.Mana * 0.4f) TryCastAt(bot, monster, 0.5f);
            }
            else Head(bot, monster.Position);
        }

        /// <summary>The foremost structure a team still has to protect in a lane.</summary>
        Unit LaneAnchor(int team, int lane) =>
            FindStructure(team, UnitKind.Tower, lane, 0) ?? FindStructure(team, UnitKind.Tower, lane, 1)
            ?? FindStructure(team, UnitKind.Guardian, -1, 0) ?? FindStructure(team, UnitKind.Core, -1, 0);

        static readonly Vec2[][] LanePaths = { MapLayout.LanePath(0, 0), MapLayout.LanePath(0, 1), MapLayout.LanePath(0, 2) };

        /// <summary>The direction from a lane to the edge of the land, away from the forest. Zero in the middle lane.</summary>
        static Vec2 OuterSide(int lane, Vec2 p)
        {
            if (lane == MapLayout.Middle) return Vec2.Zero;
            Vec2[] path = LanePaths[lane];
            int nearest = 0;
            for (int i = 1; i + 1 < path.Length; i++)
                if (Vec2.DistanceToSegment(p, path[i], path[i + 1]) < Vec2.DistanceToSegment(p, path[nearest], path[nearest + 1])) nearest = i;
            Vec2 along = (path[nearest + 1] - path[nearest]).Normalized;
            return lane == MapLayout.North ? new Vec2(-along.Y, along.X) : new Vec2(along.Y, -along.X);
        }

        void HoldLane(Bot bot, int lane)
        {
            Unit u = bot.Hero;
            LaneView view = _minds[u.Team].Lanes[lane];
            Unit anchor = LaneAnchor(u.Team, lane);
            Vec2 back = new Vec2(u.Team == 0 ? -1f : 1f, 0f);

            Unit structure = SiegeTarget(u);
            if (structure != null)
            {
                u.Input.Focus = AttackFocus.Structures;
                Vec2 stand = structure.Position + (u.Position - structure.Position).Normalized * (structure.Radius + u.AttackRange * 0.75f);
                if (InAttackRange(u, structure)) Weave(bot, stand, u.Ranged ? 2f : 0.8f); else bot.Goal = structure.Position;
                return;
            }

            bool frontIsUseful = view.HasFront && Progress(view.OurFront, u.Team) > Progress(anchor.Position, u.Team) - 0.12f;
            if (!frontIsUseful)
            {
                // Wait behind a tower, but in front of the base structures where there is room to stand.
                Vec2 post = anchor.Kind == UnitKind.Tower ? anchor.Position + back * 4f : anchor.Position - back * 4f + bot.Offset;
                if (Vec2.Distance(u.Position, post) > 5f) Head(bot, post); else Weave(bot, post, 3.5f);
                return;
            }

            u.Input.Focus = AttackFocus.Minions;
            // The far edge of a lane is the hardest to reach from the forest.
            Vec2 side = OuterSide(lane, view.OurFront);
            Unit wave = PickTarget(u, u.AttackRange + 3.5f, AttackFocus.Minions);
            if (wave != null && wave.Kind == UnitKind.Minion && Vec2.Distance(view.OurFront, wave.Position) < 7f)
            {
                Vec2 stand = wave.Position + (u.Position - wave.Position + side * 2f).Normalized * (wave.Radius + u.AttackRange * 0.7f);
                if (InAttackRange(u, wave)) Weave(bot, stand, u.Ranged ? 2.4f : 0.9f); else bot.Goal = wave.Position;
                if (u.Mana > u.Stats.Mana * 0.55f) TryCastAt(bot, wave, 0.12f);
                return;
            }
            Vec2 behind = view.OurFront + back * (u.Ranged ? 4f : 2f) + side * (u.Ranged ? 3.4f : 1.8f);
            if (Vec2.Distance(u.Position, behind) > 6f) Head(bot, behind); else Weave(bot, behind, 3.5f);
        }

        /// <summary>An enemy structure that allied minions are already tanking.</summary>
        Unit SiegeTarget(Unit u)
        {
            foreach (var other in Units)
            {
                if (!other.IsStructure || other.Team == u.Team || !other.Alive || !IsVulnerable(other)) continue;
                if (Vec2.Distance(u.Position, other.Position) > 13f) continue;
                if (other.Kind == UnitKind.Core || AlliesTanking(other, u.Team) >= 2 || CanFinish(u, other)) return other;
            }
            return null;
        }

        /// <summary>True if the heroes at a tower can bring it down in a few seconds with nobody there to stop them.</summary>
        bool CanFinish(Unit u, Unit tower)
        {
            if (u.HpFraction < 0.55f || !IsVulnerable(tower) || IsWarded(tower.Team)) return false;
            float damage = 0f;
            foreach (var hero in Heroes)
            {
                if (!hero.Alive || Vec2.SqrDistance(hero.Position, tower.Position) > 169f) continue;
                if (hero.Team == u.Team) damage += DamageRate(hero) * 0.42f; else if (hero.VisibleTo[u.Team]) return false;
            }
            return tower.Hp < damage * 6f;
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
                if (CanFinish(u, other)) continue;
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
