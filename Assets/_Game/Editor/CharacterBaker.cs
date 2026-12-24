using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>
    /// Turns each multi-part source character into a prefab with one skinned mesh and its weapons attached,
    /// so a unit costs one draw call for its body instead of up to ten.
    /// </summary>
    public static class CharacterBaker
    {
        const string Art = "Assets/_Game/Art/", Output = "Assets/_Game/Resources/Characters/";

        sealed class Recipe
        {
            public string Name, Model, Texture, RightHand, LeftHand;
            public Color Tint = Color.white;
            public string[] Skip = new string[0];
            /// <summary>Most triangles the body may have. Zero keeps full detail up close and simplifies with distance.</summary>
            public int Budget;
        }

        static readonly Recipe[] Recipes =
        {
            new Recipe { Name = "brakka", Model = "Barbarian", Texture = "hero_brakka", RightHand = "axe_2handed" },
            new Recipe { Name = "sable", Model = "Rogue_Hooded", Texture = "hero_sable", RightHand = "dagger", LeftHand = "dagger" },
            new Recipe { Name = "ilyra", Model = "Mage", Texture = "hero_ilyra", RightHand = "staff" },
            new Recipe { Name = "tamsin", Model = "Ranger", Texture = "hero_tamsin", LeftHand = "bow_withString" },
            new Recipe { Name = "minion_blade", Model = "Skeleton_Warrior", Texture = "skeleton_texture", RightHand = "Skeleton_Blade", LeftHand = "Skeleton_Shield_Small_A", Budget = 2200 },
            new Recipe { Name = "minion_archer", Model = "Skeleton_Mage", Texture = "skeleton_texture", RightHand = "Skeleton_Staff", Budget = 2200 },
            new Recipe { Name = "minion_brute", Model = "Skeleton_Minion", Texture = "skeleton_texture", RightHand = "Skeleton_Axe", LeftHand = "Skeleton_Shield_Large_A", Budget = 2600 },
            new Recipe { Name = "camp", Model = "Skeleton_Rogue", Texture = "skeleton_texture", RightHand = "Skeleton_Axe", Tint = new Color(0.62f, 0.95f, 0.70f), Budget = 3000 },
            new Recipe { Name = "shrine", Model = "Skeleton_Mage", Texture = "skeleton_texture", RightHand = "Skeleton_Staff", Tint = new Color(0.60f, 0.92f, 1f) },
            new Recipe { Name = "boss", Model = "Skeleton_Warrior", Texture = "skeleton_texture", RightHand = "axe_2handed", Tint = new Color(1f, 0.66f, 0.50f) },
        };

        [MenuItem("Emberveil/Bake Characters")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Art + "Materials/Characters");
            AssetDatabase.Refresh();
            foreach (var recipe in Recipes) Bake(recipe);
            HeroBaker.BakeAll();
            AssetDatabase.SaveAssets();
        }

        static void Bake(Recipe recipe)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Models/Characters/{recipe.Model}.fbx");
            var instance = Object.Instantiate(source);
            instance.name = recipe.Name;
            var parts = instance.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => !recipe.Skip.Any(r.name.EndsWith)).ToList();
            Material material = MaterialFor(recipe);

            // Every part is skinned to the same skeleton, so bones are matched by transform.
            var bones = new List<Transform>();
            var bindPoses = new List<Matrix4x4>();
            var weights = new List<BoneWeight>();
            var combine = new List<CombineInstance>();
            foreach (var part in parts)
            {
                Mesh mesh = part.sharedMesh;
                var map = new int[part.bones.Length];
                for (int i = 0; i < map.Length; i++)
                {
                    // The same bone can carry a different bind pose per part, so both must match to be shared.
                    int index = -1;
                    for (int b = 0; b < bones.Count && index < 0; b++) if (bones[b] == part.bones[i] && Near(bindPoses[b], mesh.bindposes[i])) index = b;
                    if (index < 0) { index = bones.Count; bones.Add(part.bones[i]); bindPoses.Add(mesh.bindposes[i]); }
                    map[i] = index;
                }
                foreach (var w in mesh.boneWeights)
                {
                    var n = w;
                    n.boneIndex0 = map[w.boneIndex0]; n.boneIndex1 = map[w.boneIndex1];
                    n.boneIndex2 = map[w.boneIndex2]; n.boneIndex3 = map[w.boneIndex3];
                    weights.Add(n);
                }
                combine.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
            }

            var combined = new Mesh { name = recipe.Name };
            combined.CombineMeshes(combine.ToArray(), true, false);
            combined.boneWeights = weights.ToArray();
            combined.bindposes = bindPoses.ToArray();
            combined.colors = null;
            combined.uv2 = null;
            combined.tangents = null;
            if (recipe.Budget == 0) SmoothNormals.Store(combined);
            combined.RecalculateBounds();
            if (recipe.Budget > 0) combined = Simplified(combined, recipe.Budget);
            else MeshLodUtility.GenerateMeshLods(combined, 4);
            string meshPath = $"{Output}{recipe.Name}_mesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(combined, meshPath);

            Transform root = parts[0].rootBone;
            foreach (var part in instance.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(part.gameObject);
            var body = new GameObject("Body");
            body.transform.SetParent(instance.transform, false);
            var renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = combined;
            renderer.bones = bones.ToArray();
            renderer.rootBone = root;
            renderer.sharedMaterial = material;
            renderer.localBounds = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(4f, 4f, 4f));
            renderer.updateWhenOffscreen = false;
            renderer.quality = SkinQuality.Bone2;

            Attach(instance, "handslot.r", recipe.RightHand, material);
            Attach(instance, "handslot.l", recipe.LeftHand, material);
            if (instance.GetComponent<Animator>() == null) instance.AddComponent<Animator>();
            instance.GetComponent<Animator>().cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            PrefabUtility.SaveAsPrefabAsset(instance, $"{Output}{recipe.Name}.prefab");
            Object.DestroyImmediate(instance);
        }

        /// <summary>The first simplified level within the budget, as a mesh of its own, so unused vertices are not animated either.</summary>
        public static Mesh Simplified(Mesh mesh, int budget)
        {
            MeshLodUtility.GenerateMeshLods(mesh, -1);
            int level = 0;
            while (level < mesh.lodCount - 1 && mesh.GetLod(0, level).indexCount / 3 > budget) level++;
            MeshLodRange range = mesh.GetLod(0, level);
            int start = (int)mesh.GetIndexStart(0) + (int)range.indexStart;

            Vector3[] points = mesh.vertices, normals = mesh.normals;
            Vector2[] uv = mesh.uv;
            BoneWeight[] weights = mesh.boneWeights;
            Vector4[] tangents = mesh.tangents;
            var packed = new List<Vector3>();
            mesh.GetUVs(1, packed);
            var moved = new Dictionary<int, int>();
            var keep = new List<int>();
            var triangles = new List<int>();
            using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                bool wide = data[0].indexFormat == UnityEngine.Rendering.IndexFormat.UInt32;
                for (int i = 0; i < range.indexCount; i++)
                {
                    int old = wide ? (int)data[0].GetIndexData<uint>()[start + i] : data[0].GetIndexData<ushort>()[start + i];
                    if (!moved.TryGetValue(old, out int index)) { moved[old] = index = keep.Count; keep.Add(old); }
                    triangles.Add(index);
                }
            }
            var small = new Mesh { name = mesh.name };
            small.SetVertices(keep.Select(k => points[k]).ToList());
            small.SetNormals(keep.Select(k => normals[k]).ToList());
            small.SetUVs(0, keep.Select(k => uv[k]).ToList());
            if (tangents.Length > 0) small.SetTangents(keep.Select(k => tangents[k]).ToList());
            if (packed.Count > 0) small.SetUVs(1, keep.Select(k => packed[k]).ToList());
            small.boneWeights = keep.Select(k => weights[k]).ToArray();
            small.bindposes = mesh.bindposes;
            small.SetTriangles(triangles, 0);
            small.RecalculateBounds();
            Debug.Log($"{mesh.name}: {mesh.GetLod(0, 0).indexCount / 3} to {triangles.Count / 3} triangles, {points.Length} to {keep.Count} vertices");
            return small;
        }

        public static void Attach(GameObject character, string slot, string weapon, Material fallback, float size = 1f)
        {
            if (string.IsNullOrEmpty(weapon)) return;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Models/Weapons/{weapon}.fbx");
            Transform hand = character.GetComponentsInChildren<Transform>().First(t => t.name == slot);
            var held = Object.Instantiate(model, hand, false);
            held.name = weapon;
            held.transform.localScale *= size;
            // Heroes' weapons share the body's recoloured texture; the rest keep their pack's colours.
            var material = fallback.name.StartsWith("minion") || fallback.name == "camp" || fallback.name == "shrine" || fallback.name == "boss" ? WeaponMaterial(weapon) : fallback;
            foreach (var r in held.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
        }

        static Material WeaponMaterial(string weapon)
        {
            string texture = weapon.StartsWith("Skeleton") ? "skeleton_texture"
                : weapon.StartsWith("sword") || weapon.StartsWith("shield") ? "knight_texture"
                : weapon.StartsWith("axe") ? "barbarian_texture"
                : weapon.StartsWith("dagger") ? "rogue_texture"
                : weapon.StartsWith("bow") ? "ranger_texture" : "mage_texture";
            return GetMaterial("weapon_" + texture, texture, Color.white);
        }

        static Material MaterialFor(Recipe r) => GetMaterial(r.Name, r.Texture, r.Tint);

        static Material GetMaterial(string name, string texture, Color tint)
        {
            string path = $"{Art}Materials/Characters/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Emberveil/Stylized"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}Textures/{texture}.png"));
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Rim", 0.7f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-4f) return false;
            return true;
        }
    }
}
