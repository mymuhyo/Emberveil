using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Which model, size and clips each kind of unit uses.</summary>
    public sealed class UnitLook
    {
        public string Prefab;
        /// <summary>Set for heroes whose body has its own versions of the clips.</summary>
        public string Body;
        public float Scale = 1f, BarHeight = 2.9f, AttackImpact = 0.42f, RunSpeed = 5.2f;
        public string Idle = "Idle_A", Run = "Running_A", Death = "Death_A", Spawn;
        public string[] Attacks, Casts;

        static readonly UnitLook[] HeroLooks =
        {
            new UnitLook { Prefab = "Characters/orrin", Body = "orrin", Scale = 1.14f, BarHeight = 3.6f, Idle = "Idle_A", Run = "Running_A",
                Attacks = new[] { "Melee_1H_Attack_Slice_Diagonal", "Melee_1H_Attack_Chop" }, Casts = new[] { "Melee_Block_Attack", "Melee_Block", "Melee_1H_Attack_Jump_Chop" } },
            new UnitLook { Prefab = "Characters/brakka", Scale = 1.1f, Idle = "Melee_2H_Idle", Run = "Running_B",
                Attacks = new[] { "Melee_2H_Attack_Slice", "Melee_2H_Attack_Chop" }, Casts = new[] { "Jump_Full_Short", "Melee_2H_Attack_Spinning", "Skeletons_Taunt" } },
            new UnitLook { Prefab = "Characters/sable", Scale = 1.0f, Idle = "Melee_Unarmed_Idle", Run = "Running_B",
                Attacks = new[] { "Melee_Dualwield_Attack_Slice", "Melee_Dualwield_Attack_Chop" }, Casts = new[] { "Dodge_Forward", "Throw", "Melee_Dualwield_Attack_Stab" } },
            new UnitLook { Prefab = "Characters/ilyra", Scale = 1.02f, BarHeight = 3.1f, Idle = "Idle_B", Run = "Running_A", AttackImpact = 0.35f,
                Attacks = new[] { "Ranged_Magic_Shoot" }, Casts = new[] { "Ranged_Magic_Shoot", "Ranged_Magic_Raise", "Ranged_Magic_Spellcasting_Long" } },
            new UnitLook { Prefab = "Characters/tamsin", Scale = 1.02f, Idle = "Ranged_Bow_Idle", Run = "Running_HoldingBow", AttackImpact = 0.12f,
                Attacks = new[] { "Ranged_Bow_Release" }, Casts = new[] { "Ranged_Bow_Release", "Dodge_Forward", "Ranged_Bow_Release" } },
        };

        static readonly UnitLook Blade = new UnitLook { Prefab = "Characters/minion_blade", Scale = 0.72f, BarHeight = 2.1f, Idle = "Skeletons_Idle", Run = "Running_A", RunSpeed = 4f, Death = "Skeletons_Death", Attacks = new[] { "Melee_1H_Attack_Chop", "Melee_1H_Attack_Slice_Diagonal" } };
        static readonly UnitLook Archer = new UnitLook { Prefab = "Characters/minion_archer", Scale = 0.72f, BarHeight = 2.2f, Idle = "Skeletons_Idle", Run = "Running_A", RunSpeed = 4f, Death = "Skeletons_Death", AttackImpact = 0.35f, Attacks = new[] { "Ranged_Magic_Shoot" } };
        static readonly UnitLook Brute = new UnitLook { Prefab = "Characters/minion_brute", Scale = 1.05f, BarHeight = 2.9f, Idle = "Skeletons_Idle", Run = "Walking_A", RunSpeed = 3.2f, Death = "Skeletons_Death", Attacks = new[] { "Melee_1H_Attack_Chop" } };
        static readonly UnitLook Camp = new UnitLook { Prefab = "Characters/camp", Scale = 1.2f, BarHeight = 3.2f, Idle = "Skeletons_Idle", Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_1H_Attack_Chop", "Melee_1H_Attack_Slice_Horizontal" } };
        static readonly UnitLook Shrine = new UnitLook { Prefab = "Characters/shrine", Scale = 1.65f, BarHeight = 4.4f, Idle = "Skeletons_Idle", Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_2H_Attack_Slice" } };
        static readonly UnitLook Boss = new UnitLook { Prefab = "Characters/boss", Scale = 2.2f, BarHeight = 5.6f, Idle = "Melee_2H_Idle", Run = "Walking_A", RunSpeed = 6f, Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_2H_Attack_Chop", "Melee_2H_Attack_Slice" } };
        static readonly UnitLook Tower = new UnitLook { Prefab = "World/tower", BarHeight = 6.2f }, Guardian = new UnitLook { Prefab = "World/guardian", BarHeight = 7.4f }, Core = new UnitLook { Prefab = "World/core", BarHeight = 6.6f };

        /// <summary>Swaps a hero's light match body for the full one, for close-ups. Heroes without one stay as they are.</summary>
        public static void ShowFullDetail(GameObject hero, string prefab)
        {
            var full = Resources.Load<Mesh>(prefab + "_full");
            if (full != null) hero.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh = full;
        }

        public static bool IsHero(string prefab) => ForPrefab(prefab) != null;
        public static UnitLook ForPrefab(string prefab) => System.Array.Find(HeroLooks, look => look.Prefab == prefab);

        public static UnitLook Hero(int index) => HeroLooks[index];

        public static UnitLook For(Unit u) => u.Kind switch
        {
            UnitKind.Hero => HeroLooks[Catalog.HeroIndex(u.Hero.Id)],
            UnitKind.Minion => u.Minion == MinionType.Blade ? Blade : u.Minion == MinionType.Archer ? Archer : Brute,
            UnitKind.Camp => Camp,
            UnitKind.Shrine => Shrine,
            UnitKind.Boss => Boss,
            UnitKind.Tower => Tower,
            UnitKind.Guardian => Guardian,
            _ => Core,
        };
    }
}
