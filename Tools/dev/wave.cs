var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); int n=0; while(g.Runner.Sim.Nav.Phase==0 && n++<9000) g.Runner.Sim.Step();
g.Runner.FastForward(0.1f); g.Runner.Player.Position=new Emberveil.Sim.Vec2(-8f,2f); g.Runner.Player.Hp=g.Runner.Player.Stats.Health; UnityEngine.Time.timeScale=0.15f;
var w=UnityEngine.Object.FindAnyObjectByType<Emberveil.WorldLook>(); w.SetPhase(0,true); w.SetPhase(1,false); return g.Runner.Sim.Time;
