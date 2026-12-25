using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// Small flocks that sit on open ground. They fly up when a fight the player can see starts near them, or when someone the
    /// player can see walks into them, and come back when it is calm. They never react to anyone hidden.
    /// </summary>
    public sealed class Birds : MonoBehaviour
    {
        struct Bird
        {
            public Vector3 Seat, From, Way;
            public float Yaw, Look, Wait, Size, Beat, Tone;
        }

        enum Mood { Sitting, Leaving, Away, Returning }

        [SerializeField] Vector3[] seats;
        [SerializeField] int flockSize = 5;
        [SerializeField] Mesh mesh;
        [SerializeField] Material material;

        const float LeaveTime = 4.2f, ReturnTime = 3.4f;
        static Birds _instance;
        static readonly int Pose = Shader.PropertyToID("_Pose");

        Bird[] _birds;
        Mood[] _moods;
        float[] _times;
        Vector3[] _middles;
        Matrix4x4[] _places;
        Vector4[] _poses;
        MaterialPropertyBlock _block;

        public void Set(Vector3[] places, int perFlock, Mesh shape, Material look) => (seats, flockSize, mesh, material) = (places, perFlock, shape, look);

        void OnEnable()
        {
            _instance = this;
            int flocks = seats.Length / flockSize;
            _birds = new Bird[seats.Length];
            (_moods, _times, _middles) = (new Mood[flocks], new float[flocks], new Vector3[flocks]);
            (_places, _poses, _block) = (new Matrix4x4[seats.Length], new Vector4[seats.Length], new MaterialPropertyBlock());
            for (int i = 0; i < _birds.Length; i++)
            {
                _birds[i] = new Bird { Seat = seats[i], Yaw = Random.value * 360f, Size = Random.Range(1.25f, 1.6f), Beat = Random.Range(17f, 22f), Tone = Random.Range(1f, 1.35f), Look = Random.value * 10f };
                _middles[i / flockSize] += seats[i] / flockSize;
            }
        }

        void OnDisable() { if (_instance == this) _instance = null; }

        /// <summary>Frightens every flock within reach of a place.</summary>
        public static void Startle(Vector3 at, float reach)
        {
            if (_instance == null) return;
            for (int i = 0; i < _instance._moods.Length; i++)
            {
                if (_instance._moods[i] == Mood.Away) { if ((_instance._middles[i] - at).sqrMagnitude < 144f) _instance._times[i] = Mathf.Max(_instance._times[i], 6f); continue; }
                if (_instance._moods[i] != Mood.Sitting) continue;
                Vector3 away = _instance._middles[i] - at;
                away.y = 0f;
                if (away.sqrMagnitude < reach * reach) _instance.Leave(i, away.sqrMagnitude > 0.1f ? away.normalized : Vector3.forward);
            }
        }

        void Leave(int flock, Vector3 away)
        {
            _moods[flock] = Mood.Leaving;
            _times[flock] = 0f;
            // Never straight at the camera, which looks from the south.
            if (away.z < 0f) away.z *= 0.3f;
            for (int i = flock * flockSize; i < (flock + 1) * flockSize; i++)
            {
                _birds[i].Way = Quaternion.Euler(0f, Random.Range(-38f, 38f), 0f) * away.normalized;
                _birds[i].Wait = Random.value * 0.32f;
            }
            Sfx.At("birds", _middles[flock], 0.8f);
        }

        void Update()
        {
            int shown = 0;
            for (int flock = 0; flock < _moods.Length; flock++)
            {
                Mood mood = _moods[flock];
                _times[flock] += mood == Mood.Away ? -Time.deltaTime : Time.deltaTime;
                if (mood == Mood.Leaving && _times[flock] > LeaveTime + 0.4f) { _moods[flock] = Mood.Away; _times[flock] = Random.Range(22f, 40f); }
                else if (mood == Mood.Away && _times[flock] <= 0f) Return(flock);
                else if (mood == Mood.Returning && _times[flock] > ReturnTime + 0.6f) _moods[flock] = Mood.Sitting;
                if (mood == Mood.Away || (mood == Mood.Sitting && (_middles[flock] - Sfx.Listener).sqrMagnitude > 1300f)) continue;
                for (int i = flock * flockSize; i < (flock + 1) * flockSize; i++)
                {
                    Vector3 at; Quaternion turn; Vector4 pose;
                    if (mood == Mood.Leaving) Rise(ref _birds[i], _times[flock], out at, out turn, out pose);
                    else if (mood == Mood.Returning) Land(ref _birds[i], _times[flock], out at, out turn, out pose);
                    else Sit(ref _birds[i], out at, out turn, out pose);
                    _places[shown] = Matrix4x4.TRS(at, turn, Vector3.one * _birds[i].Size);
                    _poses[shown++] = pose;
                }
            }
            if (shown == 0) return;
            _block.SetVectorArray(Pose, _poses);
            var look = new RenderParams(material) { matProps = _block, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(Vector3.zero, new Vector3(260f, 60f, 200f)) };
            Graphics.RenderMeshInstanced(look, mesh, 0, _places, shown);
        }

        void Return(int flock)
        {
            _moods[flock] = Mood.Returning;
            _times[flock] = 0f;
            Vector3 from = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * Vector3.forward;
            for (int i = flock * flockSize; i < (flock + 1) * flockSize; i++)
            {
                _birds[i].From = _birds[i].Seat + Quaternion.Euler(0f, Random.Range(-12f, 12f), 0f) * from * 26f + Vector3.up * Random.Range(10f, 13f);
                _birds[i].Wait = Random.value * 0.6f;
            }
        }

        static void Sit(ref Bird bird, out Vector3 at, out Quaternion turn, out Vector4 pose)
        {
            // Mostly still, sometimes pecking at the ground, sometimes a small hop to face another way.
            float beat = Time.time + bird.Look, round = Mathf.Floor(beat / 2.3f), part = beat / 2.3f - round, draw = Mathf.Repeat(Mathf.Sin(round * 12.9898f + bird.Look) * 43758.547f, 1f);
            float peck = draw < 0.45f ? Mathf.Abs(Mathf.Sin(part * Mathf.PI * 3f)) * 38f * Mathf.Sin(part * Mathf.PI) : 0f, hop = draw > 0.78f ? Mathf.Sin(Mathf.Clamp01(part * 4f) * Mathf.PI) * 0.12f : 0f;
            if (hop > 0f) bird.Yaw += Time.deltaTime * 160f * (draw > 0.89f ? 1f : -1f);
            at = bird.Seat + Vector3.up * (0.13f + hop);
            turn = Quaternion.Euler(peck, bird.Yaw, 0f);
            pose = new Vector4(0f, 1f, bird.Tone, 0f);
        }

        static void Rise(ref Bird bird, float time, out Vector3 at, out Quaternion turn, out Vector4 pose)
        {
            float t = time - bird.Wait;
            if (t <= 0f) { Sit(ref bird, out at, out turn, out pose); return; }
            // A jump, then a steep climb that flattens into a fast line away over the trees.
            float along = 1.6f * t + 2.1f * t * t, up = 9.5f * (1f - Mathf.Exp(-t * 0.95f));
            Vector3 sway = Vector3.Cross(Vector3.up, bird.Way) * (Mathf.Sin(t * 2.1f + bird.Look) * 0.7f * Mathf.Min(1f, t));
            at = bird.Seat + bird.Way * along + Vector3.up * (0.13f + up) + sway;
            turn = Quaternion.LookRotation(bird.Way + Vector3.up * (0.9f * Mathf.Exp(-t * 0.95f)), Vector3.up) * Quaternion.Euler(0f, 0f, -Mathf.Cos(t * 2.1f + bird.Look) * 22f);
            // After a while they glide between a few strokes.
            float glide = t > 1.4f && Mathf.Repeat(t + bird.Look, 1.5f) > 0.9f ? 0.25f : 1f;
            pose = new Vector4(Mathf.Lerp(0.18f, 0.15f + Mathf.Sin(t * bird.Beat) * 0.95f, glide), Mathf.Clamp01(1f - t * 9f), bird.Tone, 0f);
        }

        static void Land(ref Bird bird, float time, out Vector3 at, out Quaternion turn, out Vector4 pose)
        {
            float t = Mathf.Clamp01((time - bird.Wait) / ReturnTime), ease = 1f - (1f - t) * (1f - t);
            Vector3 seat = bird.Seat + Vector3.up * 0.13f, flat = seat - bird.From;
            flat.y = 0f;
            at = Vector3.Lerp(bird.From, seat, ease);
            at.y = Mathf.Lerp(bird.From.y, seat.y, Mathf.SmoothStep(0f, 1f, t * 1.02f));
            bird.Yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            // The last metre is braked with raised wings.
            float brake = Mathf.InverseLerp(0.72f, 0.97f, t);
            turn = Quaternion.Euler(Mathf.Lerp(14f, -34f, brake) * (1f - Mathf.InverseLerp(0.97f, 1f, t)), bird.Yaw, 0f);
            pose = new Vector4(Mathf.Lerp(0.2f + Mathf.Sin(time * 9f + bird.Look) * 0.25f, 0.5f + Mathf.Sin(time * bird.Beat) * 0.7f, brake), Mathf.InverseLerp(0.985f, 1f, t), bird.Tone, 0f);
        }
    }
}
