using System.Linq;
using Emberveil.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>What gives places their use: the walls and gates of the bases, watch stones, springs and the circles where runes rise.</summary>
    public static partial class WorldBuilder
    {
        // ---- Bases -------------------------------------------------------------------------

        static Vector2 Rim2(int team, float angle, float radius)
        {
            float a = angle * Mathf.Deg2Rad;
            return V2(MapLayout.BasePosition(team)) + new Vector2((team == 0 ? 1f : -1f) * Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        /// <summary>The wall that holds the terrace of a base: courses below its floor, a parapet above it, and posts beside every gate.</summary>
        static void BuildBaseWalls()
        {
            const float middle = MapLayout.BaseRadius - MapLayout.TerraceWall * 0.5f, face = MapLayout.BaseRadius + 0.05f;
            for (int team = 0; team < 2; team++)
                for (float angle = 0f; angle < 360f;)
                {
                    float size = Next(1.05f, 1.6f), turn = size / middle * Mathf.Rad2Deg;
                    if (angle + turn > 357f) { size = (360f - angle) * Mathf.Deg2Rad * middle; turn = 360f - angle; }
                    float at = angle + turn * 0.5f;
                    angle += turn;
                    Vector2 p = Rim2(team, at, middle);
                    if (MapLayout.DistanceToLanes(ToMap(p)) < MapLayout.GateHalfWidth + 0.7f) continue;
                    float yaw = team == 0 ? 90f - at : at - 90f;
                    var stone = Quaternion.Euler(Next(-0.8f, 0.8f), yaw + Next(-1f, 1f), 0f);
                    Vector3 On(Vector2 q, float y) => new Vector3(q.x, y, q.y);
                    var kit = _stone.At(p);
                    kit.Block(Matrix4x4.TRS(On(p, MapLayout.TerraceHeight + 0.13f), stone, Vector3.one), new Vector3(size - 0.03f, 0.62f, 0.98f), 0.07f, _random.Next(), PaleStone * Next(0.90f, 1.06f), 0.18f);
                    kit.Block(Matrix4x4.TRS(On(p, MapLayout.TerraceHeight + 0.52f), stone, Vector3.one), new Vector3(size - 0.02f, 0.18f, 1.16f), 0.06f, _random.Next(), PaleStone * Next(1.0f, 1.1f), Next(0.1f, 0.6f));
                    // The foot of the wall shows only where there is land below it.
                    Vector2 foot = Rim2(team, at, face + 0.9f);
                    float low = GroundHeight.At(foot.x, foot.y);
                    if (low > MapLayout.TerraceHeight * 0.6f) continue;
                    for (int row = 0; row < 3; row++)
                    {
                        float shift = row % 2 * 0.5f * turn, wide = size * face / middle;
                        Vector2 q = Rim2(team, at + shift, face - 0.32f + (2 - row) * 0.07f);
                        if (MapLayout.DistanceToLanes(ToMap(q)) < MapLayout.GateHalfWidth + 0.5f) continue;
                        kit.Block(Matrix4x4.TRS(On(q, -0.02f + row * 0.44f), Quaternion.Euler(Next(-1f, 1f), (team == 0 ? 90f - at - shift : at + shift - 90f) + Next(-1.5f, 1.5f), 0f), Vector3.one),
                            new Vector3(wide - 0.03f, 0.43f, 0.7f), 0.08f, _random.Next(), PaleStone * Next(0.74f, 0.92f), row == 0 ? 0.6f : 0.2f);
                    }
                    if (_random.NextDouble() < 0.4) Bush(Rim2(team, at, face + Next(0.35f, 0.7f)), Next(0.3f, 0.5f), 0);
                }
        }

        /// <summary>Two posts with a light and a banner in the colour of their team stand beside each gate.</summary>
        static void BuildBaseGates(Transform world)
        {
            var root = Child(world, "Base Gates");
            for (int team = 0; team < 2; team++)
            {
                var posts = new PropMesh(); var cloth = new MeshKit(); var light = new MeshKit();
                for (int lane = 0; lane < MapLayout.LaneCount; lane++)
                {
                    var path = MapLayout.LanePath(team, lane);
                    Vector2 origin = V2(path[0]), way = (V2(path[1]) - origin).normalized, across = new Vector2(-way.y, way.x);
                    const float side = MapLayout.GateHalfWidth + 0.95f, size = 1.32f;
                    float out_ = Mathf.Sqrt(Mathf.Pow(MapLayout.BaseRadius - MapLayout.TerraceWall * 0.5f, 2f) - side * side);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 p = origin + way * out_ + across * (side * s);
                        float yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                        Matrix4x4 place = Matrix4x4.TRS(new Vector3(p.x, MapLayout.TerraceHeight, p.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * size);
                        Matrix4x4 At3(float y) => place * Matrix4x4.Translate(new Vector3(0f, y, 0f));
                        posts.Block(At3(-0.45f), new Vector3(1.72f, 1.7f, 1.72f), 0.10f, 1, PaleStone * 0.86f, 0.35f);
                        posts.Block(At3(0.52f), new Vector3(1.36f, 0.34f, 1.36f), 0.08f, 2, PaleStone, 0.15f);
                        posts.Block(At3(1.12f), new Vector3(1.06f, 0.94f, 1.06f), 0.08f, 3, PaleStone * 1.04f, 0f);
                        posts.Block(At3(0.76f), new Vector3(1.16f, 0.13f, 1.16f), 0.05f, 4, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
                        posts.Block(At3(1.66f), new Vector3(1.38f, 0.22f, 1.38f), 0.07f, 5, PaleStone * 1.08f, 0.3f);
                        posts.Block(At3(1.82f), new Vector3(0.86f, 0.14f, 0.86f), 0.05f, 6, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
                        light.Transform = At3(2.42f);
                        light.Crystal(6, 0.30f, -0.50f, 0.05f, 0.72f, Color.white);
                        for (int k = 0; k < 4; k++)
                        {
                            float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                            posts.Block(At3(2.02f) * Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.40f, 0f, Mathf.Sin(a) * 0.40f), Quaternion.Euler(0f, -k * 90f - 45f, 0f) * Quaternion.Euler(0f, 0f, 14f), Vector3.one), new Vector3(0.10f, 0.42f, 0.14f), 0.03f, k, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
                        }
                        // Banners hang on the outside, toward whoever climbs the ramp.
                        Banner(cloth, place * Matrix4x4.TRS(new Vector3(0f, 0f, 0.57f), Quaternion.Euler(0f, -90f, 0f), Vector3.one), 0.74f, 1.52f, 0.30f, 0.04f);
                    }
                }
                Color color = Palette.Team(team);
                Spawn(root, "Posts " + team, Save(posts.Build("base_posts_" + team), "base_posts_" + team), RockMaterial(), true);
                Spawn(root, "Banners " + team, Save(cloth.Build("base_cloth_" + team), "base_cloth_" + team), ClothMaterial("BaseCloth" + team, color * 0.9f), true);
                Spawn(root, "Lights " + team, Save(light.Build("base_lights_" + team), "base_lights_" + team), Material("BaseLight" + team, "Emberveil/Crystal", m => { m.SetColor("_BaseColor", color); m.SetColor("_Emission", color * 1.3f); }), true)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ---- Stones, springs and runes -----------------------------------------------------

        static void BuildSpots(Transform world)
        {
            _random = new System.Random(21);
            var root = Child(world, "Spots");
            Material rock = RockMaterial(), crystal = Material("SpotCrystal", "Emberveil/Crystal", _ => { }), water = Material("SpotWater", "Emberveil/Pool", _ => { }), rune = VertexMaterial("BridgeRune", Color.white, 0.3f, Palette.Frost * 0.85f);

            // Watch stone: a carved pillar on two steps, with three claws around an eye of crystal.
            var body = new PropMesh(); var eye = new MeshKit();
            Course(body, 1.34f, -0.16f, 0.36f, 0.55f, 12, 0f, PaleStone * 0.82f, 0.5f);
            Course(body, 1.04f, 0.18f, 0.28f, 0.6f, 9, 11f, PaleStone * 0.94f, 0.25f);
            body.Column(new Vector3(0f, 1.34f, 0f), 0.50f, 1.55f, 0.95f, 8, 0f, PaleStone * 1.02f, PropMesh.Masonry, 0.1f);
            Course(body, 0.68f, 1.26f, 0.22f, 0.42f, 8, 0f, PaleStone * 1.08f, 0.35f);
            for (int i = 0; i < 4; i++) Bronze(body, i * 90f + 45f, 0.56f, 0.82f, new Vector3(0.30f, 0.62f, 0.10f), 4f);
            for (int i = 0; i < 3; i++) { Claw(body, i * 120f + 30f, 0.46f, 1.40f, 1.30f, 0.16f, 0.34f); Bronze(body, i * 120f + 90f, 0.64f, 1.38f, new Vector3(0.40f, 0.09f, 0.12f)); }
            Jewel(eye, 0.36f, 0.66f);
            eye.Transform = Matrix4x4.Rotate(Quaternion.Euler(18f, 0f, 10f));
            eye.Hoop(20, 0.62f, 0.69f, -0.035f, 0.035f, Color.white);
            Mesh stoneMesh = Save(body.Build("spot_stone"), "spot_stone"), eyeMesh = Save(eye.Build("spot_eye"), "spot_eye");

            // Spring: a basin with a carved wellhead behind it. The water rises again after somebody drank.
            body = new PropMesh();
            Course(body, 1.68f, -0.25f, 0.56f, 0.40f, 16, 0f, PaleStone * 0.95f, 0.55f);
            Course(body, 1.98f, -0.25f, 0.34f, 0.40f, 18, 7f, PaleStone * 0.80f, 0.75f);
            for (int i = 0; i < 4; i++) Bronze(body, i * 90f - 45f, 1.48f, 0.32f, new Vector3(0.42f, 0.06f, 0.34f));
            body.Column(new Vector3(0f, -0.10f, 0f), 1.4f, 2.6f, 0.2f, 16, 0f, PaleStone * 0.42f, PropMesh.Slab, 0.5f);
            Matrix4x4 Head(float y, float z, float lean = 0f) => Matrix4x4.TRS(new Vector3(0f, y, z), Quaternion.Euler(lean, 0f, 0f), Vector3.one);
            body.Block(Head(0.42f, 1.86f), new Vector3(1.50f, 1.10f, 0.72f), 0.10f, 1, PaleStone * 0.90f, 0.35f);
            body.Block(Head(1.20f, 1.90f, 3f), new Vector3(1.14f, 0.62f, 0.60f), 0.10f, 2, PaleStone * 1.0f, 0.2f);
            body.Block(Head(1.62f, 1.90f, 3f), new Vector3(1.36f, 0.22f, 0.76f), 0.07f, 3, PaleStone * 1.08f, 0.7f);
            body.Block(Head(1.12f, 1.58f), new Vector3(0.46f, 0.40f, 0.12f), 0.05f, 4, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
            body.Block(Head(1.00f, 1.46f, -16f), new Vector3(0.28f, 0.09f, 0.34f), 0.03f, 5, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
            foreach (float side in new[] { -1f, 1f }) body.Block(Matrix4x4.TRS(new Vector3(side * 0.88f, 0.34f, 1.74f), Quaternion.Euler(0f, side * 14f, 0f), Vector3.one), new Vector3(0.46f, 0.86f, 0.60f), 0.09f, 6, PaleStone * 0.86f, 0.6f);
            var pool = new MeshKit();
            for (int ring = 0; ring < 4; ring++) pool.Prism(24, 1.30f * (4 - ring) / 4f, 1.30f * (3 - ring) / 4f, ring * 0.012f, (ring + 1) * 0.012f, Color.white, 0f, false);
            // The jet: a curved ribbon from the spout into the water, wider where it lands.
            Vector3 Jet(int k, float s) { float t = k / 6f; return new Vector3(s * Mathf.Lerp(0.09f, 0.17f, t), Mathf.Lerp(0.90f, 0.03f, t * t), 1.32f - 0.70f * t); }
            for (int k = 0; k < 6; k++) pool.Quad(Jet(k, -1f), Jet(k, 1f), Jet(k + 1, 1f), Jet(k + 1, -1f), Color.white);
            Mesh basinMesh = Save(body.Build("spot_basin"), "spot_basin"), poolMesh = Save(pool.Build("spot_pool"), "spot_pool");

            // Rune circle: a round slab just above the water, with the rune floating over it.
            body = new PropMesh();
            Course(body, 1.62f, -0.40f, 0.52f, 0.62f, 12, 0f, PaleStone * 1.02f, 0.25f);
            for (int i = 0; i < 4; i++) Bronze(body, i * 90f + 15f, 1.30f, 0.12f, new Vector3(0.44f, 0.05f, 0.30f));
            body.Column(new Vector3(0f, 0.09f, 0f), 1.12f, 2.1f, 0.4f, 12, 0f, RuneStone * 0.9f, PropMesh.Slab, 0f);
            var marks = new MeshKit();
            marks.Hoop(28, 0.88f, 0.96f, 0.09f, 0.115f, Seam);
            for (int i = 0; i < 6; i++) { marks.Transform = Around(i * 60f); marks.Box(new Vector3(1.32f, 0.125f, 0f), new Vector3(0.24f, 0.02f, 0.08f), Seam); marks.Box(new Vector3(0.64f, 0.105f, 0f), new Vector3(0.26f, 0.02f, 0.07f), Seam); }
            var shard = new MeshKit();
            Jewel(shard, 0.58f, 1.02f);
            Orbiters(shard, 3, 1.02f, 0.13f, -0.1f);
            Mesh slabMesh = Save(body.Build("spot_circle"), "spot_circle"), marksMesh = Save(marks.Build("spot_marks"), "spot_marks"), shardMesh = Save(shard.Build("spot_rune"), "spot_rune");

            for (int i = 0; i < MapLayout.Spots.Length; i++)
            {
                var site = MapLayout.Spots[i];
                Vector2 p = V2(site.Center);
                var go = Child(root, site.Kind + " " + i);
                go.position = site.Kind == SpotKind.Rune ? new Vector3(p.x, WaterLevel, p.y) : Ground(p);
                // The wellhead stands behind the water, seen from the camera.
                if (site.Kind != SpotKind.Spring) go.rotation = Quaternion.Euler(0f, Next(0f, 360f), 0f);
                Transform gem;
                if (site.Kind == SpotKind.Stone) { Spawn(go, "Body", stoneMesh, rock, true); gem = Spawn(go, "Eye", eyeMesh, crystal, false).transform; gem.localPosition = new Vector3(0f, 2.24f, 0f); }
                else if (site.Kind == SpotKind.Spring) { Spawn(go, "Basin", basinMesh, rock, true); gem = Spawn(go, "Pool", poolMesh, water, false).transform; gem.localPosition = new Vector3(0f, 0.16f, 0f); }
                else { Spawn(go, "Circle", slabMesh, rock, true); Spawn(go, "Marks", marksMesh, rune, true); gem = Spawn(go, "Rune", shardMesh, crystal, false).transform; gem.localPosition = new Vector3(0f, 1.62f, 0f); }
                if (site.Kind != SpotKind.Stone) gem.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                go.gameObject.AddComponent<SpotView>().Set(i, site.Kind, gem);
            }
        }
    }
}
