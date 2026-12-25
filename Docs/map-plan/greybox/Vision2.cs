namespace Emberveil.Sim { public sealed partial class MatchSim {
  static readonly bool Lines=System.Environment.GetEnvironmentVariable("SIGHT")!="0"; const int VW=176,VH=112; static readonly sbyte[] Lvl=new sbyte[VW*VH]; static readonly bool[] Opaque=new bool[VW*VH];
  static MatchSim(){ for(int i=0;i<Lvl.Length;i++){ var p=new Vec2(i%VW+0.5f-88f,i/VW+0.5f-56f); Lvl[i]=(sbyte)MapLayout.Level(p); Opaque[i]=MapLayout.Kind(p,0)==2&&MapLayout.Kind(p,1)==2; } }
  static int Cell(float x,float y){ int a=(int)(x+88f),b=(int)(y+56f); return a<0||b<0||a>=VW||b>=VH?-1:b*VW+a; }
  // A line of sight stops at walls and at ground higher than the viewer, so high ground sees down and low ground cannot see up.
  public static bool Sees(Vec2 a,Vec2 b){ int s=Cell(a.X,a.Y); int lv=s<0?0:Lvl[s]; float d=Vec2.Distance(a,b); int n=(int)(d/0.7f)+1; for(int i=1;i<=n;i++){ float t=i/(float)n; int c=Cell(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t); if(c<0) continue; if(Lvl[c]>lv||(Opaque[c]&&i<n)) return false; } return true; }
  static float SightRange(Unit u)=>u.IsHero?13f:u.IsStructure?11f:9f;
  void UpdateVision(){ foreach(var u in Units) u.Brush=u.IsHero&&u.Alive?MapLayout.BrushAt(u.Position):-1; foreach(var target in Units) for(int team=0;team<2;team++) target.VisibleTo[team]=target.Alive&&(target.Team==team||target.IsStructure||IsSeenBy(target,team)); }
  bool IsSeenBy(Unit target,int team){ bool bare=target.RevealedUntil>Time, hidden=target.Brush>=0&&!bare; foreach(var v in Units){ if(v.Team!=team||!v.Alive) continue; float s=SightRange(v); if(Vec2.SqrDistance(v.Position,target.Position)>s*s) continue; if(hidden&&v.Brush!=target.Brush) continue; if(!Lines||bare||Sees(v.Position,target.Position)) return true; } return false; }
  public bool IsHidden(Unit u)=>u.Alive&&u.Brush>=0&&!u.VisibleTo[1-u.Team];
  void Reveal(Unit u)=>u.RevealedUntil=Time+1.2f; } }
