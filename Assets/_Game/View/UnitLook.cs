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
        /// <summary>A pose for resting while nothing threatens it, and how high its bar floats then. Such a creature climbs out of the depth when it returns.</summary>
        public string Sleep;
        public float SleepBarHeight;

        static readonly UnitLook[] HeroLooks =
        {
            new UnitLook { Prefab = "Characters/orrin", Body = "orrin", Scale = 1.14f, BarHeight = 3.6f, Idle = "Idle_A", Run = "Running_A",
                Attacks = new[] { "Melee_1H_Attack_Slice_Diagonal", "Melee_1H_Attack_Chop" }, Casts = new[] { "Melee_Block_Attack", "Melee_Block", "Melee_1H_Attack_Jump_Chop" } },
            new UnitLook { Prefab = "Characters/brakka", Body = "brakka", Scale = 1.18f, BarHeight = 3.7f, Idle = "Melee_2H_Idle", Run = "Running_B",
                Attacks = new[] { "Melee_2H_Attack_Slice", "Melee_2H_Attack_Chop" }, Casts = new[] { "Jump_Full_Short", "Melee_2H_Attack_Spinning", "Skeletons_Taunt" } },
            new UnitLook { Prefab = "Characters/sable", Body = "sable", Scale = 1.06f, BarHeight = 3.4f, Idle = "Melee_Unarmed_Idle", Run = "Running_B",
                Attacks = new[] { "Melee_Dualwield_Attack_Slice", "Melee_Dualwield_Attack_Chop" }, Casts = new[] { "Dodge_Forward", "Throw", "Melee_Dualwield_Attack_Stab" } },
            new UnitLook { Prefab = "Characters/ilyra", Body = "ilyra", Scale = 1.08f, BarHeight = 3.5f, Idle = "Idle_B", Run = "Running_A", AttackImpact = 0.35f,
                Attacks = new[] { "Ranged_Magic_Shoot" }, Casts = new[] { "Ranged_Magic_Shoot", "Ranged_Magic_Raise", "Ranged_Magic_Spellcasting_Long" } },
            new UnitLook { Prefab = "Characters/tamsin", Body = "tamsin", Scale = 1.1f, BarHeight = 3.5f, Idle = "Ranged_Bow_Idle", Run = "Running_HoldingBow", AttackImpact = 0.12f,
                Attacks = new[] { "Ranged_Bow_Release" }, Casts = new[] { "Ranged_Bow_Release", "Dodge_Forward", "Ranged_Bow_Release" } },
        };

        static readonly UnitLook Blade = new UnitLook { Prefab = "Characters/minion_blade", Body = "minion_blade", Scale = 0.72f, BarHeight = 2.1f, Idle = "Skeletons_Idle", Run = "Running_A", RunSpeed = 4f, Death = "Skeletons_Death", Attacks = new[] { "Melee_1H_Attack_Chop", "Melee_1H_Attack_Slice_Diagonal" } };
        static readonly UnitLook Archer = new UnitLook { Prefab = "Characters/minion_archer", Body = "minion_archer", Scale = 0.72f, BarHeight = 2.2f, Idle = "Skeletons_Idle", Run = "Running_A", RunSpeed = 4f, Death = "Skeletons_Death", AttackImpact = 0.35f, Attacks = new[] { "Ranged_Magic_Shoot" } };
        static readonly UnitLook Brute = new UnitLook { Prefab = "Characters/minion_brute", Body = "minion_brute", Scale = 1.05f, BarHeight = 2.9f, Idle = "Skeletons_Idle", Run = "Walking_A", RunSpeed = 3.2f, Death = "Skeletons_Death", Attacks = new[] { "Melee_1H_Attack_Chop" } };
        static readonly UnitLook Camp = new UnitLook { Prefab = "Characters/camp", Body = "camp", Scale = 1.2f, BarHeight = 3.2f, Idle = "Skeletons_Idle", Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_1H_Attack_Chop", "Melee_1H_Attack_Slice_Horizontal" } };
        static readonly UnitLook Young = new UnitLook { Prefab = "Characters/camp_young", Body = "camp", Scale = 0.82f, BarHeight = 2.3f, Idle = "Skeletons_Idle", Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_1H_Attack_Slice_Horizontal", "Melee_1H_Attack_Chop" } };
        static readonly UnitLook Elder = new UnitLook { Prefab = "Characters/camp_elder", Body = "camp", Scale = 1.85f, BarHeight = 4.8f, Idle = "Skeletons_Idle", Run = "Walking_A", RunSpeed = 4f, Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_1H_Attack_Chop", "Melee_1H_Attack_Slice_Horizontal" } };
        static readonly UnitLook Shrine = new UnitLook { Prefab = "Characters/shrine", Body = "shrine", Scale = 1.5f, BarHeight = 4.7f, Idle = "Skeletons_Idle", Death = "Skeletons_Death", Spawn = "Skeletons_Awaken_Floor", Attacks = new[] { "Melee_2H_Attack_Slice" } };
        static readonly UnitLook Boss = new UnitLook { Prefab = "Characters/boss", Body = "boss", Scale = 2.75f, BarHeight = 7.8f, Idle = "Melee_2H_Idle", Run = "Walking_A", RunSpeed = 6f, Death = "Skeletons_Death", Sleep = "Sleep", SleepBarHeight = 5.9f, Attacks = new[] { "Melee_2H_Attack_Chop", "Melee_2H_Attack_Slice" } };
        static readonly UnitLook Tower = new UnitLook { Prefab = "World/tower", BarHeight = 6.2f }, Guardian = new UnitLook { Prefab = "World/guardian", BarHeight = 7.4f }, Core = new UnitLook { Prefab = "World/core", BarHeight = 6.6f };

        /// <summary>Swaps a hero's light match body for the full one, for close-ups. Heroes without one stay as they are.</summary>
        public static void ShowFullDetail(GameObject hero, string prefab)
        {
            var full = Resources.Load<Mesh>(prefab + "_full");
            if (full != null) hero.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh = full;
        }

        public static bool IsHero(string prefab) => System.Array.Exists(HeroLooks, look => look.Prefab == prefab);
        public static UnitLook ForPrefab(string prefab) => System.Array.Find(HeroLooks, look => look.Prefab == prefab) ?? System.Array.Find(new[] { Blade, Archer, Brute, Camp, Young, Elder, Shrine, Boss }, look => look.Prefab == prefab);

        public static UnitLook Hero(int index) => HeroLooks[index];

        public static UnitLook For(Unit u) => u.Kind switch
        {
            UnitKind.Hero => HeroLooks[Catalog.HeroIndex(u.Hero.Id)],
            UnitKind.Minion => u.Minion == MinionType.Blade ? Blade : u.Minion == MinionType.Archer ? Archer : Brute,
            UnitKind.Camp => u.Camp == CampKind.Pack ? Young : u.Camp == CampKind.Elder ? Elder : Camp,
            UnitKind.Shrine => Shrine,
            UnitKind.Boss => Boss,
            UnitKind.Tower => Tower,
            UnitKind.Guardian => Guardian,
            _ => Core,
        };
    }
}
