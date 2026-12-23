using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// The effect toolkit: a few shared particle systems that every effect emits into,
    /// so nothing is created or destroyed while a match runs.
    /// </summary>
    public sealed class Vfx : MonoBehaviour
    {
        ParticleSystem _dots, _sparks, _stars, _rings, _glows, _puffs, _shards;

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
        }

        static AnimationCurve Curve(float a, float b) => AnimationCurve.EaseInOut(0f, a, 1f, b);

        ParticleSystem Create(string name, string material, int max, ParticleSystemRenderMode mode, float gravity, float drag, AnimationCurve size)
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
            if (mode == ParticleSystemRenderMode.Mesh)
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
            foreach (var ps in new[] { _dots, _sparks, _stars, _rings, _glows, _puffs, _shards }) ps.Clear();
        }

        // ---- Building blocks ---------------------------------------------------------------

        /// <summary>A ring that expands along the ground to the given radius.</summary>
        public void Ring(Vector3 at, float radius, Color color, float life = 0.45f) => Emit(_rings, Ground(at, 0.12f), Vector3.zero, color, radius * 2.15f, life);

        public void Glow(Vector3 at, float radius, Color color, float life = 0.4f) => Emit(_glows, Ground(at, 0.1f), Vector3.zero, color, radius * 2.4f, life);

        public void Star(Vector3 at, float size, Color color, float life = 0.18f) => Emit(_stars, at, Vector3.zero, color, size, life);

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

        /// <summary>A rising column of light, for arrivals, level-ups and recalls.</summary>
        public void Column(Vector3 at, float radius, float height, int count, Color color, float life = 0.7f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Emit(_sparks, at + new Vector3(Mathf.Cos(a) * radius, Random.value * 0.4f, Mathf.Sin(a) * radius), Vector3.up * (height * Random.Range(1.4f, 2.6f)), color, 0.18f, life * Random.Range(0.6f, 1f));
            }
        }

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

        static Vector3 Ground(Vector3 p, float y) => new Vector3(p.x, y, p.z);
    }
}
