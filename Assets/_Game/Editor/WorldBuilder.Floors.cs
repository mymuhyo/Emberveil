using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberveil.EditorTools
{
    /// <summary>Round floors of cut stone with channels of light: the bases, the feet of the towers, the shrine, the hill and the middle of each lane.</summary>
    public static partial class WorldBuilder
    {
        static readonly Color DawnFloor = new Color(1.02f, 0.93f, 0.82f), DuskFloor = new Color(0.66f, 0.68f, 0.86f), CourtFloor = new Color(0.74f, 0.90f, 0.94f);

        /// <summary>One ring of paving stones. A stone is left out by chance, or where <paramref name="skip"/> says so.</summary>
        static void Paving(PropMesh stone, Vector3 middle, float inner, float outer, int count, float turn, float lost, float moss, Color tint, System.Func<Vector2, bool> skip = null)
        {
            float each = 360f / count, gap = 0.035f / outer * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float from = turn + i * each, to = from + each;
                Vector2 way = Way((from + to) * 0.5f), heart = new Vector2(middle.x, middle.z);
                if (_random.NextDouble() < lost || skip != null && (skip(heart + way * outer) || skip(heart + way * inner))) continue;
                stone.Tile(middle + Vector3.down * Next(0f, 0.022f), inner, outer, from + gap, to - gap, 0.05f, 0.07f, _random.Next(), tint * Next(0.84f, 1.08f), moss * Next(0.4f, 1.3f));
            }
        }

        /// <summary>A round channel of light. <paramref name="kind"/> 0 empties like a clock, 1 always glows. The Dial shader explains the numbers.</summary>
        static void Channel(PropMesh lines, Vector3 low, float inner, float outer, float kind, int sides, System.Func<Vector2, bool> skip = null)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector2 at2 = Way(270f - 360f * (i + 0.5f) / sides) * outer;
                if (skip != null && skip(new Vector2(low.x, low.z) + at2)) continue;
                int first = -1;
                for (int k = 0; k < 4; k++)
                {
                    float t = (i + (k == 1 || k == 2 ? 1f : 0f)) / sides, radius = k < 2 ? inner : outer;
                    // Every clock starts on the side of the camera.
                    Vector2 way = Way(270f - 360f * t);
                    int at = lines.Add(low + new Vector3(way.x * radius, 0f, way.y * radius), Vector3.up, new Vector4(t, kind, radius, k < 2 ? 0f : 1f), Color.white);
                    if (first < 0) first = at;
                }
                lines.Triangle(first, first + 2, first + 1); lines.Triangle(first, first + 3, first + 2);
            }
        }

        /// <summary>A thin bar of bronze let into a floor, from one point to another.</summary>
        static void Inlay(PropMesh kit, Vector3 middle, Vector2 a, Vector2 b, float width)
        {
            Vector2 at = (a + b) * 0.5f, way = b - a;
            kit.Block(Matrix4x4.TRS(middle + new Vector3(at.x, 0.002f, at.y), Quaternion.Euler(0f, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f), Vector3.one), new Vector3(width, 0.05f, way.magnitude), 0.018f, 3, BronzeTint, PropMesh.Bronze, PropMesh.Slab);
        }

        /// <summary>A channel that shines in one colour and knows whose place it is.</summary>
        static void Lamp(Transform root, string name, PropMesh lines, Color color, int team, Vector2 place)
        {
            var go = Spawn(root, name, Save(lines.Build(name), name), Material("Dial" + (team < 0 ? "Frost" : team.ToString()), "Emberveil/Dial", m => { m.SetFloat("_Own", 1f); m.SetColor("_Lamp", color); }), true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (team >= 0) go.AddComponent<FloorLight>().Set(team, place);
        }

        static void BuildFloors(Transform world)
        {
            var random = _random;
            _random = new System.Random(61);
            var root = Child(world, "Floors");
            var stone = new Squares(40f);
            for (int team = 0; team < 2; team++)
            {
                BaseFloor(root, stone, team);
                for (int lane = 0; lane < MapLayout.LaneCount; lane++)
                    for (int tier = 0; tier < 2; tier++) TowerFloor(root, stone, team, lane, tier);
            }
            ShrineFloor(root, stone);
            LaneMedallion(root, stone, "medallion_middle", Vector2.zero, 3.9f);
            LaneMedallion(root, stone, "medallion_north", new Vector2(0f, 41f), 2.7f);
            LaneMedallion(root, stone, "medallion_south", new Vector2(0f, -39f), 2.7f);
            foreach (var hill in MapLayout.Hills) HillFloor(root, stone, hill);
            foreach (var piece in stone.Spawn(root, "floor", RockMaterial(), false)) piece.gameObject.isStatic = true;
            _random = random;
        }

        /// <summary>The plaza of a base. Dawn has a sun around its Core, Dusk a ring of crescent moons.</summary>
        static void BaseFloor(Transform root, Squares squares, int team)
        {
            Vector2 heart = V2(MapLayout.BasePosition(team)), spawn = V2(MapLayout.SpawnPoint(team));
            var stone = squares.At(heart); var lines = new PropMesh();
            Vector3 middle = new Vector3(heart.x, MapLayout.TerraceHeight + 0.045f, heart.y), low = middle + Vector3.down * 0.028f;
            Color tint = team == 0 ? DawnFloor : DuskFloor;
            bool Spawn2(Vector2 p) => Vector2.Distance(p, spawn) < 1.9f;
            Paving(stone, middle, 3.55f, 5.00f, 24, 0f, 0f, 0f, tint * 1.05f);
            Paving(stone, middle, 5.34f, 6.90f, 24, 7.5f, 0f, 0.04f, tint * 0.92f);
            Paving(stone, middle, 6.95f, 8.56f, 36, 0f, 0f, 0.06f, tint * 1.02f, Spawn2);
            Paving(stone, middle, 8.92f, 10.6f, 40, 4.5f, 0f, 0.08f, tint * 0.90f, Spawn2);
            Paving(stone, middle, 10.65f, 12.3f, 48, 0f, 0f, 0.14f, tint * 1.0f, Spawn2);
            Paving(stone, middle, 12.35f, 13.9f, 52, 3f, 0.03f, 0.45f, tint * 0.86f);
            Channel(lines, low, 4.97f, 5.37f, 1f, 64);
            Channel(lines, low, 8.53f, 8.95f, 0f, 112, Spawn2);

            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f + 15f;
                Vector2 way = Way(angle), across = new Vector2(-way.y, way.x);
                if (Spawn2(heart + way * 8f)) continue;
                if (team == 0)
                {
                    // Rays: long and short ones in turn, each a slim blade of bronze.
                    float tip = i % 2 == 0 ? 8.35f : 7.4f;
                    foreach (float s in new[] { -1f, 1f }) Inlay(stone, middle, way * 5.5f + across * (s * 0.62f), way * tip, 0.11f);
                    Inlay(stone, middle, way * 5.5f - across * 0.62f, way * 5.5f + across * 0.62f, 0.11f);
                }
                else
                {
                    // Crescents: two arcs that meet in points.
                    Vector2 at = way * 6.95f;
                    foreach (var (radius, shift, reach) in new[] { (0.92f, 0f, 118f), (0.80f, 0.42f, 88f) })
                        for (int k = 0; k < 6; k++)
                        {
                            float a = Mathf.Lerp(-reach, reach, k / 6f), b = Mathf.Lerp(-reach, reach, (k + 1f) / 6f);
                            Vector2 P(float d) => at + way * (shift - radius * Mathf.Cos(d * Mathf.Deg2Rad)) + across * (radius * Mathf.Sin(d * Mathf.Deg2Rad));
                            Inlay(stone, middle, P(a), P(b), 0.10f);
                        }
                }
            }
            for (int i = 0; i < 48; i++) Bronze2(stone, middle, i * 7.5f, 12.32f, 0.55f);

            // The circle where heroes return: a low step with its own ring of light.
            Vector3 up = new Vector3(spawn.x, MapLayout.TerraceHeight + 0.12f, spawn.y);
            Paving(stone, up, 0.02f, 0.85f, 6, 0f, 0f, 0f, tint * 1.12f);
            Paving(stone, up, 0.88f, 1.55f, 12, 15f, 0f, 0f, tint * 0.95f);
            Paving(stone, up, 1.82f, 2.55f, 18, 0f, 0f, 0.05f, tint * 1.08f);
            Channel(lines, up + Vector3.down * 0.028f, 1.52f, 1.85f, 1f, 40);
            stone.Column(up + Vector3.down * 0.03f, 2.6f, 6.6f, 0.2f, 28, 0f, tint * 0.7f, PropMesh.Slab, 0f);
            Lamp(root, "base_light_" + team, lines, Glow(team), team, V2(MapLayout.CorePosition(team)));
        }

        static Color Glow(int team) => Palette.Team(team) * 1.15f;

        static void Bronze2(PropMesh kit, Vector3 middle, float angle, float radius, float length)
        {
            Vector2 way = Way(angle), across = new Vector2(-way.y, way.x) * (length * 0.5f);
            Inlay(kit, middle, way * radius - across, way * radius + across, 0.10f);
        }

        /// <summary>The floor around a tower. Its ring of light empties as the tower is hurt and dies with it.</summary>
        static void TowerFloor(Transform root, Squares squares, int team, int lane, int tier)
        {
            Vector2 p = V2(MapLayout.TowerPosition(team, lane, tier));
            var stone = squares.At(p); var lines = new PropMesh();
            Vector3 middle = Ground(p, 0.045f);
            Color tint = team == 0 ? DawnFloor : DuskFloor;
            Paving(stone, middle, 1.70f, 2.62f, 16, Next(0f, 20f), 0f, 0.10f, tint);
            Paving(stone, middle, 2.94f, 3.80f, 22, Next(0f, 20f), 0.16f, 0.40f, tint * 0.88f);
            for (int i = 0; i < 8; i++) Bronze2(stone, middle, i * 45f + 22.5f, 2.50f, 0.9f);
            Channel(lines, middle + Vector3.down * 0.028f, 2.59f, 2.97f, 0f, 56);
            Lamp(root, $"tower_light_{team}{lane}{tier}", lines, Glow(team), team, p);
        }

        static void ShrineFloor(Transform root, Squares squares)
        {
            Vector2 p = V2(MapLayout.ShrinePosition);
            var stone = squares.At(p); var lines = new PropMesh();
            Vector3 middle = Ground(p, 0.05f), low = middle + Vector3.down * 0.028f;
            Paving(stone, middle, 0.02f, 0.92f, 6, 0f, 0f, 0f, CourtFloor * 1.1f);
            Paving(stone, middle, 0.96f, 1.90f, 10, 18f, 0f, 0.05f, CourtFloor * 0.95f);
            Paving(stone, middle, 2.16f, 3.20f, 16, 0f, 0f, 0.12f, CourtFloor * 1.04f);
            Paving(stone, middle, 3.24f, 4.28f, 22, 6f, 0.05f, 0.30f, CourtFloor * 0.9f);
            Channel(lines, low, 1.87f, 2.19f, 1f, 48);
            Channel(lines, low, 4.24f, 4.48f, 1f, 72);
            // Six waves of bronze run out from the middle.
            for (int i = 0; i < 6; i++)
                for (int k = 0; k < 4; k++)
                {
                    Vector2 P(float t) => Way(i * 60f + 30f + 20f * Mathf.Sin(t * Mathf.PI * 1.5f)) * Mathf.Lerp(2.3f, 4.15f, t);
                    Inlay(stone, middle, P(k / 4f), P((k + 1f) / 4f), 0.10f);
                }
            Lamp(root, "shrine_light", lines, new Color(0.22f, 0.95f, 0.95f), -1, p);
        }

        /// <summary>Marks the middle of a lane: half of it in Dawn's stone, half in Dusk's.</summary>
        static void LaneMedallion(Transform root, Squares squares, string name, Vector2 p, float size)
        {
            var stone = squares.At(p);
            Vector3 middle = Ground(p, 0.045f), low = middle + Vector3.down * 0.028f;
            void Halves(float inner, float outer, int count, float lost, float moss)
            {
                Paving(stone, middle, inner, outer, count, 90f, lost, moss, DuskFloor, q => q.x < p.x - 0.01f);
                Paving(stone, middle, inner, outer, count, 90f, lost, moss, DawnFloor, q => q.x > p.x + 0.01f);
            }
            bool big = size > 3f;
            Halves(0.02f, size * 0.24f, 6, 0f, 0f);
            Halves(size * 0.25f, size * 0.50f, big ? 14 : 10, 0f, 0.04f);
            Halves(size * 0.60f, size, big ? 22 : 16, 0.06f, 0.30f);
            for (int team = 0; team < 2; team++)
            {
                var lines = new PropMesh();
                float side = team == 0 ? -1f : 1f;
                Channel(lines, low, size * 0.50f - 0.02f, size * 0.60f + 0.02f, 1f, 48, q => (q.x - p.x) * side < 0f);
                var go = Spawn(root, name + team, Save(lines.Build(name + team), name + team), Material("Dial" + team, "Emberveil/Dial", m => { m.SetFloat("_Own", 1f); m.SetColor("_Lamp", Glow(team)); }), true);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < 4; i++) foreach (float s in new[] { -1f, 1f }) Inlay(stone, middle, Way(i * 90f + s * 14f) * size * 0.63f, Way(i * 90f) * size * 0.96f, 0.09f);
        }

        /// <summary>The top of the Overlook is paved around its watch stone, and broad steps climb both ramps.</summary>
        static void HillFloor(Transform root, Squares squares, Hill hill)
        {
            Vector2 p = V2(hill.Center);
            var stone = squares.At(p); var lines = new PropMesh();
            Vector3 middle = Ground(p, 0.045f);
            Paving(stone, middle, 1.15f, 2.05f, 12, 0f, 0f, 0.35f, CourtFloor);
            Paving(stone, middle, 2.36f, 3.20f, 18, 5f, 0.22f, 0.75f, CourtFloor * 0.9f);
            Channel(lines, middle + Vector3.down * 0.028f, 2.02f, 2.39f, 1f, 48);
            Lamp(root, p.x < 0f ? "hill_light_0" : "hill_light_1", lines, new Color(0.22f, 0.82f, 1f), -1, p);
            foreach (float angle in new[] { hill.RampA, hill.RampB })
            {
                Vector2 way = Way(angle), across = new Vector2(-way.y, way.x);
                for (float r = 3.5f; r < 11f; r += 0.62f)
                {
                    Vector2 q = p + way * r;
                    float height = GroundHeight.At(q.x, q.y), drop = GroundHeight.At(q.x - way.x * 0.6f, q.y - way.y * 0.6f) - GroundHeight.At(q.x + way.x * 0.6f, q.y + way.y * 0.6f);
                    if (r > 4.5f && (drop < 0.06f || height < 0.05f)) continue;
                    float wide = 3.3f;
                    for (float u = -wide * 0.5f; u < wide * 0.5f - 0.2f;)
                    {
                        float size = Next(0.7f, 1.35f);
                        if (wide * 0.5f - u - size < 0.5f) size = wide * 0.5f - u;
                        Vector2 at = q + across * (u + size * 0.5f);
                        u += size;
                        if (_random.NextDouble() < 0.07) continue;
                        stone.Block(Matrix4x4.TRS(new Vector3(at.x, height - 0.10f + Next(-0.02f, 0.02f), at.y), Quaternion.Euler(Next(-1.5f, 1.5f), 90f - angle + Next(-2f, 2f), Next(-1.5f, 1.5f)), Vector3.one), new Vector3(size - 0.04f, 0.32f, 0.66f), 0.07f, _random.Next(), CourtFloor * Next(0.86f, 1.05f), Next(0.1f, 0.7f));
                    }
                }
            }
        }
    }
}
