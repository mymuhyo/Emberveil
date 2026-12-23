namespace Emberveil.Sim
{
    public enum HeroRole { Tank, Fighter, Assassin, Mage, Marksman }
    public enum DamageType { Physical, Magic, Pure }
    public enum AbilityKind { Skillshot, Area, Cone, Nova, Dash, Empower, Pounce }
    public enum PassiveKind { Resonance, Fury, Blindside, Afterburn, SteadyAim }

    public struct Stats
    {
        public float Health, HealthRegen, Mana, ManaRegen, Attack, Power, Armor, Resist;
        public float AttackSpeed, MoveSpeed, Crit, LifeSteal, Haste;

        public static Stats operator +(Stats a, Stats b) => a.Plus(b, 1f);

        public Stats Plus(Stats b, float scale)
        {
            Stats r = this;
            r.Health += b.Health * scale; r.HealthRegen += b.HealthRegen * scale;
            r.Mana += b.Mana * scale; r.ManaRegen += b.ManaRegen * scale;
            r.Attack += b.Attack * scale; r.Power += b.Power * scale;
            r.Armor += b.Armor * scale; r.Resist += b.Resist * scale;
            r.AttackSpeed += b.AttackSpeed * scale; r.MoveSpeed += b.MoveSpeed * scale;
            r.Crit += b.Crit * scale; r.LifeSteal += b.LifeSteal * scale; r.Haste += b.Haste * scale;
            return r;
        }
    }

    public sealed class AbilityDef
    {
        public string Name, Description;
        public AbilityKind Kind;
        public DamageType DamageType = DamageType.Magic;
        public float Cooldown, CooldownPerRank, ManaCost;
        public float Range, Radius, CastTime = 0.15f;
        public float Damage, DamagePerRank, AttackRatio, PowerRatio;

        /// <summary>Extra damage as a share of the target's missing health.</summary>
        public float Execute;
        public float Stun, Root, Slow, SlowTime;
        public float Shield, ShieldPerRank;
        public bool ShieldsAllies;

        /// <summary>Self buffs granted on cast, all lasting <see cref="BuffTime"/>.</summary>
        public float BuffTime, MoveBonus, AttackSpeedBonus, LifeStealBonus, ArmorBonus;

        public float ProjectileSpeed = 24f;
        public bool Pierces;
        /// <summary>Flies over everything except heroes.</summary>
        public bool HeroesOnly;
        public int Count = 1;
        public float SpreadDegrees;

        /// <summary>Area abilities: wait before the first hit, then hits spaced by the interval.</summary>
        public float Delay = 0.4f, Interval = 0.5f;
        public int Hits = 1;

        public bool IsAimed => Kind != AbilityKind.Nova && Kind != AbilityKind.Empower;
        public float CooldownAt(int rank) => Cooldown - CooldownPerRank * (rank - 1);
        public float DamageAt(int rank) => Damage + DamagePerRank * (rank - 1);
        public float ShieldAt(int rank) => Shield + ShieldPerRank * (rank - 1);
    }

    public sealed class HeroDef
    {
        public string Id, Name, Title;
        public HeroRole Role;
        public PassiveKind Passive;
        public string PassiveName, PassiveDescription;
        public Stats Base, PerLevel;
        public float AttackRange;
        public bool Ranged;
        public AbilityDef[] Abilities;
        public string[] Build;
        public int PreferredLane;
    }

    public sealed class ItemDef
    {
        public string Id, Name, Description;
        public int Cost;
        public Stats Stats;
    }
}
