// Line-up of characters on a plain background: outside a match nobody covers anybody. Run in Play Mode.
Emberveil.EditorTools.AssetKit.RenderPortraits();
var names=new[]{"minion_blade","minion_archer","minion_brute","camp","shrine","boss"}; var x=new[]{-7.2f,-5.6f,-3.7f,-1.0f,2.3f,6.6f}; var scale=new[]{1f,1f,1f,1f,1f,1f};
var rt=new UnityEngine.RenderTexture(1920,900,24,UnityEngine.RenderTextureFormat.ARGB32,UnityEngine.RenderTextureReadWrite.sRGB){antiAliasing=4};
var cam=new UnityEngine.GameObject("c").AddComponent<UnityEngine.Camera>(); cam.clearFlags=UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor=new UnityEngine.Color(0.17f,0.19f,0.28f); cam.fieldOfView=22f; cam.targetTexture=rt;
var made=new System.Collections.Generic.List<UnityEngine.GameObject>(); string log="";
var lib=UnityEditor.AssetDatabase.LoadAssetAtPath<Emberveil.ClipLibrary>("Assets/_Game/Resources/Clips.asset");
for(int i=0;i<names.Length;i++){ var look=Emberveil.UnitLook.ForPrefab("Characters/"+names[i]); var o=UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<UnityEngine.GameObject>("Characters/"+names[i]),new UnityEngine.Vector3(x[i],300f,0f),UnityEngine.Quaternion.Euler(0f,195f,0f)); made.Add(o); if(look!=null){ o.transform.localScale=UnityEngine.Vector3.one*look.Scale; foreach(var c in lib.clips) if(c!=null&&c.name==look.Body+"/"+look.Idle){ c.SampleAnimation(o,0.3f); o.transform.position=new UnityEngine.Vector3(x[i],300f,0f); o.transform.rotation=UnityEngine.Quaternion.Euler(0f,195f,0f); break; } log+=names[i]+" "+look.Scale+"; "; } }
cam.transform.position=new UnityEngine.Vector3(0.9f,303.4f,-24f); cam.transform.LookAt(new UnityEngine.Vector3(0.9f,302.7f,0f)); cam.Render();
UnityEngine.RenderTexture.active=rt; var t=new UnityEngine.Texture2D(1920,900,UnityEngine.TextureFormat.RGB24,false); t.ReadPixels(new UnityEngine.Rect(0,0,1920,900),0,0); t.Apply(); System.IO.File.WriteAllBytes("Tools/dev/shots/lineup.png",UnityEngine.ImageConversion.EncodeToPNG(t));
UnityEngine.RenderTexture.active=null; cam.targetTexture=null; foreach(var o in made) UnityEngine.Object.DestroyImmediate(o); UnityEngine.Object.DestroyImmediate(cam.gameObject); return log;
