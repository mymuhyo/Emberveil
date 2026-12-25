using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Emberveil.Sim;
using UnityEditor;
using UnityEngine;

namespace Emberveil.EditorTools
{
    /// <summary>Pictures of the whole map: what the ground is made of, how much light reaches it, and where short grass grows.</summary>
    public static partial class WorldBuilder
    {
        const int MapWide = (int)MapLayout.HalfWidth * 12, MapHigh = (int)MapLayout.HalfHeight * 12;
        const string ControlPath = Art + "Textures/map_control.png", ShadePath = Art + "Textures/map_shade.png", MeadowPath = Art + "Textures/map_meadow.png";

        /// <summary>r = fallen leaves, g = bare earth, b = cobbles, a = cut slabs.</summary>
        static Color[] _control;

        static Vector2 PixelPlace(int i) => new Vector2((i % MapWide + 0.5f) / MapWide * 2f * MapLayout.HalfWidth - MapLayout.HalfWidth, (i / MapWide + 0.5f) / MapHigh * 2f * MapLayout.HalfHeight - MapLayout.HalfHeight);

        static Color ControlAt(Vector2 p)
        {
            int x = Mathf.Clamp((int)((p.x + MapLayout.HalfWidth) / (2f * MapLayout.HalfWidth) * MapWide), 0, MapWide - 1), y = Mathf.Clamp((int)((p.y + MapLayout.HalfHeight) / (2f * MapLayout.HalfHeight) * MapHigh), 0, MapHigh - 1);
            return _control[y * MapWide + x];
        }

        /// <summary>How much of the ground here is stone or trodden earth, where nothing grows.</summary>
        static float Paved(Vector2 p) { Color c = ControlAt(p); return Mathf.Max(c.b, Mathf.Max(c.a, c.g)); }

        /// <summary>The ways heroes really walk between lanes, camps and crossings, asked from the game's own path finder.</summary>
        static List<Vector2[]> Trails()
        {
            var grid = new NavGrid();
            var trails = new List<Vector2[]>();
            void Way(Vec2 a, Vec2 b, int phase = 0)
            {
                foreach (int side in new[] { 1, -1 })
                {
                    grid.Phase = phase;
                    Vec2 from = new Vec2(a.X * side, a.Y), to = new Vec2(b.X * side, b.Y);
                    var path = new List<Vec2>();
                    if (grid.FindPath(grid.NearestWalkable(from), grid.NearestWalkable(to), path)) trails.Add(new[] { V2(from) }.Concat(path.Select(V2)).ToArray());
                }
            }
            Vec2 P(float x, float y) => new Vec2(x, y);
            Vec2 north = MapLayout.Camps[0].Center, south = MapLayout.Camps[1].Center, hill = MapLayout.Hills[0].Center;
            // From every camp to the next one, and to the springs.
            Way(MapLayout.Camps[2].Center, P(-46.5f, 11.8f)); Way(MapLayout.Camps[2].Center, P(-53f, 15f)); Way(MapLayout.Camps[3].Center, hill); Way(MapLayout.Camps[3].Center, MapLayout.Camps[2].Center);
            Way(MapLayout.Camps[4].Center, P(-53f, -15f)); Way(MapLayout.Camps[4].Center, MapLayout.Camps[5].Center); Way(MapLayout.Camps[5].Center, P(-21f, -20f)); Way(MapLayout.Camps[5].Center, P(-25f, -34f));
            // The northern wood.
            Way(P(-41f, 4f), north); Way(P(-22f, 4f), north); Way(north, P(-38f, 30f)); Way(north, hill); Way(P(-20f, 35f), hill); Way(hill, P(-10.5f, 24f)); Way(P(-46f, 13f), north); Way(P(-9f, 14f), P(-20f, 13f));
            // The southern ruins.
            Way(P(-42f, -4f), south); Way(P(-26.5f, -4f), south); Way(south, P(-42f, -26f)); Way(south, P(-21f, -20f)); Way(P(-21f, -20f), P(-8f, -22f)); Way(P(-25f, -34f), P(-12f, -22f)); Way(P(-46f, -13f), south);
            return trails;
        }

