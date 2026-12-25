using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Follows the hero from a fixed angle, leans toward where they aim, and shakes on impacts.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        const float Pitch = 53f, View = 38f;

        public Camera Camera { get; private set; }
        public Transform Target;
        /// <summary>Extra ground offset, for looking along a skill shot or around the map while defeated.</summary>
        public Vector3 Lead;
        public float Distance = 28f;
        public bool ShakeEnabled = true;

        public Vector3 Focus => _focus + _lead;

        Vector3 _focus, _lead, _posePosition, _poseTarget;
        float _poseView;
        bool _posed;
        float _trauma;

        void Awake() => Camera = GetComponent<Camera>();

        /// <summary>Places the camera freely, for menus and the end of a match.</summary>
        public void Pose(Vector3 position, Vector3 lookAt, float view, bool cut = false)
        {
            _posed = true;
            _posePosition = position;
            _poseTarget = lookAt;
            _poseView = view;
            if (!cut) return;
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(lookAt - position);
            Camera.fieldOfView = view;
        }

        public void Release() { _posed = false; Camera.fieldOfView = View; }

        public void Snap(Vector3 focus) { _focus = focus; _lead = Lead = Vector3.zero; _trauma = 0f; }

        public void Shake(float amount) { if (ShakeEnabled) _trauma = Mathf.Min(1f, _trauma + amount); }

        /// <summary>Shake that fades with distance from what the camera is looking at.</summary>
        public void ShakeAt(Vector3 point, float amount) => Shake(amount * Mathf.InverseLerp(24f, 6f, Vector3.Distance(point, _focus)));

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (_posed)
            {
                float ease = 1f - Mathf.Exp(-3.5f * dt);
                transform.position = Vector3.Lerp(transform.position, _posePosition, ease);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_poseTarget - _posePosition), ease);
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, _poseView, ease);
                return;
            }
            if (Target != null) _focus = Vector3.Lerp(_focus, new Vector3(Target.position.x, GroundHeight.At(Target.position.x, Target.position.z), Target.position.z), 1f - Mathf.Exp(-14f * dt));
            _lead = Vector3.Lerp(_lead, Lead, 1f - Mathf.Exp(-6f * dt));
            _trauma = Mathf.Max(0f, _trauma - dt * 1.9f);

            Quaternion rotation = Quaternion.Euler(Pitch, 0f, 0f);
            float shake = _trauma * _trauma, t = Time.unscaledTime * 24f;
            Vector3 jitter = new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(2f, t) - 0.5f, 0f) * (shake * 1.5f);
            Vector3 focus = _focus + _lead;
            focus.x = Mathf.Clamp(focus.x, -MapLayout.HalfWidth + 8f, MapLayout.HalfWidth - 8f);
            focus.z = Mathf.Clamp(focus.z, -MapLayout.HalfHeight + 8f, MapLayout.HalfHeight - 6f);
            transform.SetPositionAndRotation(focus + rotation * (Vector3.back * Distance + jitter), rotation * Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, 9f) - 0.5f) * shake * 3f));
        }
    }
}
