using System;

namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        static bool InAttackRange(Unit u, Unit target) =>
            Vec2.Distance(u.Position, target.Position) - target.Radius <= u.AttackRange;

        bool IsValidTarget(Unit u, Unit target) =>
            target != null && target.Alive && target.Team != u.Team && IsVulnerable(target) &&
            (u.Team == Unit.Neutral || target.VisibleTo[u.Team]);

        /// <summary>Structures fall in order: outer tower, inner tower of any lane, guardian, Core.</summary>
        public bool IsVulnerable(Unit target)
        {
            if (!target.IsStructure) return true;
            if (target.Kind == UnitKind.Tower) return target.Tier == 0 || !StructureAlive(target.Team, UnitKind.Tower, target.Lane, 0);
            if (target.Kind == UnitKind.Core) return !StructureAlive(target.Team, UnitKind.Guardian, -1, 0);
            for (int lane = 0; lane < MapLayout.LaneCount; lane++)
                if (!StructureAlive(target.Team, UnitKind.Tower, lane, 1)) return true;
            return false;
        }

        public bool StructureAlive(int team, UnitKind kind, int lane, int tier) => FindStructure(team, kind, lane, tier) != null;

        public Unit FindStructure(int team, UnitKind kind, int lane, int tier)
        {
            foreach (var u in Units)
                if (u.Alive && u.Kind == kind && u.Team == team && u.Lane == lane && u.Tier == tier) return u;
            return null;
        }

        /// <summary>Chooses what a hero attacks: the focused kind first, then heroes slightly before others.</summary>
        public Unit PickTarget(Unit u, float reach, AttackFocus focus)
        {
            Unit best = null;
            float bestScore = float.MaxValue;
            foreach (var other in Units)
            {
                if (!IsValidTarget(u, other)) continue;
                float distance = Vec2.Distance(u.Position, other.Position) - other.Radius;
                if (distance > reach) continue;

                float score = distance;
                if (other.IsHero) score -= 3f;
                else if (other.IsMonster) score += 2f;
                if (other.Id == u.TargetId) score -= 1.5f;
                bool focused = focus == AttackFocus.Heroes ? other.IsHero
                    : focus == AttackFocus.Minions ? other.Kind == UnitKind.Minion || other.IsMonster
                    : focus == AttackFocus.Structures && other.IsStructure;
                if (focused) score -= 100f;
                if (focus == AttackFocus.Minions && focused) score += other.Hp * 0.004f;
                if (score < bestScore) { bestScore = score; best = other; }
            }
            return best;
        }

        void BeginAttack(Unit u, Unit target)
        {
            float speed = u.AttackSpeed;
            u.AttackTimer = 1f / speed;
            u.Windup = 0.28f / speed;
            u.AttackTargetId = target.Id;
            u.Facing = (target.Position - u.Position).Normalized;
            Reveal(u);
            Emit(SimEventType.Attack, u.Id, target.Id, u.Position, u.AttackTimer);
        }

        /// <summary>Returns true while the unit is busy winding up an attack.</summary>
        bool TickWindup(Unit u)
        {
            if (u.Windup <= 0f) return false;
            u.Windup -= Dt;
            if (u.Windup > 0f) return true;
            u.Windup = 0f;

            Unit target = Find(u.AttackTargetId);
            if (target == null || !target.Alive || Vec2.Distance(u.Position, target.Position) - target.Radius > u.AttackRange + 2.5f) return true;
            float damage = AttackDamage(u, target, out bool crit);
            if (u.Ranged)
                Projectiles.Add(new Projectile
                {
                    Id = _nextId++, SourceId = u.Id, Team = u.Team, TargetId = target.Id, Position = u.Position,
                    Direction = u.Facing, Speed = u.IsStructure ? 18f : 20f, RangeLeft = 40f, Damage = damage, Crit = crit,
                });
            else HitWithAttack(u, target, damage, crit);
            return true;
        }

        float AttackDamage(Unit u, Unit target, out bool crit)
        {
            float damage = u.Stats.Attack;
            crit = u.Stats.Crit > 0f && _random.Value() < u.Stats.Crit;
            if (crit) damage *= 1.75f;
            u.AttackCount++;

            if (u.Hero != null)
            {
                if (u.Hero.Passive == PassiveKind.SteadyAim && u.AttackCount % 4 == 0) damage *= 1.6f;
                if (u.Hero.Passive == PassiveKind.Blindside && Vec2.Dot(target.Facing, target.Position - u.Position) > 0f && !target.IsStructure) damage *= 1.35f;
            }
            else if (u.IsStructure)
            {
                damage *= 1f + 0.07f * Time / 60f;
                damage *= target.IsHero ? 1f + 0.3f * u.HeatStacks : 1.4f;
            }
            else if (u.Kind == UnitKind.Minion && target.IsStructure)
            {
                // Late waves break towers faster, so a match always comes to an end.
                damage *= (u.Minion == MinionType.Brute ? 1.8f : 0.8f) * (1f + Math.Max(0f, Time - 540f) / 150f);
            }
            else if (u.Kind == UnitKind.Minion && target.IsHero) damage *= 0.6f;
            return damage;
        }

        void HitWithAttack(Unit u, Unit target, float damage, bool crit)
        {
            Emit(SimEventType.AttackHit, u.Id, target.Id, target.Position, damage, flag: crit);
            float dealt = DealDamage(u, target, damage, DamageType.Physical, true, crit, false);
            Scorch(u, target);
            if (u.LifeSteal > 0f && dealt > 0f && u.Alive) Heal(u, dealt * u.LifeSteal * (target.IsStructure ? 0f : 1f));
        }

        void Heal(Unit u, float amount)
        {
            float healed = Math.Min(amount, u.Stats.Health - u.Hp);
            if (healed <= 0f) return;
            u.Hp += healed;
            if (healed > 5f) Emit(SimEventType.Heal, u.Id, u.Id, u.Position, healed);
        }

        /// <summary>Applies damage after armour and shields. Returns the health actually removed.</summary>
        float DealDamage(Unit source, Unit target, float amount, DamageType type, bool isAttack, bool crit, bool overTime)
        {
            if (!target.Alive || !IsVulnerable(target)) return 0f;
            if (source != null && source.Has(BuffKind.Might)) amount *= 1.2f;
            float defence = type == DamageType.Physical ? target.Armor : type == DamageType.Magic ? target.Stats.Resist : 0f;
            amount *= 100f / (100f + Math.Max(0f, defence));
            if (target.IsStructure)
            {
                if (IsWarded(target.Team)) amount *= 0.25f;
                if (source != null && source.IsHero) amount *= 0.7f;
            }

            for (int i = 0; i < target.Buffs.Count && amount > 0f; i++)
            {
                Buff shield = target.Buffs[i];
                if (shield.Kind != BuffKind.Shield) continue;
                float absorbed = Math.Min(shield.Value, amount);
                shield.Value -= absorbed;
                amount -= absorbed;
                target.Buffs[i] = shield;
            }

            float removed = Math.Min(target.Hp, amount);
            target.Hp -= amount;
            target.LastDamagedAt = Time;
            if (source != null)
            {
                target.LastAttackerId = source.Id;
                if (source.IsHero && target.IsHero)
                {
                    target.DamagedByHeroAt[source.HeroSlot] = Time;
                    source.DamageToHeroes += removed;
                    source.LastHitHeroAt = Time;
                }
            }
            if (target.IsHero && !overTime) CancelRecall(target);
            Emit(SimEventType.Damage, source != null ? source.Id : -1, target.Id, target.Position, amount, (int)type, crit);

            if (target.Hp <= 0f) { Kill(target, source); return removed; }
            if (!overTime && target.Hero != null && target.Hero.Passive == PassiveKind.Resonance && ++target.HitsTaken % 6 == 0) Resonate(target);
            return removed;
        }

        void Resonate(Unit u)
        {
            const float radius = 3.6f;
            Emit(SimEventType.Resonance, u.Id, position: u.Position, value: radius);
            float damage = 30f + 9f * u.Level + 0.02f * u.Stats.Health;
            for (int i = 0; i < Units.Count; i++)
            {
                Unit other = Units[i];
                if (other.Alive && other.Team != u.Team && !other.IsStructure && Vec2.Distance(u.Position, other.Position) < radius + other.Radius)
                    DealDamage(u, other, damage, DamageType.Magic, false, false, false);
            }
        }

        // ---- Buffs -------------------------------------------------------------------------

        void AddBuff(Unit target, BuffKind kind, float duration, float value, int source)
        {
            if (duration <= 0f || !target.Alive) return;
            bool control = kind == BuffKind.Stun || kind == BuffKind.Root || kind == BuffKind.Slow;
            if (control && (target.IsStructure || target.Kind == UnitKind.Boss)) return;

            var buff = new Buff { Kind = kind, Until = Time + duration, Value = value, Source = source, NextTick = Time + 0.5f };
            for (int i = 0; i < target.Buffs.Count; i++)
            {
                Buff old = target.Buffs[i];
                if (old.Kind != kind || old.Source != source) continue;
                buff.Until = Math.Max(buff.Until, old.Until);
                buff.Value = Math.Max(buff.Value, old.Value);
                buff.NextTick = old.NextTick;
                target.Buffs[i] = buff;
                return;
            }
            target.Buffs.Add(buff);
        }

        void TickBuffs(Unit u)
        {
            for (int i = u.Buffs.Count - 1; i >= 0; i--)
            {
                Buff buff = u.Buffs[i];
                if (Time >= buff.Until || (buff.Kind == BuffKind.Shield && buff.Value <= 0f)) { u.Buffs.RemoveAt(i); continue; }
                if (buff.Kind != BuffKind.Burn || Time < buff.NextTick) continue;
                buff.NextTick += 0.5f;
                u.Buffs[i] = buff;
                DealDamage(Find(buff.Source), u, buff.Value, DamageType.Magic, false, false, true);
                if (!u.Alive) return;
            }
        }
    }
}
