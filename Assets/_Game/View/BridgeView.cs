using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// A bridge or a gate that follows the tide. Bridges fold their planks down into the clouds and rise again;
    /// a gate is the reverse: its slabs stand until its own tide, then sink into the ground.
    /// </summary>
    public sealed class BridgeView : MonoBehaviour
    {
        public int phase = -1;
        public bool gate;
        [SerializeField] Transform[] planks;
        Vector3[] _home;
        Quaternion[] _turn;
        float _shown = 1f, _target = 1f;

        public void SetPlanks(Transform[] value) => planks = value;

        void Awake()
        {
            _home = new Vector3[planks.Length];
            _turn = new Quaternion[planks.Length];
            for (int i = 0; i < planks.Length; i++) { _home[i] = planks[i].localPosition; _turn[i] = planks[i].localRotation; }
        }

        public void SetPhase(int current, bool instant)
        {
            if (phase < 0) return;
            _target = phase == current != gate ? 1f : 0f;
            if (instant) { _shown = _target; Pose(); }
        }

        void Update()
        {
            if (Mathf.Approximately(_shown, _target))
            {
                // Standing bridges ride on the air a little, each row in its own time.
                if (!gate && _shown > 0.99f) for (int i = 0; i < planks.Length; i++) planks[i].localPosition = _home[i] + Vector3.up * (0.035f * Mathf.Sin(Time.time * 1.3f + i * 1.9f));
                return;
            }
            _shown = Mathf.MoveTowards(_shown, _target, Time.deltaTime / 1.6f);
            Pose();
        }

        void Pose()
        {
            for (int i = 0; i < planks.Length; i++)
            {
                // Planks travel one after another from both ends toward the middle.
                float order = 1f - Mathf.Abs(i / (float)Mathf.Max(1, planks.Length - 1) * 2f - 1f);
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_shown * 2f - order));
                planks[i].localPosition = _home[i] + Vector3.down * ((1f - t) * (gate ? 2.2f : 9f));
                if (!gate) planks[i].localRotation = _turn[i] * Quaternion.Euler((1f - t) * 70f, 0f, (1f - t) * (i % 2 == 0 ? 50f : -50f));
                planks[i].gameObject.SetActive(t > 0.01f);
            }
        }
    }
}
