using System; using System.Collections.Generic; using System.Globalization; using System.IO;
namespace Emberveil.Sim {
  public struct Capsule { public Vec2 A,B; public float Radius; public Capsule(Vec2 a,Vec2 b,float r){A=a;B=b;Radius=r;} public bool Contains(Vec2 p)=>Vec2.DistanceToSegment(p,A,B)<=Radius; }
  public struct Disc { public Vec2 Center; public float Radius; public Disc(Vec2 c,float r){Center=c;Radius=r;} public bool Contains(Vec2 p)=>Vec2.SqrDistance(p,Center)<=Radius*Radius; }
  // The layout is plain data: one shape per line, Dawn's half only, mirrored across x = 0.
  public static class MapLayout {
    public const float HalfWidth=88f, HalfHeight=56f, LaneHalfWidth=5.5f, BaseRadius=15.5f; public const int LaneCount=3, North=0, Middle=1, South=2;
    static readonly Vec2[][] Lanes; public static readonly Disc[] Brush; public static readonly Vec2[] Camps; public static Vec2 BossPosition, ShrinePosition;
    static readonly List<Capsule> Walls=new(), Low=new(), High=new(), Pads=new(), Chasms=new(), ChasmIn=new(), Ledges=new(); static readonly List<(Capsule Span,int Phase)> Bridges=new(); static readonly Dictionary<string,Vec2> Spots=new(); public static readonly List<(string Kind,string Name,Vec2 At)> Marks=new();
    static Vec2 V(float x,float y)=>new(x,y); static Vec2 F(Vec2 p)=>new(-p.X,p.Y);
    static MapLayout(){
      var lanes=new Vec2[3][]; var brush=new List<Disc>(); var camps=new List<Vec2>(); var far=new List<Vec2>();
      foreach(var raw in File.ReadAllLines(Environment.GetEnvironmentVariable("LAYOUT"))){ var line=raw.Split('#')[0].Trim(); if(line=="") continue; var t=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries); float N(int i)=>float.Parse(t[i],CultureInfo.InvariantCulture); Vec2 P(int i)=>V(N(i),N(i+1));
        void Both(List<Capsule> l,Vec2 a,Vec2 b,float r){ l.Add(new Capsule(a,b,r)); if(a.X!=0||b.X!=0) l.Add(new Capsule(F(a),F(b),r)); }
        switch(t[0]){
          case "lane": { int k=(int)N(1); var half=new List<Vec2>(); for(int i=2;i<t.Length;i+=2) half.Add(P(i)); var full=new List<Vec2>(half); for(int i=half.Count-2;i>=0;i--) full.Add(F(half[i])); lanes[k]=full.ToArray(); break; }
          case "wall": Both(Walls,P(1),P(3),N(5)); break; case "low": Both(Low,P(1),P(3),N(5)); break; case "high": Both(High,P(1),P(3),N(5)); break; case "pad": Both(Pads,P(1),P(3),N(5)); break;
          case "arc": { var c=P(1); float r=N(3),w=N(6); int n=Math.Max(2,(int)(Math.Abs(N(5)-N(4))/12)); Vec2 Q(float d)=>V(c.X+r*MathF.Cos(d*MathF.PI/180),c.Y+r*MathF.Sin(d*MathF.PI/180)); for(int i=0;i<n;i++) Both(Ledges,Q(N(4)+(N(5)-N(4))*i/n),Q(N(4)+(N(5)-N(4))*(i+1)/n),w); break; }
          case "chasm": Both(Chasms,P(1),P(3),N(5)); break; case "island": Both(ChasmIn,P(1),P(3),N(5)); break;
          case "bridge": { var c=new Capsule(P(1),P(3),N(5)); int ph=(int)N(6); Bridges.Add((c,ph)); if(c.A.X!=0||c.B.X!=0) Bridges.Add((new Capsule(F(c.A),F(c.B),c.Radius),ph)); break; }
          case "brush": brush.Add(new Disc(P(1),N(3))); if(N(1)!=0) brush.Add(new Disc(F(P(1)),N(3))); break;
          case "camp": camps.Add(P(1)); far.Add(F(P(1))); break;
          case "spot": Spots[t[1]]=P(2); break;
          case "mark": Marks.Add((t[1],t[2],P(3))); break; } }
      Lanes=lanes; Brush=brush.ToArray(); camps.AddRange(far); Camps=camps.ToArray(); BossPosition=Spots["boss"]; ShrinePosition=Spots["shrine"]; }
    static bool In(List<Capsule> l,Vec2 p){ foreach(var c in l) if(c.Contains(p)) return true; return false; }
    public static Vec2 Mirror(Vec2 p,int team)=>team==0?p:F(p);
    public static Vec2 SpawnPoint(int t)=>Mirror(Spots["spawn"],t); public static Vec2 CorePosition(int t)=>Mirror(Spots["core"],t); public static Vec2 GuardianPosition(int t)=>Mirror(Spots["guardian"],t);
    public static Vec2 TowerPosition(int team,int lane,int tier)=>Mirror(Spots["tower"+lane+tier],team);
    public static Vec2[] LanePath(int team,int lane){ var p=(Vec2[])Lanes[lane].Clone(); if(team==1) Array.Reverse(p); return p; }
    public static float DistanceToLane(Vec2 p,int lane){ float b=float.MaxValue; var q=Lanes[lane]; for(int i=0;i+1<q.Length;i++) b=Math.Min(b,Vec2.DistanceToSegment(p,q[i],q[i+1])); return b; }
    static bool Inside(Vec2 p){ bool c=false; var poly=new List<Vec2>(Lanes[0]); for(int i=Lanes[2].Length-2;i>0;i--) poly.Add(Lanes[2][i]); for(int i=0,j=poly.Count-1;i<poly.Count;j=i++){ var a=poly[i]; var b=poly[j]; if((a.Y>p.Y)!=(b.Y>p.Y)&&p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X) c=!c; } return c; }
    public static bool OnLane(Vec2 p)=>DistanceToLane(p,0)<=LaneHalfWidth||DistanceToLane(p,1)<=LaneHalfWidth||DistanceToLane(p,2)<=LaneHalfWidth;
    public static bool InBase(Vec2 p){ for(int t=0;t<2;t++) if(new Disc(Mirror(Spots["base"],t),BaseRadius).Contains(p)) return true; return false; }
    public static bool IsChasm(Vec2 p)=>In(Chasms,p)&&!In(ChasmIn,p);
    // 0 void, 1 ground, 2 wall, 3 chasm, 4 ledge
    public static int Kind(Vec2 p,int phase){ bool core=InBase(p)||OnLane(p); foreach(var b in Bridges) if((b.Phase<0||b.Phase==phase)&&b.Span.Contains(p)) return 1; if(core) return 1; if(!Inside(p)&&!In(Pads,p)) return 0; if(In(Walls,p)) return 2; if(In(Ledges,p)) return 4; if(IsChasm(p)) return 3; return 1; }
    public static bool IsGround(Vec2 p,int phase)=>Kind(p,phase)==1;
    public static int Level(Vec2 p)=>In(High,p)?1:In(Low,p)&&!OnLane(p)?-1:0;
    public static int BridgeAt(Vec2 p){ foreach(var b in Bridges) if(b.Span.Contains(p)) return b.Phase+1; return -1; }
    public static int BrushAt(Vec2 p){ for(int i=0;i<Brush.Length;i++) if(Brush[i].Contains(p)) return i; return -1; }
  } }
