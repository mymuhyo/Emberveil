using UnityEngine;

namespace Emberveil
{
    /// <summary>One sky-bridge. Shifting bridges fold their planks down into the clouds and rise again.</summary>
    public sealed class BridgeView : MonoBehaviour
    {
        public int phase = -1;
        [SerializeField] Transform[] planks;
        Vector3[] _home;
        float _shown = 1f, _target = 1f;

        public void SetPlanks(Transform[] value) => planks = value;

        void Awake()
        {
            _home = new Vector3[planks.Length];
            for (int i = 0; i < planks.Length; i++) _home[i] = planks[i].localPosition;
        }

        public void SetPhase(int current, bool instant)
        {
            if (phase < 0) return;
            _target = phase == current ? 1f : 0f;
            if (instant) { _shown = _target; Pose(); }
        }

        void Update()
        {
            if (Mathf.Approximately(_shown, _target)) return;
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
                planks[i].localPosition = _home[i] + Vector3.down * ((1f - t) * 9f);
                planks[i].localRotation = Quaternion.Euler((1f - t) * 70f, 0f, (1f - t) * (i % 2 == 0 ? 50f : -50f));
                planks[i].gameObject.SetActive(t > 0.01f);
            }
        }
    }
}