        static void BakeControl()
        {
            var trails = Trails();
            _control = new Color[MapWide * MapHigh];
            Vector2 shrine = V2(MapLayout.ShrinePosition), boss = V2(MapLayout.BossPosition);
            var towers = new List<Vector2>();
            for (int team = 0; team < 2; team++) for (int lane = 0; lane < MapLayout.LaneCount; lane++) for (int tier = 0; tier < 2; tier++) towers.Add(V2(MapLayout.TowerPosition(team, lane, tier)));
            float baseX = MapLayout.BasePosition(1).X;
            var medallions = new[] { (Vector2.zero, 3.9f), (new Vector2(0f, 41f), 2.7f), (new Vector2(0f, -39f), 2.7f) };

            float Room(Vector2 p, float x0, float y0, float x1, float y1) => Mathf.Min(Mathf.Min(p.x - x0, x1 - p.x), Mathf.Min(p.y - y0, y1 - p.y));
            var noise = new float[MapWide * MapHigh * 3];
            for (int i = 0; i < _control.Length; i++)
            {
                // Perlin noise is not safe to ask from many threads, so it is taken first.
                Vector2 p = PixelPlace(i);
                noise[i * 3] = Fbm(p, 0.42f, 21f) - 0.5f; noise[i * 3 + 1] = Fbm(p, 0.13f, 4f) - 0.5f; noise[i * 3 + 2] = Fbm(p, 1.1f, 55f) - 0.5f;
            }
            Parallel.For(0, _control.Length, i =>
            {
                Vector2 p = PixelPlace(i), f = new Vector2(-Mathf.Abs(p.x), p.y);
                float rough = noise[i * 3], patch = noise[i * 3 + 1], fine = noise[i * 3 + 2];
                float lane = LaneDistance(p), wall = WallDistance(p), y = MapLayout.HeightAt(ToMap(p));

                // Roads: worn cobbles in the middle, trodden earth beside them, grass reclaiming the edge.
                float edge = lane + rough * 2.2f + fine * 0.7f;
                float cobble = Mathf.InverseLerp(4.3f, 3.1f, edge) * Mathf.Lerp(1f, 0.34f, Mathf.InverseLerp(-0.02f, 0.17f, patch + rough * 0.3f)), earth = Mathf.InverseLerp(5.7f, 4.2f, edge);

                // Trails: one to two metres of earth, thinning out in places.
                float trail = float.MaxValue;
                foreach (var way in trails) for (int k = 0; k + 1 < way.Length; k++) trail = Mathf.Min(trail, Vec2.DistanceToSegment(ToMap(p), ToMap(way[k]), ToMap(way[k + 1])));
                earth = Mathf.Max(earth, Mathf.InverseLerp(1.35f, 0.35f, trail + rough * 1.9f + fine * 0.7f) * (0.86f - patch * 0.6f));
                foreach (var camp in MapLayout.Camps) earth = Mathf.Max(earth, 0.9f * Mathf.InverseLerp(3.6f, 2.0f, Vector2.Distance(p, V2(camp.Center)) + rough * 3f));
                foreach (var hill in MapLayout.Hills)
                    earth = Mathf.Max(earth, 0.9f * Mathf.InverseLerp(-3f, -12f, hill.AngleToRamp(ToMap(p)) + rough * 12f) * Mathf.InverseLerp(3.4f, 1.6f, Mathf.Abs(Vector2.Distance(p, V2(hill.Center)) - hill.Radius - 0.6f)));

                // Paving: bases, tower feet, the lairs and the drowned rooms of the south.
                float slab = Mathf.InverseLerp(14.6f, 13.6f, Vector2.Distance(new Vector2(Mathf.Abs(p.x), p.y), new Vector2(baseX, 0f)) + rough * 0.8f);
                foreach (var tower in towers) slab = Mathf.Max(slab, Mathf.InverseLerp(3.9f, 3.2f, Vector2.Distance(p, tower) + rough * 1.1f));
                foreach (var (middle, room) in medallions) slab = Mathf.Max(slab, Mathf.InverseLerp(room + 0.5f, room - 0.1f, Vector2.Distance(p, middle) + rough * 0.7f));
                slab = Mathf.Max(slab, Mathf.InverseLerp(6.9f, 6.0f, Vector2.Distance(p, boss) + rough * 0.5f));
                slab = Mathf.Max(slab, Mathf.InverseLerp(5.2f, 4.6f, Vector2.Distance(p, shrine) + rough * 0.4f));
                slab = Mathf.Max(slab, Mathf.InverseLerp(-0.2f, 0.7f, Room(f, -9f, -30.6f, 0.1f, -13.4f) + rough * 1.2f) * Mathf.InverseLerp(0.20f, 0.02f, patch + fine * 0.2f));
                slab = Mathf.Max(slab, Mathf.InverseLerp(-0.1f, 0.9f, Room(f, -25.6f, -26.6f, -16.4f, -13.4f) + rough * 1.4f) * Mathf.InverseLerp(0.24f, 0.05f, patch + fine * 0.3f));
                slab = Mathf.Max(slab, 0.9f * Mathf.InverseLerp(0f, 1.4f, Room(f, -17f, -29.5f, -8.6f, -13.5f) + rough * 2.2f) * Mathf.InverseLerp(0.13f, -0.05f, patch + fine * 0.4f));
                slab = Mathf.Max(slab, 0.9f * Mathf.InverseLerp(5.4f, 3.2f, Vector2.Distance(f, new Vector2(-34f, -17f)) + rough * 4f) * Mathf.InverseLerp(0.15f, -0.02f, patch));
                foreach (var bridge in MapLayout.Bridges) foreach (var end in new[] { bridge.Span.A, bridge.Span.B }) slab = Mathf.Max(slab, Mathf.InverseLerp(3.1f, 2.0f, Vector2.Distance(p, V2(end)) + rough * 1.2f));

                // Leaves gather under trees, against walls and where nobody walks.
                bool woods = p.y > 6f;
                float litter = Mathf.InverseLerp(0.02f, 0.26f, patch + rough * 0.35f) * (woods ? 0.85f : 0.45f);
                litter = Mathf.Max(litter, Mathf.InverseLerp(1.5f, 0.1f, wall + rough * 1.6f) * (woods ? 1f : 0.6f));
                litter = Mathf.Max(litter, Mathf.InverseLerp(-2.4f, -0.9f, MapLayout.DistanceToEdge(ToMap(p)) + rough * 1.6f) * 0.75f);
                foreach (var grass in MapLayout.Brush) litter = Mathf.Max(litter, Mathf.InverseLerp(grass.Radius + 0.7f, grass.Radius - 0.5f, Vector2.Distance(p, V2(grass.Center)) + rough));
                if (y < -0.5f) litter *= 0.2f;
                _control[i] = new Color(Mathf.Clamp01(litter), Mathf.Clamp01(earth), Mathf.Clamp01(cobble), Mathf.Clamp01(slab));
            });
            Write(ControlPath, _control);
        }

