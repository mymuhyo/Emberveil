using System;

namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        const float RecallTime = 5f;

        void TickHero(Unit u)
        {
            HeroInput input = u.Input;
            if (input.BuyItem >= 0) TryBuy(u, input.BuyItem);
            if (Time > FirstWaveAt) AddGold(u, 3.2f * Dt, false);

            if (!u.Alive)
            {
                if (Time >= u.RespawnAt) Respawn(u);
                input.ClearOneShots();
                return;
            }

            TickBuffs(u);
            if (!u.Alive) { input.ClearOneShots(); return; }
            Regenerate(u);
            if (!u.Alive) { input.ClearOneShots(); return; }
            for (int i = 0; i < 3; i++) u.Cooldowns[i] = Math.Max(0f, u.Cooldowns[i] - Dt);
            u.AttackTimer -= Dt;

            if (u.DashTime > 0f) TickDash(u);
            else if (u.Stunned) { u.Windup = 0f; u.CastingSlot = -1; CancelRecall(u); }
            else if (u.CastingSlot >= 0)
            {
                u.CastLeft -= Dt;
                if (u.CastLeft <= 0f) ReleaseCast(u);
            }
            else ControlHero(u, input);
            input.ClearOneShots();
        }

        void ControlHero(Unit u, HeroInput input)
        {
            bool moving = input.Move.SqrLength > 0.01f;
            if (u.RecallLeft > 0f)
            {
                if (moving || input.Attack || input.CastSlot >= 0) CancelRecall(u);
                else
                {
                    u.RecallLeft -= Dt;
                    if (u.RecallLeft <= 0f)
                    {
                        u.RecallLeft = 0f;
                        u.Position = SpawnSpot(u.Team, u.HeroSlot);
                        u.PathPhase = -1;
                        Emit(SimEventType.RecallDone, u.Id, position: u.Position);
                    }
                    return;
                }
            }
            else if (input.Recall && !moving)
            {
                u.RecallLeft = RecallTime;
                Emit(SimEventType.RecallStart, u.Id, position: u.Position, value: RecallTime);
                return;
            }

            if (input.CastSlot >= 0 && BeginCast(u, input.CastSlot, input.Aim)) return;
            if (TickWindup(u)) return;

            if (input.Attack)
            {
                Unit target = PickTarget(u, u.AttackRange + (moving || input.HoldPosition ? 0f : 4.5f), input.Focus);
                u.TargetId = target != null ? target.Id : -1;
                if (target != null)
                {
                    if (InAttackRange(u, target))
                    {
                        if (u.AttackTimer <= 0f) { BeginAttack(u, target); return; }
                        if (!moving) { u.Facing = (target.Position - u.Position).Normalized; return; }
                    }
                    else if (!moving) { Walk(u, SteerTo(u, target.Position)); return; }
                }
            }
            if (moving) Walk(u, input.Move.SqrLength > 1f ? input.Move.Normalized : input.Move);
        }

        void Regenerate(Unit u)
        {
            u.Hp = Math.Min(u.Stats.Health, u.Hp + u.Stats.HealthRegen * Dt);
            u.Mana = Math.Min(u.Stats.Mana, u.Mana + u.Stats.ManaRegen * Dt);
            if (Vec2.Distance(u.Position, MapLayout.SpawnPoint(u.Team)) < FountainRadius)
            {
                u.Hp = Math.Min(u.Stats.Health, u.Hp + u.Stats.Health * 0.14f * Dt);
                u.Mana = Math.Min(u.Stats.Mana, u.Mana + u.Stats.Mana * 0.14f * Dt);
            }
            else if (Vec2.Distance(u.Position, MapLayout.SpawnPoint(1 - u.Team)) < FountainRadius)
                DealDamage(null, u, u.Stats.Health * 0.35f * Dt, DamageType.Pure, false, false, true);
        }

        void CancelRecall(Unit u)
        {
            if (u.RecallLeft <= 0f) return;
            u.RecallLeft = 0f;
            Emit(SimEventType.RecallCancel, u.Id);
        }

        void Respawn(Unit u)
        {
            u.Alive = true;
            u.Hp = u.Stats.Health;
            u.Mana = u.Stats.Mana;
            u.Position = SpawnSpot(u.Team, u.HeroSlot);
            u.Facing = new Vec2(u.Team == 0 ? 1f : -1f, 0f);
            u.PathPhase = -1;
            u.LastAttackerId = -1;
            Emit(SimEventType.Respawn, u.Id, position: u.Position);
        }

        void TickMinion(Unit u)
        {
            u.AttackTimer -= Dt;
            if (u.Stunned) { u.Windup = 0f; return; }
            if (TickWindup(u)) return;

            Unit target = Find(u.TargetId);
            if (!IsValidTarget(u, target) || Vec2.Distance(u.Position, target.Position) > 8f) target = null;
            if (target == null || (_tick + u.Id) % 15 == 0) target = PickMinionTarget(u, 6.5f);
            u.TargetId = target != null ? target.Id : -1;

            if (target != null)
            {
                if (InAttackRange(u, target)) { if (u.AttackTimer <= 0f) BeginAttack(u, target); }
                else Walk(u, SteerTo(u, target.Position));
                return;
            }
            while (u.Waypoint < u.LanePath.Length - 1 && Vec2.Distance(u.Position, u.LanePath[u.Waypoint]) < 4f) u.Waypoint++;
            Walk(u, SteerTo(u, u.LanePath[u.Waypoint]));
        }

        Unit PickMinionTarget(Unit u, float reach)
        {
            Unit best = null;
            float bestScore = float.MaxValue;
            foreach (var other in Units)
            {
                if (other.IsMonster || !IsValidTarget(u, other)) continue;
                float distance = Vec2.Distance(u.Position, other.Position) - other.Radius;
                if (distance > reach) continue;
                float score = distance + (other.IsHero ? 2.5f : 0f);
                if (score < bestScore) { bestScore = score; best = other; }
            }
            return best;
        }

        void TickStructure(Unit u)
        {
            if (u.Kind == UnitKind.Core) return;
            u.AttackTimer -= Dt;
            if (TickWindup(u) || u.AttackTimer > 0f) return;

            Unit previous = Find(u.TargetId), best = null;
            float bestScore = float.MaxValue;
            foreach (var other in Units)
            {
                if (other.IsStructure || other.IsMonster || !IsValidTarget(u, other) || !InAttackRange(u, other)) continue;
                float score = Vec2.Distance(u.Position, other.Position);
                if (other.IsHero) score += Time - other.LastHitHeroAt < 2f ? -100f : 50f;
                if (other == previous) score -= 20f;
                if (score < bestScore) { bestScore = score; best = other; }
            }
            u.HeatStacks = best != null && best == previous && best.IsHero ? Math.Min(4, u.HeatStacks + 1) : 0;
            u.TargetId = best != null ? best.Id : -1;
            if (best != null) BeginAttack(u, best);
        }

        void TickMonster(Unit u)
        {
            u.AttackTimer -= Dt;
            if (u.Stunned) { u.Windup = 0f; return; }
            if (TickWindup(u)) return;

            // One hit wakes the whole pack.
            if (u.Camp == CampKind.Pack && u.Kind == UnitKind.Camp)
                foreach (var mate in Units)
                    if (mate.CampIndex == u.CampIndex && mate.LastDamagedAt > u.LastDamagedAt + 0.5f) (u.LastDamagedAt, u.LastAttackerId) = (mate.LastDamagedAt, mate.LastAttackerId);
            Unit target = Find(u.LastAttackerId);
            bool angry = Time - u.LastDamagedAt < 4f && target != null && target.Alive && Vec2.Distance(target.Position, u.Home) < 11f;
            if (angry)
            {
                if (InAttackRange(u, target)) { if (u.AttackTimer <= 0f) BeginAttack(u, target); }
                else Walk(u, SteerTo(u, target.Position));
                return;
            }
            if (Vec2.Distance(u.Position, u.Home) > 0.6f) Walk(u, SteerTo(u, u.Home));
            u.Hp = Math.Min(u.Stats.Health, u.Hp + u.Stats.Health * 0.08f * Dt);
        }
    }
}
