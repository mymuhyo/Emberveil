// Play Mode: WHAT falls while the camera watches. Slow motion.
var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); var s=g.Runner.Sim; Emberveil.Sim.Unit u=null;
foreach (var x in s.Units) if (x.Kind==Emberveil.Sim.UnitKind.WHAT && x.Position.X<0f && x.Alive) u=x;
g.Runner.Player.Position=u.Position+new Emberveil.Sim.Vec2(3f,-7f); g.Runner.Player.Hp=g.Runner.Player.Stats.Health; UnityEngine.Time.timeScale=SPEEDf;
if (KILL) typeof(Emberveil.Sim.MatchSim).GetMethod("Kill",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(s,new object[]{u,s.Heroes[5]}); else u.Hp=u.Stats.Health*0.2f;
return u.Kind+" "+u.Position.X+" "+u.Position.Y+" "+u.Alive;
