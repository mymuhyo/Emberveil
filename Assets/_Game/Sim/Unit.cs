using System.Collections.Generic;

namespace Emberveil.Sim
{
    public enum UnitKind { Hero, Minion, Tower, Guardian, Core, Camp, Shrine, Boss }
    public enum MinionType { Blade, Archer, Brute }
    public enum BuffKind { Stun, Root, Slow, Speed, AttackSpeed, LifeSteal, Armor, Shield, Burn, Might, Blessing }

    public struct Buff
    {
        public BuffKind Kind;
        public float Until, Value, NextTick;
        public int Source;
    }

    /// <summary>What a player or bot wants this tick. Move is held; the rest is consumed once.</summary>
    public sealed class HeroInput
    {
        public Vec2 Move;
        public bool Attack;
        public AttackFocus Focus;
        public int CastSlot = -1;
        public Vec2 Aim;
        public bool Recall;
        public int BuyItem = -1;
        /// <summary>When set, holding attack never walks toward a target.</summary>
        public bool HoldPosition;

        public void ClearOneShots() { CastSlot = -1; Recall = false; BuyItem = -1; }
    }

    public enum AttackFocus { Nearest, Heroes, Minions, Structures }

    public sealed class Unit
    {
        public const int Neutral = 2;

        public int Id, Team;
        public UnitKind Kind;
        public Vec2 Position, Facing;
        public float Radius, AttackRange, Hp, Mana;
        public Stats Stats;
        public bool Ranged, Alive = true;
        public readonly List<Buff> Buffs = new List<Buff>();

        // Attacking
        public int TargetId = -1, AttackTargetId = -1, AttackCount;
        public float AttackTimer, Windup;

        // Visibility, indexed by team. RevealedUntil makes attackers in brush visible for a moment.
        public readonly bool[] VisibleTo = new bool[2];
        public float RevealedUntil;
        public int Brush = -1;

        // Lane, camps and structures
        public int Lane = -1, Tier, Waypoint, CampIndex = -1, HeatStacks;
        public MinionType Minion;
        public CampKind Camp;
        public Vec2 Home;
        public Vec2[] LanePath;
        public float LastDamagedAt = -100f, LastHitHeroAt = -100f;
        public int LastAttackerId = -1;

        // Pathing
        public readonly List<Vec2> Path = new List<Vec2>();
        public int PathIndex, PathPhase = -1;
        public Vec2 PathGoal;
        public float RepathAt;

        // Dash
        public Vec2 DashVelocity, DashEnd;
        public float DashTime;
        public int DashSlot = -1;

        // Heroes only
        public HeroDef Hero;
        public int HeroSlot = -1, Level = 1, Kills, Deaths, Assists, LastHits, Streak, HitsTaken;
        public float Xp, Gold, TotalGold, DamageToHeroes, RespawnAt, RecallLeft;
        public readonly float[] Cooldowns = new float[3];
        public readonly List<int> Items = new List<int>();
        public int CastingSlot = -1;
        public float CastLeft;
        public Vec2 CastAim;
        public int CastTargetId = -1;
        public HeroInput Input;
        public float[] DamagedByHeroAt;

        public bool IsHero => Kind == UnitKind.Hero;
        public bool IsStructure => Kind == UnitKind.Tower || Kind == UnitKind.Guardian || Kind == UnitKind.Core;
        public bool IsMonster => Kind == UnitKind.Camp || Kind == UnitKind.Shrine || Kind == UnitKind.Boss;
        public float HpFraction => Stats.Health > 0f ? Hp / Stats.Health : 0f;

        public bool Has(BuffKind kind)
        {
            for (int i = 0; i < Buffs.Count; i++) if (Buffs[i].Kind == kind) return true;
            return false;
        }

        public float Sum(BuffKind kind)
        {
            float total = 0f;
            for (int i = 0; i < Buffs.Count; i++) if (Buffs[i].Kind == kind) total += Buffs[i].Value;
            return total;
        }

        public float Max(BuffKind kind)
        {
            float best = 0f;
            for (int i = 0; i < Buffs.Count; i++) if (Buffs[i].Kind == kind && Buffs[i].Value > best) best = Buffs[i].Value;
            return best;
        }

        public float MoveSpeed => Stats.MoveSpeed * (1f + Sum(BuffKind.Speed)) * (1f - Max(BuffKind.Slow));
        public float Armor => Stats.Armor + Sum(BuffKind.Armor);
        public float LifeSteal => Stats.LifeSteal + Sum(BuffKind.LifeSteal);

        public float AttackSpeed
        {
            get
            {
                float speed = Stats.AttackSpeed * (1f + Sum(BuffKind.AttackSpeed));
                if (Hero != null && Hero.Passive == PassiveKind.Fury) speed *= 1f + 0.6f * (1f - HpFraction);
                return speed < 0.2f ? 0.2f : speed > 2.6f ? 2.6f : speed;
            }
        }

        public bool Stunned => Has(BuffKind.Stun);
        public bool CanMove => Alive && !Stunned && !Has(BuffKind.Root) && CastingSlot < 0 && DashTime <= 0f;
        public bool CanAct => Alive && !Stunned && CastingSlot < 0 && DashTime <= 0f;
        public int AbilityRank(int slot) => Catalog.AbilityRank(Level, slot);
    }

    public sealed class Projectile
    {
        public int Id, SourceId, Team, TargetId = -1, Slot = -1, Rank;
        public Vec2 Position, Direction;
        public float Speed, RangeLeft, Radius, Damage;
        public bool Crit;
        public AbilityDef Ability;
        public readonly List<int> Hit = new List<int>();
    }

    /// <summary>A ground effect that hits once or several times after a delay.</summary>
    public sealed class Zone
    {
        public int Id, SourceId, Team, Slot, Rank, HitsLeft;
        public Vec2 Position;
        public float NextHit;
        public AbilityDef Ability;
    }

    public enum SimEventType
    {
        Attack, AttackHit, Damage, Heal, Death, HeroKill, Cast, AbilityHit, ZoneCreated, ZoneHit, Resonance, DashEnd,
        LevelUp, Gold, Respawn, RecallStart, RecallCancel, RecallDone, Buy, StructureDown, ObjectiveTaken,
        BridgeWarning, BridgeShift, WaveSpawn, MatchEnd,
        /// <summary>A team agreed on something: Index is the <see cref="CallKind"/>, Flag is true for Dusk, Value is the seconds until it opens.</summary>
        TeamCall,
        /// <summary>Index is the number of the spot. A stone has the new owner in Value, a used rune its <see cref="RuneKind"/>.</summary>
        StoneTurned, SpotUsed, RuneRise,
        /// <summary>A hero gained the elder's blessing for Value seconds.</summary>
        Blessed,
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public int Source, Target, Index;
        public Vec2 Position, Direction;
        public float Value;
        public bool Flag;
    }
}
