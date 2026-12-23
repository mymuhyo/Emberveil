using System;

namespace Emberveil.Sim
{
    /// <summary>All heroes, items and unit stats. The one place to change balance.</summary>
    public static class Catalog
    {
        public static readonly HeroDef[] Heroes =
        {
            new HeroDef
            {
                Id = "orrin", Name = "Orrin Vale", Title = "The Hollow Bell", Role = HeroRole.Tank, PreferredLane = MapLayout.North,
                Passive = PassiveKind.Resonance, PassiveName = "Resonance",
                PassiveDescription = "Every sixth hit Orrin takes rings his armour, damaging nearby enemies.",
                Base = new Stats { Health = 780, HealthRegen = 4f, Mana = 320, ManaRegen = 3.2f, Attack = 52, Armor = 30, Resist = 24, AttackSpeed = 0.85f, MoveSpeed = 5.3f },
                PerLevel = new Stats { Health = 118, HealthRegen = 0.6f, Mana = 32, ManaRegen = 0.2f, Attack = 5, Armor = 5, Resist = 3.2f, AttackSpeed = 0.015f },
                AttackRange = 1.9f,
                Build = new[] { "drift_boots", "warden_plate", "mistcloak", "heartwood", "ashen_mail", "bulwark_sigil" },
                Abilities = new[]
                {
                    new AbilityDef { Name = "Toll", Description = "Rings out a cone of sound that damages and slows.", Kind = AbilityKind.Cone,
                        Cooldown = 8, CooldownPerRank = 0.7f, ManaCost = 45, Range = 6, Radius = 38, Damage = 85, DamagePerRank = 45, AttackRatio = 0.5f, PowerRatio = 0.5f, Slow = 0.35f, SlowTime = 1.8f },
                    new AbilityDef { Name = "Iron Hymn", Description = "Shields Orrin and nearby allies.", Kind = AbilityKind.Empower,
                        Cooldown = 13, CooldownPerRank = 0.8f, ManaCost = 60, Range = 6, Shield = 130, ShieldPerRank = 65, ShieldsAllies = true, BuffTime = 4, MoveBonus = 0.15f },
                    new AbilityDef { Name = "Last Bell", Description = "Strikes the ground, stunning every enemy around him.", Kind = AbilityKind.Nova,
                        Cooldown = 44, CooldownPerRank = 5, ManaCost = 100, Radius = 5.5f, CastTime = 0.45f, Damage = 200, DamagePerRank = 110, PowerRatio = 0.7f, Stun = 1.4f },
                },
            },
            new HeroDef
            {
                Id = "brakka", Name = "Brakka Thorne", Title = "Cinder of the North", Role = HeroRole.Fighter, PreferredLane = MapLayout.South,
                Passive = PassiveKind.Fury, PassiveName = "Kindled Fury",
                PassiveDescription = "Brakka attacks faster the more health is missing.",
                Base = new Stats { Health = 690, HealthRegen = 4.5f, Mana = 280, ManaRegen = 3f, Attack = 63, Armor = 24, Resist = 20, AttackSpeed = 0.95f, MoveSpeed = 5.5f },
                PerLevel = new Stats { Health = 98, HealthRegen = 0.6f, Mana = 28, ManaRegen = 0.2f, Attack = 8, Armor = 4, Resist = 2.6f, AttackSpeed = 0.02f },
                AttackRange = 2.1f,
                Build = new[] { "drift_boots", "splitting_maul", "bloodvine", "warden_plate", "sunforged_blade", "heartwood" },
                Abilities = new[]
                {
                    new AbilityDef { Name = "Cinder Leap", Description = "Leaps forward, burning enemies where the leap ends.", Kind = AbilityKind.Dash, DamageType = DamageType.Physical,
                        Cooldown = 10, CooldownPerRank = 0.9f, ManaCost = 40, Range = 6.5f, Radius = 2.8f, Damage = 80, DamagePerRank = 40, AttackRatio = 0.7f, Slow = 0.3f, SlowTime = 1.2f },
                    new AbilityDef { Name = "Whirlbrand", Description = "Spins a burning axe through everyone nearby.", Kind = AbilityKind.Nova, DamageType = DamageType.Physical,
                        Cooldown = 7, CooldownPerRank = 0.6f, ManaCost = 40, Radius = 3.6f, Damage = 90, DamagePerRank = 45, AttackRatio = 0.85f },
                    new AbilityDef { Name = "Unbroken", Description = "Gains life steal, armour and speed for a few seconds.", Kind = AbilityKind.Empower,
                        Cooldown = 42, CooldownPerRank = 5, ManaCost = 80, BuffTime = 6, MoveBonus = 0.25f, AttackSpeedBonus = 0.4f, LifeStealBonus = 0.25f, ArmorBonus = 45 },
                },
            },
            new HeroDef
            {
                Id = "sable", Name = "Sable Wren", Title = "The Quiet Feather", Role = HeroRole.Assassin, PreferredLane = -1,
                Passive = PassiveKind.Blindside, PassiveName = "Blindside",
                PassiveDescription = "Attacks from behind deal 35% more damage.",
                Base = new Stats { Health = 590, HealthRegen = 3.4f, Mana = 300, ManaRegen = 3.4f, Attack = 66, Armor = 19, Resist = 17, AttackSpeed = 1.0f, MoveSpeed = 5.75f },
                PerLevel = new Stats { Health = 80, HealthRegen = 0.45f, Mana = 30, ManaRegen = 0.25f, Attack = 9, Armor = 3.1f, Resist = 2f, AttackSpeed = 0.025f },
                AttackRange = 1.8f,
                Build = new[] { "drift_boots", "splitting_maul", "quillknife", "sunforged_blade", "galeband", "bloodvine" },
                Abilities = new[]
                {
                    new AbilityDef { Name = "Slipstep", Description = "Darts through enemies, cutting those at the end.", Kind = AbilityKind.Dash, DamageType = DamageType.Physical,
                        Cooldown = 8, CooldownPerRank = 0.8f, ManaCost = 35, Range = 6, Radius = 2f, CastTime = 0.05f, Damage = 70, DamagePerRank = 38, AttackRatio = 0.75f, BuffTime = 1.5f, MoveBonus = 0.2f },
                    new AbilityDef { Name = "Quillfan", Description = "Throws five quills in a fan.", Kind = AbilityKind.Skillshot, DamageType = DamageType.Physical,
                        Cooldown = 7, CooldownPerRank = 0.6f, ManaCost = 40, Range = 8, Radius = 0.7f, Damage = 60, DamagePerRank = 28, AttackRatio = 0.45f, Count = 5, SpreadDegrees = 44, ProjectileSpeed = 26 },
                    new AbilityDef { Name = "Nightfold", Description = "Appears behind an enemy hero and strikes, hitting harder the more hurt they are.", Kind = AbilityKind.Pounce, DamageType = DamageType.Physical,
                        Cooldown = 38, CooldownPerRank = 5, ManaCost = 80, Range = 9, Damage = 170, DamagePerRank = 90, AttackRatio = 0.9f, Execute = 0.18f },
                },
            },
            new HeroDef
            {
                Id = "ilyra", Name = "Ilyra Fen", Title = "Keeper of Small Suns", Role = HeroRole.Mage, PreferredLane = MapLayout.Middle,
                Passive = PassiveKind.Afterburn, PassiveName = "Afterburn",
                PassiveDescription = "Her abilities leave enemies burning for two seconds.",
                Base = new Stats { Health = 540, HealthRegen = 3f, Mana = 420, ManaRegen = 5.5f, Attack = 48, Armor = 16, Resist = 18, AttackSpeed = 0.8f, MoveSpeed = 5.25f },
                PerLevel = new Stats { Health = 74, HealthRegen = 0.4f, Mana = 46, ManaRegen = 0.4f, Attack = 4, Power = 6, Armor = 2.8f, Resist = 2f, AttackSpeed = 0.012f },
                AttackRange = 6.5f, Ranged = true,
                Build = new[] { "drift_boots", "ember_codex", "tidestone", "starglass_rod", "mistcloak", "veilpiercer" },
                Abilities = new[]
                {
                    new AbilityDef { Name = "Ember Lance", Description = "Fires a lance that bursts on the first enemy.", Kind = AbilityKind.Skillshot,
                        Cooldown = 6, CooldownPerRank = 0.5f, ManaCost = 45, Range = 10, Radius = 0.9f, Damage = 110, DamagePerRank = 50, PowerRatio = 0.75f, ProjectileSpeed = 22 },
                    new AbilityDef { Name = "Frostbloom", Description = "Ice blooms after a moment, rooting enemies caught inside.", Kind = AbilityKind.Area,
                        Cooldown = 11, CooldownPerRank = 0.8f, ManaCost = 60, Range = 8.5f, Radius = 2.7f, Damage = 90, DamagePerRank = 45, PowerRatio = 0.6f, Root = 1.2f, Delay = 0.65f },
                    new AbilityDef { Name = "Starfall Rite", Description = "Calls small suns down on a wide area again and again.", Kind = AbilityKind.Area,
                        Cooldown = 46, CooldownPerRank = 5, ManaCost = 120, Range = 10, Radius = 4.6f, CastTime = 0.35f, Damage = 85, DamagePerRank = 40, PowerRatio = 0.38f, Slow = 0.25f, SlowTime = 0.7f, Delay = 0.6f, Interval = 0.5f, Hits = 6 },
                },
            },
            new HeroDef
            {
                Id = "tamsin", Name = "Tamsin Reed", Title = "Longsight", Role = HeroRole.Marksman, PreferredLane = MapLayout.North,
                Passive = PassiveKind.SteadyAim, PassiveName = "Steady Aim",
                PassiveDescription = "Every fourth attack deals 60% more damage.",
                Base = new Stats { Health = 530, HealthRegen = 3f, Mana = 290, ManaRegen = 3.2f, Attack = 58, Armor = 16, Resist = 16, AttackSpeed = 0.95f, MoveSpeed = 5.3f },
                PerLevel = new Stats { Health = 72, HealthRegen = 0.4f, Mana = 28, ManaRegen = 0.2f, Attack = 8, Armor = 2.7f, Resist = 1.9f, AttackSpeed = 0.03f },
                AttackRange = 7.2f, Ranged = true,
                Build = new[] { "drift_boots", "galeband", "quillknife", "sunforged_blade", "bloodvine", "splitting_maul" },
                Abilities = new[]
                {
                    new AbilityDef { Name = "Threadshot", Description = "An arrow that passes through every enemy in a line.", Kind = AbilityKind.Skillshot, DamageType = DamageType.Physical,
                        Cooldown = 8, CooldownPerRank = 0.7f, ManaCost = 40, Range = 11, Radius = 0.8f, Damage = 75, DamagePerRank = 38, AttackRatio = 0.8f, Pierces = true, ProjectileSpeed = 30 },
                    new AbilityDef { Name = "Galestep", Description = "A short dash that quickens her next shots.", Kind = AbilityKind.Dash,
                        Cooldown = 13, CooldownPerRank = 1, ManaCost = 40, Range = 4.5f, CastTime = 0.02f, BuffTime = 3.5f, AttackSpeedBonus = 0.45f },
                    new AbilityDef { Name = "Horizon Shot", Description = "One enormous arrow that crosses the battlefield and stuns the first hero hit.", Kind = AbilityKind.Skillshot, DamageType = DamageType.Physical,
                        Cooldown = 48, CooldownPerRank = 5, ManaCost = 100, Range = 45, Radius = 1.3f, CastTime = 0.5f, Damage = 230, DamagePerRank = 120, AttackRatio = 1f, Stun = 1.2f, ProjectileSpeed = 32, HeroesOnly = true },
                },
            },
        };

