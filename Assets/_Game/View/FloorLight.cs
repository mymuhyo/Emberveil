using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>The ring of light around a tower or a Core. It empties as the building is hurt and goes out when it falls.</summary>
    public sealed class FloorLight : MonoBehaviour
    {
        [SerializeField] int team;
        [SerializeField] Vector2 place;

        static readonly int Full = Shader.PropertyToID("_Full"), Lit = Shader.PropertyToID("_Lit");
        MaterialPropertyBlock _block;
        Renderer _renderer;
        Unit _building;
        MatchSim _sim;
        float _full = 1f, _lit = 1f;

        public void Set(int side, Vector2 at) { team = side; place = at; }

        /// <summary>How it looks behind the menus, when no match runs.</summary>
        public void Rest() { _sim = null; Paint(1f, 1f); }

        /// <summary>Called every frame of a match.</summary>
        public void Show(MatchSim sim, float dt)
        {
            if (sim != _sim)
            {
                _sim = sim;
                _building = sim.Units.Find(u => u.IsStructure && u.Team == team && Vec2.Distance(u.Position, new Vec2(place.x, place.y)) < 0.5f);
                Paint(1f, 1f);
            }
            if (_building == null) return;
            float full = _building.Alive ? Mathf.Clamp01(_building.HpFraction) : 0f, lit = _building.Alive ? 1f : 0f;
            if (Mathf.Approximately(full, _full) && Mathf.Approximately(lit, _lit)) return;
            Paint(Mathf.MoveTowards(_full, full, dt * 0.5f), Mathf.MoveTowards(_lit, lit, dt * 0.8f));
        }

        void Paint(float full, float lit)
        {
            (_full, _lit) = (full, lit);
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            // Untouched rings keep the shared material, so they are drawn together.
            if (full >= 1f && lit >= 1f) { _renderer.SetPropertyBlock(null); return; }
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(Full, full);
            _block.SetFloat(Lit, lit);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
