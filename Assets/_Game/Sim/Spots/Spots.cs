using System;

namespace Emberveil.Sim
{
    /// <summary>What a tide rune gives to the hero who takes it.</summary>
    public enum RuneKind { Swift, Fury, Ward, Insight }

    /// <summary>A watch stone, a healing spring or the place where a tide rune rises, during one match.</summary>
    public sealed class Spot
    {
        public SpotKind Kind;
        public Vec2 Position;

        // Stones. Everyone can see whose light burns in a stone.
        public int Owner = -1, Claimer = -1;
        /// <summary>How far the claimer has turned the stone, from 0 to 1.</summary>
        public float Claim;
        /// <summary>A stone that was just turned holds its light for a while before it can be turned again.</summary>
        public float SealedUntil;

        // Springs and runes.
        public float ReadyAt;
        public RuneKind Rune;
        /// <summary>When each team believes it is ready again. A team learns that it was used by looking or by using it.</summary>
        public readonly float[] KnownReadyAt = new float[2];
        /// <summary>True once a team has seen which rune it is.</summary>
        public readonly bool[] KnowsRune = new bool[2];
    }

    public sealed partial class MatchSim
    {
        public const float StoneReach = 2.4f, StoneTime = 2f, StoneSight = 12f, StoneSeal = 40f;
        public const float SpringReach = 1.8f, SpringTime = 60f, SpringHealth = 0.25f, SpringMana = 0.3f;
        public const float RuneReach = 1.7f, BlessingTime = 75f;
        /// <summary>How thick a watch stone is, and the wellhead that stands north of each spring.</summary>
        const float StoneSize = 0.85f, WellSize = 0.6f, WellBehind = 1.85f;
        /// <summary>Marks the buffs that come from runes and from the elder instead of from a unit.</summary>
        public const int RuneSource = -2, ElderSource = -1;

        public readonly Spot[] Spots = new Spot[MapLayout.Spots.Length];

        void SetUpSpots()
        {
            for (int i = 0; i < Spots.Length; i++)
            {
                var spot = Spots[i] = new Spot { Kind = MapLayout.Spots[i].Kind, Position = MapLayout.Spots[i].Center };
                if (spot.Kind != SpotKind.Rune) continue;
                spot.ReadyAt = spot.KnownReadyAt[0] = spot.KnownReadyAt[1] = FirstShiftAt;
            }
        }

        /// <summary>Every tide brings two new runes. One that nobody took is washed away.</summary>
        void RaiseRunes()
        {
            for (int i = 0; i < Spots.Length; i++)
            {
                Spot spot = Spots[i];
                if (spot.Kind != SpotKind.Rune) continue;
                spot.Rune = (RuneKind)Math.Min(3, (int)(_random.Value() * 4f));
                spot.ReadyAt = spot.KnownReadyAt[0] = spot.KnownReadyAt[1] = Time;
                spot.KnowsRune[0] = spot.KnowsRune[1] = false;
                Emit(SimEventType.RuneRise, position: spot.Position, index: i);
            }
        }

        void TickSpots()
        {
            foreach (var spot in Spots)
            {
                if (spot.Kind == SpotKind.Stone) StepAround(spot.Position, StoneSize);
                else if (spot.Kind == SpotKind.Spring) StepAround(spot.Position + new Vec2(0f, WellBehind), WellSize);
            }
            if (_tick % 3 != 1) return;
            for (int i = 0; i < Spots.Length; i++)
            {
                Spot spot = Spots[i];
                if (spot.Kind == SpotKind.Stone) { TurnStone(spot, i); continue; }
                Unit taker = Time >= spot.ReadyAt ? ClosestTaker(spot) : null;
                if (taker != null && spot.Kind == SpotKind.Spring) Drink(taker, spot, i);
                else if (taker != null) TakeRune(taker, spot, i);
                for (int team = 0; team < 2; team++)
                {
                    bool unseenRune = spot.Kind == SpotKind.Rune && !spot.KnowsRune[team] && Time >= spot.ReadyAt;
                    if (spot.KnownReadyAt[team] == spot.ReadyAt && !unseenRune) continue;
                    if (!Watches(team, spot.Position)) continue;
                    spot.KnownReadyAt[team] = spot.ReadyAt;
                    spot.KnowsRune[team] = Time >= spot.ReadyAt;
                }
            }
        }

        /// <summary>True if a hero or a watch stone of the team looks at a point right now.</summary>
        public bool Watches(int team, Vec2 p)
        {
            foreach (var hero in Heroes)
            {
                float sight = SightRange(hero);
                if (hero.Alive && hero.Team == team && Vec2.SqrDistance(hero.Position, p) <= sight * sight && MapGrid.HasSight(hero.Position, p, Nav.Phase)) return true;
            }
            foreach (var stone in Spots)
                if (stone.Owner == team && Vec2.SqrDistance(stone.Position, p) <= StoneSight * StoneSight && MapGrid.HasSight(stone.Position, p, Nav.Phase)) return true;
            return false;
        }

