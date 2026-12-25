using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// The effect toolkit: a few shared particle systems that every effect emits into,
    /// so nothing is created or destroyed while a match runs.
    /// </summary>
    public sealed class Vfx : MonoBehaviour
    {
        ParticleSystem _dots, _sparks, _stars, _rings, _glows, _puffs, _shards, _slashes, _spins, _scorches, _spikes, _motes;

        void Awake()
        {
            _dots = Create("Dots", "GlowDot", 500, ParticleSystemRenderMode.Billboard, 0f, 2.5f, Curve(1f, 0f));
            _sparks = Create("Sparks", "GlowStreak", 400, ParticleSystemRenderMode.Stretch, 1.1f, 1.2f, Curve(1f, 0.2f));
            _stars = Create("Stars", "GlowStar", 120, ParticleSystemRenderMode.Billboard, 0f, 0f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            _rings = Create("Rings", "GlowRing", 80, ParticleSystemRenderMode.HorizontalBillboard, 0f, 0f, new AnimationCurve(new Keyframe(0f, 0.12f, 0f, 3.2f), new Keyframe(1f, 1f, 0.1f, 0f)));
            _glows = Create("Glows", "GlowDot", 80, ParticleSystemRenderMode.HorizontalBillboard, 0f, 0f, Curve(1f, 0.8f));
            _puffs = Create("Puffs", "Puff", 200, ParticleSystemRenderMode.Billboard, -0.03f, 2f, Curve(0.55f, 1.2f));
            _shards = Create("Shards", "Shard", 160, ParticleSystemRenderMode.Mesh, 1.6f, 0.6f, Curve(1f, 0.1f));
            _shards.GetComponent<ParticleSystemRenderer>().mesh = Resources.Load<Mesh>("Meshes/shard");
            _slashes = CreateFlat("Slashes", "GlowSlash", "slash", 60);
            _spins = CreateFlat("Spins", "GlowSlash", "spin", 30);
            _scorches = Create("Scorches", "Scorch", 24, ParticleSystemRenderMode.HorizontalBillboard, 0f, 0f, Curve(0.92f, 1f));
            SendAge(_scorches);
            _scorches.GetComponent<ParticleSystemRenderer>().sortingOrder = -1;
            // Spikes shoot up, stand, then sink away.
            _spikes = Create("Spikes", "Ice", 90, ParticleSystemRenderMode.Mesh, 0f, 0f, new AnimationCurve(new Keyframe(0f, 0f, 0f, 14f), new Keyframe(0.12f, 1.12f), new Keyframe(0.2f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)), false);
            _spikes.GetComponent<ParticleSystemRenderer>().mesh = Resources.Load<Mesh>("Meshes/spike");
            SendNormals(_shards);
            SendNormals(_spikes);
            _motes = Create("Motes", "GlowDot", 90, ParticleSystemRenderMode.Billboard, 0f, 0f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(0.6f, 0.5f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
        }

        /// <summary>A system of flat shapes lying in the world, whose shader animates them by age.</summary>
        ParticleSystem CreateFlat(string name, string material, string mesh, int max)
        {
            var ps = Create(name, material, max, ParticleSystemRenderMode.Mesh, 0f, 0f, Curve(0.88f, 1.08f), false);
            ps.GetComponent<ParticleSystemRenderer>().mesh = Resources.Load<Mesh>("Meshes/" + mesh);
            SendAge(ps);
            return ps;
        }

        /// <summary>Solid pieces are lit, so the shader needs their normals.</summary>
        static void SendNormals(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.enableGPUInstancing = false;
            r.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
        }

        static void SendAge(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.enableGPUInstancing = false;
            r.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent });
        }

        static AnimationCurve Curve(float a, float b) => AnimationCurve.EaseInOut(0f, a, 1f, b);

        ParticleSystem Create(string name, string material, int max, ParticleSystemRenderMode mode, float gravity, float drag, AnimationCurve size, bool tumble = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var over = ps.sizeOverLifetime; over.enabled = true; over.size = new ParticleSystem.MinMaxCurve(1f, size);
            var fade = ps.colorOverLifetime;
            fade.enabled = mode != ParticleSystemRenderMode.Mesh;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            if (drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 1000f;
                limit.drag = drag;
            }
            if (mode == ParticleSystemRenderMode.Mesh && tumble)
            {
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            r.sharedMaterial = Resources.Load<Material>("Materials/" + material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Mesh) r.alignment = ParticleSystemRenderSpace.World;
            r.lengthScale = 1.5f;
            r.velocityScale = 0.09f;
            r.maxParticleSize = 5f;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, Color color, float size, float life, bool spin = false)
        {
            var p = new ParticleSystem.EmitParams { position = position, velocity = velocity, startColor = color, startSize = size, startLifetime = life };
            if (spin) p.rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f);
            ps.Emit(p, 1);
        }

        public void Clear()
        {
            foreach (var ps in All) ps.Clear();
        }

        ParticleSystem[] All => new[] { _dots, _sparks, _stars, _rings, _glows, _puffs, _shards, _slashes, _spins, _scorches, _spikes, _motes };

        /// <summary>Draws one speck of every effect, so the graphics driver prepares them now instead of during the first fight.</summary>
        public void WarmUp(Vector3 at) { foreach (var ps in All) Emit(ps, at, Vector3.zero, Color.white.WithAlpha(0.02f), 0.02f, 0.3f); }

        // ---- Building blocks ---------------------------------------------------------------

        /// <summary>A ring that expands along the ground to the given radius.</summary>
        public void Ring(Vector3 at, float radius, Color color, float life = 0.45f) => Emit(_rings, Ground(at, 0.12f), Vector3.zero, color, radius * 2.15f, life);

        public void Glow(Vector3 at, float radius, Color color, float life = 0.4f)
        {
            Emit(_glows, Ground(at, 0.1f), Vector3.zero, color, radius * 2.4f, life);
            SkillLights.Flash(at + Vector3.up * 1.3f, radius * 1.5f + 1.8f, color, life * 1.5f);
        }

        public void Star(Vector3 at, float size, Color color, float life = 0.18f)
        {
            Emit(_stars, at, Vector3.zero, color, size, life);
            if (size >= 1.8f) SkillLights.Flash(at, 1.6f + size * 0.8f, color.WithAlpha(0.9f), life + 0.2f);
        }

        public void Dot(Vector3 at, Vector3 velocity, float size, Color color, float life) => Emit(_dots, at, velocity, color, size, life);

        public void Burst(Vector3 at, int count, float speed, float size, Color color, float life = 0.5f, float lift = 0.4f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 v = Random.onUnitSphere;
                v.y = Mathf.Abs(v.y) * 0.7f + lift;
                Emit(_dots, at + v * 0.15f, v * (speed * Random.Range(0.5f, 1.2f)), color, size * Random.Range(0.6f, 1.2f), life * Random.Range(0.6f, 1.1f));
            }
        }

        public void Sparks(Vector3 at, int count, float speed, Color color, float size = 0.16f, float life = 0.35f, Vector3 bias = default)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 v = (Random.onUnitSphere + bias).normalized;
                v.y = Mathf.Abs(v.y) + 0.15f;
                Emit(_sparks, at, v * (speed * Random.Range(0.6f, 1.3f)), color, size, life * Random.Range(0.6f, 1.2f));
            }
        }

        public void Shards(Vector3 at, int count, float speed, float size, Color color, float life = 0.8f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 side = Random.insideUnitCircle * speed;
                Emit(_shards, at, new Vector3(side.x, Random.Range(0.8f, 1.5f) * speed, side.y), color, size * Random.Range(0.5f, 1.2f), life * Random.Range(0.7f, 1.2f), true);
            }
        }

        public void Dust(Vector3 at, int count, float spread, float size = 0.9f, float alpha = 0.4f)
        {
            Color color = new Color(0.93f, 0.84f, 0.76f, alpha);
            for (int i = 0; i < count; i++)
            {
                Vector2 side = Random.insideUnitCircle.normalized * (spread * Random.Range(0.6f, 1.2f));
                Emit(_puffs, Ground(at, 0.25f) + new Vector3(side.x, 0f, side.y) * 0.25f, new Vector3(side.x, 0.5f, side.y) * 2f, color, size * Random.Range(0.7f, 1.3f), Random.Range(0.35f, 0.65f));
            }
        }

        /// <summary>Dark coloured smoke that hangs for a moment.</summary>
        public void Smoke(Vector3 at, int count, float spread, Color color)
        {
            for (int i = 0; i < count; i++)
                Emit(_puffs, at + Random.insideUnitSphere * (spread * 0.4f), Random.insideUnitSphere * spread * 1.6f, color, Random.Range(0.9f, 1.6f), Random.Range(0.4f, 0.8f));
        }

        /// <summary>A rising column of light, for arrivals, level-ups and recalls.</summary>
        public void Column(Vector3 at, float radius, float height, int count, Color color, float life = 0.7f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Emit(_sparks, at + new Vector3(Mathf.Cos(a) * radius, Random.value * 0.4f, Mathf.Sin(a) * radius), Vector3.up * (height * Random.Range(1.4f, 2.6f)), color, 0.18f, life * Random.Range(0.6f, 1f));
            }
        }

        static void EmitFlat(ParticleSystem ps, Vector3 at, float yaw, float pitch, float roll, float radius, Color color, float life)
        {
            var p = new ParticleSystem.EmitParams { position = at, startColor = color, startSize = radius, startLifetime = life, rotation3D = new Vector3(pitch, yaw, roll) };
            ps.Emit(p, 1);
        }

        static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        /// <summary>One sweep of a blade in front of the attacker. Roll tilts it; a negative radius sweeps the other way.</summary>
        public void Slash(Vector3 at, Vector3 forward, float radius, Color color, float roll = 0f, float life = 0.26f) =>
            EmitFlat(_slashes, at, Yaw(forward), 0f, roll, radius, color, life);

        /// <summary>A sweep all the way around.</summary>
        public void Spin(Vector3 at, float startYaw, float radius, Color color, float life = 0.35f) => EmitFlat(_spins, at, startYaw, 0f, 0f, radius, color, life);

        /// <summary>Burnt, cracked ground that glows and cools.</summary>
        public void Scorch(Vector3 at, float radius, Color color, float life = 1.6f) => Emit(_scorches, Ground(at, 0.045f), Vector3.zero, color, radius * 2.2f, life);

        /// <summary>Spikes that burst from the ground, taller toward the middle and leaning outward.</summary>
        public void Spikes(Vector3 at, float radius, int count, Color color, float life = 0.9f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.399963f, r = Mathf.Sqrt((i + 0.5f) / count);
                var p = new ParticleSystem.EmitParams
                {
                    position = Ground(at, -0.05f) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r * radius * 0.92f), startColor = color,
                    startSize = Mathf.Lerp(1.9f, 0.9f, r) * Random.Range(0.8f, 1.2f), startLifetime = life * Random.Range(0.8f, 1.1f),
                    rotation3D = new Vector3(Mathf.Sin(a) * r * 26f, Random.value * 360f, -Mathf.Cos(a) * r * 26f),
                };
                _spikes.Emit(p, 1);
            }
        }

        /// <summary>A fast streak falling onto a point from high above.</summary>
        public void Meteor(Vector3 land, float size, Color color, float life)
        {
            Vector3 from = new Vector3(-2.2f, 9f, 1.4f);
            Emit(_sparks, land + from, -from / life, color, size, life);
            Emit(_dots, land + from, -from / life, color, size * 1.7f, life * 1.1f);
        }

        /// <summary>An ember drifting in the air.</summary>
        public void Mote(Vector3 at, Color color) => Emit(_motes, at, new Vector3(Random.Range(-0.5f, 0.1f), Random.Range(0.25f, 0.6f), Random.Range(-0.2f, 0.2f)), color, Random.Range(0.14f, 0.26f), Random.Range(3.5f, 6f));

        /// <summary>Curved slash made of sparks along an arc in front of the attacker.</summary>
        public void Arc(Vector3 at, Vector3 forward, float radius, float degrees, int count, Color color, float size = 0.3f, float life = 0.25f)
        {
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (count - 1f);
                Vector3 d = Quaternion.Euler(0f, (t - 0.5f) * degrees, 0f) * forward;
                Vector3 along = Quaternion.Euler(0f, 90f, 0f) * d;
                Emit(_sparks, at + d * radius, along * 5f + d * 1.5f + Vector3.up * 0.6f, color, size, life * (0.6f + 0.5f * t));
            }
        }

        static Vector3 Ground(Vector3 p, float above) => new Vector3(p.x, GroundHeight.At(p.x, p.z) + above, p.z);
    }
}
