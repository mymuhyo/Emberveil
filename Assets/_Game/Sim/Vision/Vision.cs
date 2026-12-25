namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        /// <summary>At night heroes see less far, so watch stones and lanes are worth more.</summary>
        internal float SightRange(Unit u) => u.IsHero ? (Nav.Phase == 0 ? 13f : 11f) : u.IsStructure ? 11f : 9f;

        void UpdateVision()
        {
            foreach (var u in Units) u.Brush = u.IsHero && u.Alive ? MapLayout.BrushAt(u.Position) : -1;

            foreach (var target in Units)
                for (int team = 0; team < 2; team++)
                    target.VisibleTo[team] = target.Alive && (target.Team == team || target.IsStructure || IsSeenBy(target, team));
        }

        // Attacking or casting gives a unit away to everyone in range, even from brush, behind a wall or up a hill.
        bool IsSeenBy(Unit target, int team) => Sees(team, target.Position, target.Brush, target.RevealedUntil > Time);

        /// <summary>Whether a team would see someone at a place. Brush is the tall grass they stand in, or -1.</summary>
        public bool Sees(int team, Vec2 place, int brush, bool revealed)
        {
            foreach (var viewer in Units)
            {
                if (viewer.Team != team || !viewer.Alive) continue;
                float sight = SightRange(viewer);
                if (Vec2.SqrDistance(viewer.Position, place) > sight * sight) continue;
                if (revealed) return true;
                if (brush >= 0 && viewer.Brush != brush) continue;
                if (MapGrid.HasSight(viewer.Position, place, Nav.Phase)) return true;
            }
            foreach (var stone in Spots)
            {
                if (stone.Owner != team || Vec2.SqrDistance(stone.Position, place) > StoneSight * StoneSight) continue;
                if (revealed || (brush < 0 && MapGrid.HasSight(stone.Position, place, Nav.Phase))) return true;
            }
            return false;
        }

        /// <summary>True while a unit in brush is out of the other team's sight.</summary>
        public bool IsHidden(Unit u) => u.Alive && u.Brush >= 0 && !u.VisibleTo[1 - u.Team];

        void Reveal(Unit u) => u.RevealedUntil = Time + 1.2f;
    }
}