        /// <summary>
        /// Looks from every spot of the ground in sixteen directions and measures how much sky is left between walls, trees and towers.
        /// The soft shade this gives is what makes things look planted instead of dropped on the map.
        /// </summary>
        static void BakeShade()
        {
            var ground = new float[MapWide * MapHigh]; var high = new float[MapWide * MapHigh]; var tone = new float[MapWide * MapHigh];
            for (int i = 0; i < tone.Length; i++) { Vector2 p = PixelPlace(i); tone[i] = Fbm(p, 0.055f, 33f) * 0.75f + Fbm(p, 0.21f, 71f) * 0.25f; }
            var round = new List<Vector4>(Shading);
            for (int team = 0; team < 2; team++)
            {
                for (int lane = 0; lane < MapLayout.LaneCount; lane++) for (int tier = 0; tier < 2; tier++) { Vec2 t = MapLayout.TowerPosition(team, lane, tier); round.Add(new Vector4(t.X, t.Y, 1.7f, 2.6f)); }
                Vec2 guardian = MapLayout.GuardianPosition(team), core = MapLayout.CorePosition(team);
                round.Add(new Vector4(guardian.X, guardian.Y, 2.1f, 3f)); round.Add(new Vector4(core.X, core.Y, 3.2f, 1.2f));
            }
            const float scale = 6f;
            Parallel.For(0, ground.Length, i =>
            {
                Vector2 p = PixelPlace(i);
                ground[i] = MapLayout.DistanceToEdge(ToMap(p)) > 0.9f ? -8f : MapLayout.HeightAt(ToMap(p));
                high[i] = ground[i] + MapLayout.WallTop(-WallDistance(p));
            });
            foreach (Vector4 thing in round)
            {
                int cx = (int)((thing.x + MapLayout.HalfWidth) * scale), cy = (int)((thing.y + MapLayout.HalfHeight) * scale), r = Mathf.CeilToInt(thing.z * scale);
                for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(MapHigh - 1, cy + r); y++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(MapWide - 1, cx + r); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                    if (d < 1f) high[y * MapWide + x] = Mathf.Max(high[y * MapWide + x], ground[y * MapWide + x] + thing.w * Mathf.Sqrt(1f - d * d * d));
                }
            }
            float[] steps = { 0.25f, 0.5f, 0.9f, 1.5f, 2.4f, 3.8f };
            var shade = new Color[MapWide * MapHigh];
            Parallel.For(0, MapHigh, y =>
            {
                for (int x = 0; x < MapWide; x++)
                {
                    int i = y * MapWide + x;
                    float sum = 0f;
                    for (int d = 0; d < 16; d++)
                    {
                        float a = (d + 0.5f) * Mathf.PI / 8f, cos = Mathf.Cos(a), sin = Mathf.Sin(a), steepest = 0f;
                        foreach (float step in steps)
                        {
                            int sx = Mathf.Clamp(x + Mathf.RoundToInt(cos * step * scale), 0, MapWide - 1), sy = Mathf.Clamp(y + Mathf.RoundToInt(sin * step * scale), 0, MapHigh - 1);
                            steepest = Mathf.Max(steepest, (high[sy * MapWide + sx] - ground[i]) / step);
                        }
                        // The sine of the horizon angle, squared: the share of the sky it hides.
                        sum += steepest * steepest / (1f + steepest * steepest);
                    }
                    float open = Mathf.Lerp(0.26f, 1f, Mathf.Pow(1f - sum / 16f, 1.25f)), damp = Mathf.InverseLerp(-0.30f, -0.66f, ground[i]);
                    Vector2 p = PixelPlace(i);
                    float under = Mathf.InverseLerp(9f, 13f, p.y) * Mathf.InverseLerp(6.5f, 9.5f, LaneDistance(p)) * Mathf.InverseLerp(13f, 17f, Vector2.Distance(p, V2(MapLayout.BossPosition)));
                    shade[i] = new Color(open, tone[i], damp, under);
                }
            });
            Write(ShadePath, shade);
        }