        /// <summary>The nearest hero who can use a spring or a rune now. Nobody wastes a spring on full health.</summary>
        Unit ClosestTaker(Spot spot)
        {
            Unit best = null;
            float nearest = spot.Kind == SpotKind.Spring ? SpringReach : RuneReach;
            // Alternate who is asked first, so a tie favours nobody.
            bool reverse = (_tick & 1) == 0;
            for (int i = 0; i < Heroes.Count; i++)
            {
                Unit u = Heroes[reverse ? Heroes.Count - 1 - i : i];
                if (!u.Alive || u.DashTime > 0f || Vec2.Distance(u.Position, spot.Position) >= nearest) continue;
                if (spot.Kind == SpotKind.Spring && u.HpFraction > 0.9f && u.Mana > u.Stats.Mana * 0.6f) continue;
                nearest = Vec2.Distance(u.Position, spot.Position);
                best = u;
            }
            return best;
        }

        void Drink(Unit u, Spot spot, int index)
        {
            Heal(u, u.Stats.Health * SpringHealth);
            u.Mana = Math.Min(u.Stats.Mana, u.Mana + u.Stats.Mana * SpringMana);
            Used(u, spot, index, Time + SpringTime);
        }

        void TakeRune(Unit u, Spot spot, int index)
        {
            switch (spot.Rune)
            {
                case RuneKind.Swift: AddBuff(u, BuffKind.Speed, 20f, 0.3f, RuneSource); break;
                case RuneKind.Fury: AddBuff(u, BuffKind.Might, 25f, 1f, RuneSource); break;
                case RuneKind.Ward: AddBuff(u, BuffKind.Shield, 25f, 100f + u.Stats.Health * 0.2f, RuneSource); break;
                default:
                    u.Mana = u.Stats.Mana;
                    for (int i = 0; i < 3; i++) u.Cooldowns[i] = 0f;
                    break;
            }
            AddGold(u, 50f, true);
            AddXp(u, 50f);
            Used(u, spot, index, NextShiftAt);
        }

        void Used(Unit u, Spot spot, int index, float readyAt)
        {
            spot.ReadyAt = spot.KnownReadyAt[u.Team] = readyAt;
            Emit(SimEventType.SpotUsed, u.Id, position: spot.Position, index: index, value: (float)spot.Rune);
        }

        /// <summary>A stone turns while only one side stands at it, and slips back when nobody does.</summary>
        void TurnStone(Spot stone, int index)
        {
            int dawn = 0, dusk = 0;
            foreach (var u in Heroes)
                if (u.Alive && Vec2.SqrDistance(u.Position, stone.Position) <= StoneReach * StoneReach) { if (u.Team == 0) dawn++; else dusk++; }
            if (dawn > 0 && dusk > 0) return;
            int team = dawn > 0 ? 0 : dusk > 0 ? 1 : -1;
            const float step = Dt * 3f / StoneTime;
            if (team < 0 || team == stone.Owner || Time < stone.SealedUntil) { stone.Claim = Math.Max(0f, stone.Claim - step); return; }
            if (stone.Claimer != team) { stone.Claimer = team; stone.Claim = 0f; }
            stone.Claim += step;
            if (stone.Claim < 1f) return;
            (stone.Owner, stone.Claim, stone.SealedUntil) = (team, 0f, Time + StoneSeal);
            foreach (var u in Heroes) if (u.Alive && u.Team == team && Vec2.SqrDistance(u.Position, stone.Position) <= StoneReach * StoneReach) AddGold(u, 30f, true);
            Emit(SimEventType.StoneTurned, position: stone.Position, index: index, value: team);
        }

        /// <summary>Heroes walk around a stone, not through it.</summary>
        void StepAround(Vec2 stone, float size)
        {
            foreach (var u in Heroes)
            {
                float reach = size + u.Radius;
                Vec2 gap = u.Position - stone;
                float sqr = gap.SqrLength;
                if (!u.Alive || u.DashTime > 0f || sqr >= reach * reach) continue;
                float distance = (float)Math.Sqrt(sqr);
                Vec2 normal = distance > 0.01f ? gap * (1f / distance) : new Vec2(0f, 1f), side = new Vec2(-normal.Y, normal.X);
                if (Vec2.Dot(side, u.Facing) < 0f) side = -side;
                u.Position = Nav.Slide(u.Position, u.Position + normal * Math.Min(reach - distance, 6f * Dt) + side * (2f * Dt));
            }
        }

        // ---- The elder's blessing ----------------------------------------------------------

        /// <summary>Weapon hits of a blessed hero set the enemy alight and slow them.</summary>
        void Scorch(Unit source, Unit target)
        {
            if (target.IsStructure || !target.Alive || !source.Has(BuffKind.Blessing)) return;
            AddBuff(target, BuffKind.Burn, 1.55f, 4f + 1.6f * source.Level, source.Id);
            AddBuff(target, BuffKind.Slow, 1f, 0.12f, source.Id);
        }

        /// <summary>Whoever defeats a blessed hero takes the blessing over.</summary>
        void PassBlessing(Unit victim, Unit killer)
        {
            float left = 0f;
            foreach (var buff in victim.Buffs) if (buff.Kind == BuffKind.Blessing) left = buff.Until - Time;
            if (left <= 0f || killer == null || !killer.IsHero || !killer.Alive) return;
            Bless(killer, Math.Max(left, 40f));
        }

        void Bless(Unit hero, float seconds)
        {
            AddBuff(hero, BuffKind.Blessing, seconds, 1f, ElderSource);
            Emit(SimEventType.Blessed, hero.Id, position: hero.Position, value: seconds);
        }
    }
}
