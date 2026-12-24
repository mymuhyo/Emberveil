using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>
    /// Turns a generated hero into a prefab and gives it its own versions of the shared animation clips.
    /// Its joints rest at the same angles as the pack's skeleton would in the hero's standing pose, so a clip's joint angles fit as they are;
    /// only the height of the hips needs working out, which is done by matching how high the lowest point is.
    /// </summary>
    public static class HeroBaker
    {
        const string Output = "Assets/_Game/Resources/Characters/", Rig = "Assets/_Game/Art/Models/Characters/Knight.fbx";
        const float Rate = 30f;
        const int MatchTriangles = 5200;
        static readonly string[] Shared = { "Hit_B", "Ranged_Magic_Spellcasting_Long" };
        /// <summary>Joints whose resting direction differs between the pack's skeleton (arms out) and the hero (arms down), with the joint they point at.
        /// Legs are left out on purpose, so heroes keep the wide stance they were designed with.</summary>
        static readonly (string joint, string next)[] Turned = { ("upperarm", "lowerarm"), ("lowerarm", "wrist"), ("wrist", "hand"), ("hand", null), ("handslot", null) };

        public static string ClipsPath(string hero) => $"{HeroImporter.Source}{hero}_clips.asset";

        [MenuItem("Emberveil/Bake Heroes")]
        public static void BakeAll()
        {
            Bake("orrin", "sword_1handed", "shield_spikes_color");
            AssetDatabase.SaveAssets();
        }

        static void Bake(string hero, string right, string left)
        {
            var body = HeroImporter.Read(hero);
            var material = HeroImporter.Material(hero);
            var old = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Rig));
            var instance = new GameObject(hero);
            var oldJoints = old.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());

            var rig = new GameObject("Rig_Medium").transform;
            rig.SetParent(instance.transform, false);
            var root = new GameObject("root").transform;
            root.SetParent(rig, false);
            var joints = new Dictionary<string, Transform>();
            var places = new Dictionary<string, Vector3>();
            for (int i = 0; i < body.Joints.Length; i++) places[body.Joints[i]] = body.Places[i];
            foreach (string name in body.Joints)
            {
                bool extra = !oldJoints.ContainsKey(name);
                string parent = name.StartsWith("pad") ? "chest" : name.StartsWith("skirt") ? "hips" : oldJoints[name].parent.name;
                var joint = new GameObject(name).transform;
                joint.SetParent(parent == "root" ? root : joints[parent], false);
                joint.SetPositionAndRotation(places[name], extra ? Quaternion.identity : Rest(name, oldJoints, places));
                joints[name] = joint;
            }

            var bones = body.Joints.Select(n => joints[n]).ToArray();
            body.Mesh.bindposes = bones.Select(b => b.worldToLocalMatrix).ToArray();
            // Matches use a light body with only its own points, because every point is moved each frame. Menus show the full one.
            Mesh light = CharacterBaker.Simplified(Object.Instantiate(body.Mesh), MatchTriangles);
            light.name = hero;
            Save(light, $"{Output}{hero}_mesh.asset");
            Save(body.Mesh, $"{Output}{hero}_full.asset");

            var skin = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(instance.transform, false);
            skin.sharedMesh = light;
            skin.bones = bones;
            skin.rootBone = root;
            skin.sharedMaterial = material;
            skin.localBounds = new Bounds(new Vector3(0f, 1.3f, 0f), new Vector3(4.4f, 4.4f, 4.4f));
            skin.updateWhenOffscreen = false;
            skin.quality = SkinQuality.Bone2;

            BakeClips(hero, old, oldJoints, instance, joints, skin);
            CharacterBaker.Attach(instance, "handslot.r", right, HeroImporter.WeaponMaterial("knight_texture"), 1.3f);
            CharacterBaker.Attach(instance, "handslot.l", left, HeroImporter.WeaponMaterial("knight_texture"), 1.15f);
            instance.AddComponent<Animator>().cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            PrefabUtility.SaveAsPrefabAsset(instance, $"{Output}{hero}.prefab");
            Object.DestroyImmediate(instance);
            Object.DestroyImmediate(old);
        }

        static void Save(Mesh mesh, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        static Quaternion Rest(string name, Dictionary<string, Transform> old, Dictionary<string, Vector3> places)
        {
            Quaternion rest = old[name].rotation;
            int dot = name.IndexOf('.');
            if (dot < 0) return rest;
            string kind = name.Substring(0, dot), side = name.Substring(dot);
            // Hands and what they hold turn together with the forearm.
            int at = System.Array.FindIndex(Turned, t => t.joint == kind);
            if (at < 0) return rest;
            if (Turned[at].next == null || kind == "wrist") at = System.Array.FindIndex(Turned, t => t.joint == "lowerarm");
            string from = Turned[at].joint + side, to = Turned[at].next + side;
            return Quaternion.FromToRotation(old[to].position - old[from].position, places[to] - places[from]) * rest;
        }

        static void BakeClips(string hero, GameObject old, Dictionary<string, Transform> oldJoints, GameObject instance, Dictionary<string, Transform> joints, SkinnedMeshRenderer skin)
        {
            var look = UnitLook.ForPrefab(Output.Replace("Assets/_Game/Resources/", "") + hero);
            var names = new HashSet<string>(look.Attacks.Concat(look.Casts).Concat(Shared)) { look.Idle, look.Run, look.Death };
            var sources = AssetKit.AllClips().Where(c => names.Contains(c.name)).ToList();
            foreach (string missing in names.Except(sources.Select(c => c.name))) Debug.LogError($"{hero}: no clip {missing}");

            string path = ClipsPath(hero);
            AssetDatabase.DeleteAsset(path);
            var holder = ScriptableObject.CreateInstance<ClipLibrary>();
            AssetDatabase.CreateAsset(holder, path);
            var oldSkins = old.GetComponentsInChildren<SkinnedMeshRenderer>();
            var rest = joints.ToDictionary(j => j.Key, j => (local: j.Value.localPosition, turn: j.Value.rotation, at: j.Value.position));
            float size = joints["upperleg.l"].position.y / oldJoints["upperleg.l"].position.y;
            Vector3 oldHips = oldJoints["hips"].position;
            var scratch = new Mesh();
            float Lowest(IEnumerable<SkinnedMeshRenderer> skins)
            {
                float low = float.MaxValue;
                foreach (var s in skins) { s.BakeMesh(scratch, true); Matrix4x4 m = s.transform.localToWorldMatrix; foreach (var v in scratch.vertices) low = Mathf.Min(low, m.MultiplyPoint3x4(v).y); }
                return low;
            }
            float oldFloor = Lowest(oldSkins);

            foreach (var source in sources)
            {
                int frames = Mathf.Max(2, Mathf.RoundToInt(source.length * Rate) + 1);
                var turns = joints.Keys.ToDictionary(k => k, k => new AnimationCurve[4].Select(_ => new AnimationCurve()).ToArray());
                var last = new Dictionary<string, Quaternion>();
                var hips = new AnimationCurve[3].Select(_ => new AnimationCurve()).ToArray();
                for (int f = 0; f < frames; f++)
                {
                    float time = Mathf.Min(source.length, f / Rate);
                    source.SampleAnimation(old, time);
                    foreach (var pair in joints) if (oldJoints.TryGetValue(pair.Key, out var from)) pair.Value.rotation = from.rotation;
                    foreach (string side in new[] { ".l", ".r" })
                    {
                        Follow(joints["pad" + side], joints["upperarm" + side], joints["lowerarm" + side], rest["lowerarm" + side].at - rest["upperarm" + side].at, 0.4f, 26f);
                        Follow(joints["skirt" + side], joints["upperleg" + side], joints["lowerleg" + side], rest["lowerleg" + side].at - rest["upperleg" + side].at, 0.8f, 60f);
                    }
                    Vector3 move = oldJoints["hips"].position - oldHips;
                    joints["hips"].position = rest["hips"].at + new Vector3(move.x, 0f, move.z) * size * 0.7f;
                    float lift = Lowest(oldSkins) - oldFloor;
                    joints["hips"].position += Vector3.up * (lift * (lift > 0f ? 1.35f : 1f) - Lowest(new[] { skin }));
                    Vector3 local = joints["hips"].localPosition;
                    for (int i = 0; i < 3; i++) hips[i].AddKey(time, local[i]);
                    foreach (var pair in joints)
                    {
                        Quaternion q = pair.Value.localRotation;
                        if (last.TryGetValue(pair.Key, out var before) && Quaternion.Dot(before, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        last[pair.Key] = q;
                        for (int i = 0; i < 4; i++) turns[pair.Key][i].AddKey(time, q[i]);
                    }
                }
                var clip = new AnimationClip { name = hero + "/" + source.name, frameRate = Rate };
                foreach (var pair in joints)
                {
                    string at = AnimationUtility.CalculateTransformPath(pair.Value, instance.transform);
                    for (int i = 0; i < 3 && pair.Key == "hips"; i++) clip.SetCurve(at, typeof(Transform), "m_LocalPosition." + "xyz"[i], hips[i]);
                    for (int i = 0; i < 4; i++) clip.SetCurve(at, typeof(Transform), "m_LocalRotation." + "xyzw"[i], turns[pair.Key][i]);
                }
                clip.EnsureQuaternionContinuity();
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = source.isLooping;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.AddObjectToAsset(clip, path);
            }
            foreach (var pair in rest) { joints[pair.Key].rotation = pair.Value.turn; joints[pair.Key].localPosition = pair.Value.local; }
        }

        /// <summary>Armour plates swing part of the way with the limb below them, without its twist.</summary>
        static void Follow(Transform plate, Transform limb, Transform end, Vector3 restDirection, float share, float limit)
        {
            Transform parent = plate.parent;
            Vector3 now = Quaternion.Inverse(parent.rotation) * (end.position - limb.position);
            Quaternion swing = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(restDirection, now), share);
            plate.localRotation = Quaternion.RotateTowards(Quaternion.identity, swing, limit);
        }
    }
}
