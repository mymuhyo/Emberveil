using System;

namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        const float DashSpeed = 20f;

        public bool CanCast(Unit u, int slot) =>
            u.CanAct && u.AbilityRank(slot) > 0 && u.Cooldowns[slot] <= 0f && u.Mana >= u.Hero.Abilities[slot].ManaCost;

        /// <param name="aim">Offset from the hero to the aimed point. Zero lets the ability aim itself.</param>
        bool BeginCast(Unit u, int slot, Vec2 aim)
        {
            if (!CanCast(u, slot)) return false;
            AbilityDef ability = u.Hero.Abilities[slot];
            u.CastTargetId = -1;

            if (ability.Kind == AbilityKind.Pounce)
            {
                Unit victim = PickPounceTarget(u, ability.Range, aim);
                if (victim == null) return false;
                u.CastTargetId = victim.Id;
                aim = victim.Position - u.Position;
            }
            else if (ability.IsAimed)
            {
                if (aim.SqrLength < 0.01f) aim = AutoAim(u, ability);
                if (aim.Length > ability.Range) aim = aim.Normalized * ability.Range;
            }

            int rank = u.AbilityRank(slot);
            u.Mana -= ability.ManaCost;
            u.Cooldowns[slot] = ability.CooldownAt(rank) * (1f - Math.Min(0.4f, u.Stats.Haste));
            u.CastingSlot = slot;
            u.CastLeft = ability.CastTime;
            u.CastAim = aim;
            u.Windup = 0f;
            if (aim.SqrLength > 0.01f) u.Facing = aim.Normalized;
            Reveal(u);
            Emit(SimEventType.Cast, u.Id, u.CastTargetId, u.Position, ability.CastTime, slot, direction: aim);
            return true;
        }

        Vec2 AutoAim(Unit u, AbilityDef ability)
        {
            Unit target = PickTarget(u, ability.Range, AttackFocus.Heroes);
            if (target != null && !target.IsStructure) return target.Position - u.Position;
            return u.Facing * (ability.Kind == AbilityKind.Area ? ability.Range * 0.6f : ability.Range);
        }

        Unit PickPounceTarget(Unit u, float range, Vec2 aim)
        {
            Unit best = null;
            float bestScore = float.MaxValue;
            Vec2 direction = aim.Normalized;
            foreach (var other in Heroes)
            {
                if (!IsValidTarget(u, other)) continue;
                Vec2 offset = other.Position - u.Position;
                if (offset.Length > range) continue;
                float score = other.HpFraction * 5f + offset.Length * 0.2f;
                if (direction.SqrLength > 0.5f) score -= 20f * Vec2.Dot(direction, offset.Normalized);
                if (score < bestScore) { bestScore = score; best = other; }
            }
            return best;
        }

        void ReleaseCast(Unit u)
        {
            int slot = u.CastingSlot, rank = u.AbilityRank(slot);
            AbilityDef ability = u.Hero.Abilities[slot];
            u.CastingSlot = -1;
            ApplySelfBuffs(u, ability);

            switch (ability.Kind)
            {
                case AbilityKind.Skillshot: FireProjectiles(u, ability, slot, rank); break;
                case AbilityKind.Area:
                    var zone = new Zone { Id = _nextId++, SourceId = u.Id, Team = u.Team, Slot = slot, Rank = rank, Ability = ability,
                        Position = u.Position + u.CastAim, NextHit = Time + ability.Delay, HitsLeft = ability.Hits };
                    Zones.Add(zone);
                    Emit(SimEventType.ZoneCreated, u.Id, zone.Id, zone.Position, ability.Radius, slot);
                    break;
                case AbilityKind.Cone: HitCone(u, ability, rank); break;
                case AbilityKind.Nova: HitCircle(u, ability, rank, u.Position, ability.Radius); break;
                case AbilityKind.Dash: BeginDash(u, ability, slot); break;
                case AbilityKind.Empower: GrantShields(u, ability, rank); break;
                case AbilityKind.Pounce: Pounce(u, ability, rank); break;
            }
        }

        void ApplySelfBuffs(Unit u, AbilityDef a)
        {
            if (a.BuffTime <= 0f) return;
            if (a.MoveBonus > 0f) AddBuff(u, BuffKind.Speed, a.BuffTime, a.MoveBonus, u.Id);
            if (a.AttackSpeedBonus > 0f) AddBuff(u, BuffKind.AttackSpeed, a.BuffTime, a.AttackSpeedBonus, u.Id);
            if (a.LifeStealBonus > 0f) AddBuff(u, BuffKind.LifeSteal, a.BuffTime, a.LifeStealBonus, u.Id);
            if (a.ArmorBonus > 0f) AddBuff(u, BuffKind.Armor, a.BuffTime, a.ArmorBonus, u.Id);
        }

        void GrantShields(Unit u, AbilityDef a, int rank)
        {
            float shield = a.ShieldAt(rank) + (a.Shield > 0f ? u.Stats.Health * 0.05f : 0f);
            if (shield <= 0f) return;
            foreach (var ally in Heroes)
                if (ally.Alive && ally.Team == u.Team && (ally == u || (a.ShieldsAllies && Vec2.Distance(ally.Position, u.Position) <= a.Range)))
                    AddBuff(ally, BuffKind.Shield, a.BuffTime, shield, u.Id);
        }

        void FireProjectiles(Unit u, AbilityDef a, int slot, int rank)
        {
            float facing = (float)Math.Atan2(u.CastAim.Y, u.CastAim.X);
            for (int i = 0; i < a.Count; i++)
            {
                float offset = a.Count == 1 ? 0f : (i / (float)(a.Count - 1) - 0.5f) * a.SpreadDegrees * (float)Math.PI / 180f;
                var direction = new Vec2((float)Math.Cos(facing + offset), (float)Math.Sin(facing + offset));
                Projectiles.Add(new Projectile
                {
                    Id = _nextId++, SourceId = u.Id, Team = u.Team, Slot = slot, Rank = rank, Ability = a, Position = u.Position,
                    Direction = direction, Speed = a.ProjectileSpeed, RangeLeft = a.Range, Radius = a.Radius,
                });
            }
        }

        void HitCone(Unit u, AbilityDef a, int rank)
        {
            Vec2 forward = u.CastAim.Normalized;
            float minimum = (float)Math.Cos(a.Radius * Math.PI / 180.0);
            for (int i = 0; i < Units.Count; i++)
            {
                Unit other = Units[i];
                if (!CanHit(u.Team, other)) continue;
                Vec2 offset = other.Position - u.Position;
                float distance = offset.Length;
                if (distance - other.Radius <= a.Range && (distance < 1f || Vec2.Dot(forward, offset) / distance >= minimum)) HitWithAbility(u, other, a, rank);
            }
        }

        void HitCircle(Unit u, AbilityDef a, int rank, Vec2 center, float radius)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                Unit other = Units[i];
                if (CanHit(u.Team, other) && Vec2.Distance(center, other.Position) - other.Radius <= radius) HitWithAbility(u, other, a, rank);
            }
        }

        bool CanHit(int team, Unit other) => other.Alive && other.Team != team && IsVulnerable(other);

        void BeginDash(Unit u, AbilityDef a, int slot)
        {
            Vec2 direction = u.CastAim.Normalized;
            float distance = Math.Max(1.5f, u.CastAim.Length);
            // A dash may cross a gap, but it must land on ground.
            while (distance > 0.3f && !Nav.IsWalkable(u.Position + direction * distance)) distance -= 0.4f;
            distance = Math.Max(0f, distance);
            u.DashEnd = u.Position + direction * distance;
            if (!Nav.IsWalkable(u.DashEnd)) { u.DashEnd = u.Position; distance = 0f; }
            u.DashTime = Math.Max(Dt, distance / DashSpeed);
            u.DashVelocity = direction * DashSpeed;
            u.DashSlot = slot;
        }

        void TickDash(Unit u)
        {
            u.DashTime -= Dt;
            if (u.DashTime > 0f) { u.Position += u.DashVelocity * Dt; return; }

            u.DashTime = 0f;
            u.Position = Nav.NearestWalkable(u.DashEnd);
            u.PathPhase = -1;
            AbilityDef a = u.Hero.Abilities[u.DashSlot];
            Emit(SimEventType.DashEnd, u.Id, position: u.Position, value: a.Radius, index: u.DashSlot);
            if (a.Damage > 0f) HitCircle(u, a, u.AbilityRank(u.DashSlot), u.Position, a.Radius);
        }

        void Pounce(Unit u, AbilityDef a, int rank)
        {
            Unit target = Find(u.CastTargetId);
            if (target == null || !target.Alive) return;
            Vec2 behind = target.Position - target.Facing * 1.5f;
            u.Position = Nav.IsWalkable(behind) ? behind : Nav.NearestWalkable(target.Position);
            u.Facing = (target.Position - u.Position).Normalized;
            u.PathPhase = -1;
            u.TargetId = target.Id;
            HitWithAbility(u, target, a, rank);
        }

        void HitWithAbility(Unit u, Unit target, AbilityDef a, int rank)
        {
            float damage = a.DamageAt(rank) + u.Stats.Attack * a.AttackRatio + u.Stats.Power * a.PowerRatio;
            if (a.Execute > 0f) damage += (target.Stats.Health - target.Hp) * a.Execute;
            if (target.IsStructure) damage *= 0.35f;
            else if (target.Kind == UnitKind.Minion) damage *= 0.85f;

            Emit(SimEventType.AbilityHit, u.Id, target.Id, target.Position, damage, Array.IndexOf(u.Hero.Abilities, a));
            AddBuff(target, BuffKind.Stun, a.Stun, 1f, u.Id);
            AddBuff(target, BuffKind.Root, a.Root, 1f, u.Id);
            AddBuff(target, BuffKind.Slow, a.SlowTime, a.Slow, u.Id);
            if (u.Hero.Passive == PassiveKind.Afterburn && !target.IsStructure)
                AddBuff(target, BuffKind.Burn, 2.05f, 7f + 2.5f * u.Level + 0.05f * u.Stats.Power, u.Id);
            DealDamage(u, target, damage, a.DamageType, false, false, false);
        }

        void TickProjectiles()
        {
            for (int i = Projectiles.Count - 1; i >= 0; i--)
                if (!TickProjectile(Projectiles[i])) Projectiles.RemoveAt(i);
        }

        bool TickProjectile(Projectile p)
        {
            Unit source = Find(p.SourceId);
            float step = p.Speed * Dt;
            if (p.TargetId >= 0)
            {
                Unit target = Find(p.TargetId);
                if (source == null || target == null || !target.Alive) return false;
                Vec2 offset = target.Position - p.Position;
                if (offset.Length <= step + target.Radius * 0.5f) { HitWithAttack(source, target, p.Damage, p.Crit); return false; }
                p.Direction = offset.Normalized;
                p.Position += p.Direction * step;
                return true;
            }

            if (source == null) return false;
            Vec2 from = p.Position;
            p.Position += p.Direction * step;
            p.RangeLeft -= step;
            for (int i = 0; i < Units.Count; i++)
            {
                Unit other = Units[i];
                if (!CanHit(p.Team, other) || other.IsStructure || (p.Ability.HeroesOnly && !other.IsHero) || p.Hit.Contains(other.Id)) continue;
                if (Vec2.DistanceToSegment(other.Position, from, p.Position) > p.Radius + other.Radius) continue;
                p.Hit.Add(other.Id);
                HitWithAbility(source, other, p.Ability, p.Rank);
                if (!p.Ability.Pierces) return false;
            }
            return p.RangeLeft > 0f;
        }

        void TickZones()
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                Zone zone = Zones[i];
                if (Time < zone.NextHit) continue;
                zone.NextHit += zone.Ability.Interval;
                zone.HitsLeft--;
                Unit source = Find(zone.SourceId);
                Emit(SimEventType.ZoneHit, zone.SourceId, zone.Id, zone.Position, zone.Ability.Radius, zone.Slot);
                if (source != null) HitCircle(source, zone.Ability, zone.Rank, zone.Position, zone.Ability.Radius);
                if (zone.HitsLeft <= 0) Zones.RemoveAt(i);
            }
        }
    }
}