        /// <summary>How well short grass grows everywhere. Returns a question: does any grow inside this part of the map?</summary>
        static System.Func<Rect, bool> BakeMeadow()
        {
            var grows = new Color[MapWide * MapHigh];
            for (int i = 0; i < grows.Length; i++)
            {
                Vector2 p = PixelPlace(i);
                Color ground = _control[i];
                float bare = Mathf.Max(ground.g, Mathf.Max(ground.b, ground.a));
                float grass = Mathf.InverseLerp(0.62f, 0.22f, bare) * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(0.45f, 0.95f, ground.r));
                if (grass > 0f) grass *= Mathf.InverseLerp(-0.05f, -0.35f, Edge(p)) * Mathf.InverseLerp(-0.52f, -0.34f, MapLayout.HeightAt(ToMap(p)));
                if (grass > 0f)
                {
                    float slope = new Vector2(MapLayout.HeightAt(new Vec2(p.x + 0.3f, p.y)) - MapLayout.HeightAt(new Vec2(p.x - 0.3f, p.y)), MapLayout.HeightAt(new Vec2(p.x, p.y + 0.3f)) - MapLayout.HeightAt(new Vec2(p.x, p.y - 0.3f))).magnitude / 0.6f;
                    // Lush beside walls, thinner on open ground where drifts come and go.
                    grass *= Mathf.InverseLerp(0.9f, 0.6f, slope) * Mathf.Max(Mathf.InverseLerp(1.8f, 0.4f, WallDistance(p)), Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.36f, 0.6f, Fbm(p, 0.19f, 47f))));
                }
                grows[i] = new Color(Mathf.Clamp01(grass), 0f, 0f, 1f);
            }
            Write(MeadowPath, grows);
            return part =>
            {
                for (float x = part.xMin + 0.1f; x < part.xMax; x += 0.25f)
                    for (float y = part.yMin + 0.1f; y < part.yMax; y += 0.25f)
                    {
                        int column = Mathf.Clamp((int)((x + MapLayout.HalfWidth) / (2f * MapLayout.HalfWidth) * MapWide), 0, MapWide - 1), row = Mathf.Clamp((int)((y + MapLayout.HalfHeight) / (2f * MapLayout.HalfHeight) * MapHigh), 0, MapHigh - 1);
                        if (grows[row * MapWide + column].r > 0.06f) return true;
                    }
                return false;
            };
        }

        static void Write(string path, Color[] pixels)
        {
            var texture = new Texture2D(MapWide, MapHigh, TextureFormat.RGBA32, false, true);
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
        }
    }
}
