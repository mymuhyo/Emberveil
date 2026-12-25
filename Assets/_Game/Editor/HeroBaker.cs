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
            Bake("orrin", "bellmace", "bellshield");
            Bake("brakka", "axe", null);
            Bake("sable", "dagger", "dagger");
            Bake("ilyra", "staff", null);
            Bake("tamsin", null, "bow");
            Bake("shrine", null, null);
            Bake("boss", null, null, triangles: 9000);
            Bake("camp", null, null, triangles: 3600);
            Repaint("camp", "camp_young");
            Repaint("camp", "camp_elder");
            // Dozens of minions are on screen at once.
            Bake("minion_blade", "minionblade", null, triangles: 2600);
            Bake("minion_archer", "minionstaff", null, triangles: 2200);
            Bake("minion_brute", null, null, triangles: 2600);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Weapons are generated ones from Art/Heroes.</summary>
        static void Bake(string hero, string right, string left, int triangles = MatchTriangles)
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
            Mesh light = CharacterBaker.Simplified(Object.Instantiate(body.Mesh), triangles);
            light.name = hero;
            light = Save(light, $"{Output}{hero}_mesh.asset");
            if (UnitLook.IsHero("Characters/" + hero)) Save(body.Mesh, $"{Output}{hero}_full.asset");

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
            Hold(joints["handslot.r"], right);
            Hold(joints["handslot.l"], left);
            instance.AddComponent<Animator>().cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            PrefabUtility.SaveAsPrefabAsset(instance, $"{Output}{hero}.prefab");
            Object.DestroyImmediate(instance);
            Object.DestroyImmediate(old);
        }

        /// <summary>Saves a finished body again in other colours, painted by Tools/hero3d/variants.py.</summary>
        static void Repaint(string body, string name)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Output}{body}.prefab"));
            instance.name = name;
            instance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial = HeroImporter.Material(name, body);
            PrefabUtility.SaveAsPrefabAsset(instance, $"{Output}{name}.prefab");
            Object.DestroyImmediate(instance);
        }

        /// <summary>Bakes only the boss again, after a change to how it moves.</summary>
        public static void BakeBoss() { Bake("boss", null, null, triangles: 9000); AssetKit.BuildClips(); AssetDatabase.SaveAssets(); }

        [MenuItem("Emberveil/Repaint Creatures")]
        public static void RepaintAll() { Repaint("camp", "camp_young"); Repaint("camp", "camp_elder"); AssetDatabase.SaveAssets(); }

        static void Hold(Transform hand, string weapon)
        {
            if (weapon == null) return;
            string path = $"{Output}{weapon}_mesh.asset";
            Mesh mesh = HeroImporter.Read(weapon).Mesh;
            mesh.boneWeights = null;
            var held = new GameObject(weapon);
            held.transform.SetParent(hand, false);
            held.AddComponent<MeshFilter>().sharedMesh = Save(mesh, path);
            held.AddComponent<MeshRenderer>().sharedMaterial = HeroImporter.Material(weapon);
        }

        /// <summary>Keeps the identity of a mesh that is already saved, so prefabs do not lose it.</summary>
        static Mesh Save(Mesh mesh, string path)
        {
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, saved);
            EditorUtility.SetDirty(saved);
            // Without loading it again, the Editor goes on drawing the old one.
            AssetDatabase.SaveAssetIfDirty(saved);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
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
            var names = new HashSet<string>(look.Attacks.Concat(look.Casts ?? new string[0]).Concat(look.Casts != null ? Shared : new string[0])) { look.Idle, look.Run, look.Death };
            if (look.Spawn != null) names.Add(look.Spawn);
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

            // Writes one clip: poses the joints frame by frame and keeps the hips and every turn.
            void Record(string name, float length, bool loops, System.Action<float> pose)
            {
                int frames = Mathf.Max(2, Mathf.RoundToInt(length * Rate) + 1);
                var turns = joints.Keys.ToDictionary(k => k, k => new AnimationCurve[4].Select(_ => new AnimationCurve()).ToArray());
                var last = new Dictionary<string, Quaternion>();
                var hips = new AnimationCurve[3].Select(_ => new AnimationCurve()).ToArray();
                for (int f = 0; f < frames; f++)
                {
                    float time = Mathf.Min(length, f / Rate);
                    pose(time);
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
                var clip = new AnimationClip { name = hero + "/" + name, frameRate = Rate };
                foreach (var pair in joints)
                {
                    string at = AnimationUtility.CalculateTransformPath(pair.Value, instance.transform);
                    for (int i = 0; i < 3 && pair.Key == "hips"; i++) clip.SetCurve(at, typeof(Transform), "m_LocalPosition." + "xyz"[i], hips[i]);
                    for (int i = 0; i < 4; i++) clip.SetCurve(at, typeof(Transform), "m_LocalRotation." + "xyzw"[i], turns[pair.Key][i]);
                }
                clip.EnsureQuaternionContinuity();
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loops;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.AddObjectToAsset(clip, path);
            }

            foreach (var source in sources)
                Record(source.name, source.length, source.isLooping, time =>
                {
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
                });
            if (look.Sleep != null)
                Record(look.Sleep, SleepBreath, true, time =>
                {
                    foreach (var pair in rest) joints[pair.Key].rotation = pair.Value.turn;
                    joints["hips"].position = rest["hips"].at;
                    Doze(joints, Mathf.Sin(time / SleepBreath * Mathf.PI * 2f));
                    // The hands stay on the ground while the back rises and falls, so the floor is found for the still pose only.
                    joints["hips"].position += Vector3.down * (Lowest(new[] { skin }) + 0.02f);
                });
            foreach (var pair in rest) { joints[pair.Key].rotation = pair.Value.turn; joints[pair.Key].localPosition = pair.Value.local; }
        }

        /// <summary>One breath of a sleeping creature, in seconds.</summary>
        const float SleepBreath = 4.6f;

        /// <summary>Sits with folded legs, hands on the ground and the head sunk to one side. The pack has no such pose, so it is set joint by joint.</summary>
        static void Doze(Dictionary<string, Transform> joints, float breath)
        {
            void Turn(string name, Vector3 by) => joints[name].rotation = Quaternion.Euler(by) * joints[name].rotation;
            void Point(string name, string next, Vector3 way) => joints[name].rotation = Quaternion.FromToRotation(joints[next].position - joints[name].position, way) * joints[name].rotation;
            Turn("hips", new Vector3(-14f, 0f, 0f));
            Turn("spine", new Vector3(12f - 1.6f * breath, 0f, 0f));
            Turn("chest", new Vector3(16f - 2.4f * breath, 8f, 5f));
            Turn("head", new Vector3(12f + 2.6f * breath, 16f, 12f));
            foreach (string side in new[] { ".l", ".r" })
            {
                float s = joints["upperarm" + side].position.x < 0f ? -1f : 1f;
                Quaternion foot = joints["foot" + side].rotation;
                Point("upperleg" + side, "lowerleg" + side, new Vector3(s * 0.85f, 0.35f, 0.60f));
                Point("lowerleg" + side, "foot" + side, new Vector3(-s * 0.45f, -0.65f, 0.65f));
                joints["foot" + side].rotation = Quaternion.Euler(-20f, s * 12f, 0f) * foot;
                Point("upperarm" + side, "lowerarm" + side, new Vector3(s * (0.62f + 0.03f * breath), -0.62f, s < 0f ? 0.48f : 0.38f));
                Point("lowerarm" + side, "hand" + side, s < 0f ? new Vector3(0.62f, -0.55f - 0.04f * breath, 0.55f) : new Vector3(-0.15f, -0.62f - 0.04f * breath, 0.76f));
            }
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
