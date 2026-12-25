using System.Collections.Generic;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Soft round shadows under units that cast no real one on the current graphics tier. One mesh, one draw call.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ContactShadows : MonoBehaviour
    {
        public MatchRunner Runner;

        Mesh _mesh;
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color32> _colors = new List<Color32>();
        readonly List<int> _triangles = new List<int>();

        void Awake()
        {
            _mesh = new Mesh { name = "Contact Shadows" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = Resources.Load<Material>("Materials/ContactShadow");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingOrder = -2;
        }

        void OnDestroy() => Destroy(_mesh);

        void LateUpdate()
        {
            _mesh.Clear();
            if (Runner.Sim == null || GraphicsTier.RealMinionShadows) return;
            _vertices.Clear(); _uv.Clear(); _colors.Clear(); _triangles.Clear();
            foreach (var view in Runner.Views)
            {
                if (!view.Shown || (GraphicsTier.RealShadows && view.Unit.Kind != Sim.UnitKind.Minion)) continue;
                float size = view.Unit.IsStructure ? view.Unit.Radius * 2.6f : 1.15f * view.Look.Scale;
                Vector3 at = view.Position;
                int i = _vertices.Count;
                for (int k = 0; k < 4; k++)
                {
                    float x = k < 2 ? -1f : 1f, z = k == 0 || k == 3 ? -1f : 1f;
                    _vertices.Add(new Vector3(at.x + x * size, GroundHeight.At(at.x + x * size, at.z + z * size) + 0.05f, at.z + z * size));
                    _uv.Add(new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f));
                    _colors.Add(new Color32(255, 255, 255, 255));
                }
                _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2); _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
            }
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uv);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        }
    }
}