        public static readonly ItemDef[] Items =
        {
            Item("drift_boots", "Drift Boots", 500, new Stats { MoveSpeed = 0.7f, HealthRegen = 1 }),
            Item("whetstone", "Riverstone Edge", 450, new Stats { Attack = 16 }),
            Item("reed_charm", "Reed Charm", 450, new Stats { Power = 24, Mana = 80 }),
            Item("oak_buckler", "Oak Buckler", 450, new Stats { Armor = 18, Health = 90 }),
            Item("moss_shawl", "Moss Shawl", 450, new Stats { Resist = 20, Health = 90 }),
            Item("splitting_maul", "Splitting Maul", 1500, new Stats { Attack = 48, Health = 220 }),
            Item("sunforged_blade", "Sunforged Blade", 2100, new Stats { Attack = 78, Crit = 0.15f }),
            Item("quillknife", "Quillknife", 1650, new Stats { Attack = 32, Crit = 0.25f, MoveSpeed = 0.2f }),
            Item("galeband", "Galeband", 1500, new Stats { AttackSpeed = 0.35f, Attack = 18, Crit = 0.1f }),
            Item("bloodvine", "Bloodvine", 1700, new Stats { Attack = 38, LifeSteal = 0.16f }),
            Item("ember_codex", "Ember Codex", 1500, new Stats { Power = 78, Mana = 200, Haste = 0.08f }),
            Item("starglass_rod", "Starglass Rod", 2200, new Stats { Power = 135 }),
            Item("tidestone", "Tidestone", 1400, new Stats { Power = 52, Mana = 300, ManaRegen = 4, Haste = 0.12f }),
            Item("veilpiercer", "Veilpiercer", 1800, new Stats { Power = 85, MoveSpeed = 0.2f, Haste = 0.1f }),
            Item("warden_plate", "Warden Plate", 1450, new Stats { Armor = 48, Health = 280 }),
            Item("mistcloak", "Mistcloak", 1450, new Stats { Resist = 50, Health = 280 }),
            Item("heartwood", "Heartwood", 1700, new Stats { Health = 750, HealthRegen = 9 }),
            Item("ashen_mail", "Ashen Mail", 1650, new Stats { Armor = 60, Resist = 18, Haste = 0.08f }),
            Item("bulwark_sigil", "Bulwark Sigil", 1750, new Stats { Health = 420, Armor = 26, Resist = 26, Haste = 0.1f }),
        };

        public const int MaxLevel = 12, ItemSlots = 6;

        static readonly int[][] RankLevels = { new[] { 1, 3, 6, 9 }, new[] { 2, 5, 7, 10 }, new[] { 4, 8, 11 } };

        /// <summary>Abilities rank up on their own at fixed levels; 0 means not learned yet.</summary>
        public static int AbilityRank(int level, int slot)
        {
            int rank = 0;
            foreach (int needed in RankLevels[slot]) if (level >= needed) rank++;
            return rank;
        }

        public static float XpToNext(int level) => 90f + 62f * (level - 1);
        public static int HeroIndex(string id) => Array.FindIndex(Heroes, h => h.Id == id);
        public static int ItemIndex(string id) => Array.FindIndex(Items, i => i.Id == id);

        static ItemDef Item(string id, string name, int cost, Stats stats) =>
            new ItemDef { Id = id, Name = name, Cost = cost, Stats = stats };
    }
}
