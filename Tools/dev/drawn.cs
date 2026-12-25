// Play Mode, in a match: what one picture on High is made of. Cameras, what is drawn and casts shadows by shader, canvases, and the costliest CPU steps.
Emberveil.GraphicsTier.Apply(2,120); var sb=new System.Text.StringBuilder(); var main=UnityEngine.Camera.main;
foreach (var c in UnityEngine.Object.FindObjectsByType<UnityEngine.Camera>(UnityEngine.FindObjectsInactive.Include)) sb.Append($"CAM {c.name} on {c.isActiveAndEnabled} mask {c.cullingMask} clear {c.clearFlags} target {(c.targetTexture!=null?c.targetTexture.width+"x"+c.targetTexture.height:"screen")} depth {c.depth}\n");
var planes=UnityEngine.GeometryUtility.CalculateFrustumPlanes(main); var rows=new System.Collections.Generic.Dictionary<string,long[]>();
foreach (var r in UnityEngine.Object.FindObjectsByType<UnityEngine.Renderer>()) { if(!r.enabled||r.forceRenderingOff) continue; bool seen=UnityEngine.GeometryUtility.TestPlanesAABB(planes,r.bounds);
 UnityEngine.Mesh m=r is UnityEngine.SkinnedMeshRenderer s?s.sharedMesh:(r.TryGetComponent<UnityEngine.MeshFilter>(out var mf)?mf.sharedMesh:null); long tris=0; if(m!=null) for(int i=0;i<m.subMeshCount;i++) tris+=m.GetIndexCount(i)/3;
 string key=(r.sharedMaterial!=null?r.sharedMaterial.shader.name+" q"+r.sharedMaterial.renderQueue:"none")+(r is UnityEngine.SkinnedMeshRenderer?" skinned":""); if(!rows.TryGetValue(key,out var v)) rows[key]=v=new long[6];
 v[0]++; if(seen){v[1]++; v[2]+=tris;} if(r.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.Off){ v[3]++; if(r.isVisible){v[4]++; v[5]+=tris;} } }
sb.Append("shader | all | in view | triangles in view | casting | casting and drawn somewhere | their triangles\n"); foreach (var k in rows.OrderByDescending(x=>x.Value[2])) sb.Append(k.Key+" | "+string.Join(" | ",k.Value)+"\n");
foreach (var c in UnityEngine.Object.FindObjectsByType<UnityEngine.Canvas>()) { int g=c.GetComponentsInChildren<UnityEngine.UI.Graphic>().Length, clear=0; foreach (var x in c.GetComponentsInChildren<UnityEngine.UI.Graphic>()) if (x.color.a<0.004f||x.canvasRenderer.GetAlpha()<0.004f) clear++; sb.Append($"CANVAS {c.name} {c.renderMode} graphics {g}, of them invisible {clear}\n"); }
return sb.ToString();
