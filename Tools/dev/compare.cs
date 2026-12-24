// Stands the heroes named in NAMES beside the old Orrin on the mid lane, with the game frozen.
var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); UnityEngine.Time.timeScale=0f;
var old=UnityEngine.GameObject.Find("Compare"); if(old!=null) UnityEngine.Object.DestroyImmediate(old);
var root=new UnityEngine.GameObject("Compare").transform; var sb=new System.Text.StringBuilder();
var names="NAMES".Split(','); float turn=TURNf;
var at=new UnityEngine.Vector3(PXf,0f,PZf);
for(int i=0;i<names.Length;i++){
  var place=at+new UnityEngine.Vector3((i-(names.Length-1)*0.5f)*GAPf,0f,0f);
  if(names[i]=="old"){ var o=UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<UnityEngine.GameObject>("Characters/orrin"),root); o.transform.position=place; o.transform.rotation=UnityEngine.Quaternion.Euler(0f,180f+turn,0f); o.transform.localScale=UnityEngine.Vector3.one*1.08f; continue; }
  var mesh=Emberveil.EditorTools.HeroImporter.ImportMesh(names[i]); var mat=Emberveil.EditorTools.HeroImporter.ImportMaterial(names[i]);
  mat.SetFloat("_Rim",0.7f);
  var go=new UnityEngine.GameObject(names[i]); go.transform.SetParent(root); go.transform.position=place; go.transform.rotation=UnityEngine.Quaternion.Euler(0f,180f+turn,0f);
  go.AddComponent<UnityEngine.MeshFilter>().sharedMesh=mesh; go.AddComponent<UnityEngine.MeshRenderer>().sharedMaterial=mat;
  mat.SetFloat("_Mark",1f); mat.renderQueue=2010;
  var edge=UnityEngine.Object.Instantiate(mesh); Emberveil.EditorTools.SmoothNormals.Store(edge); var line=new UnityEngine.Material(UnityEngine.Resources.Load<UnityEngine.Material>("Materials/HeroOutline")); line.SetColor("_Color",new UnityEngine.Color(1f,0.8f,0.2f,1f));
  if(OUTLINE){ var e=new UnityEngine.GameObject("edge"); e.transform.SetParent(go.transform,false); e.AddComponent<UnityEngine.MeshFilter>().sharedMesh=edge; var er=e.AddComponent<UnityEngine.MeshRenderer>(); er.sharedMaterial=line; er.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; }
  sb.Append(names[i]+" "+mesh.triangles.Length/3+" tris "+mesh.bounds.size+"; ");
}
g.Runner.Rig.Target=null; 
return sb.ToString();
