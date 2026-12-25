// Edit mode: the Maw by day and by night from the match camera, with the boss asleep. Much faster than starting a match.
var hide = UnityEngine.HideFlags.HideAndDontSave;
var look = UnityEngine.Object.FindAnyObjectByType<Emberveil.WorldLook>();
var maw = UnityEngine.Object.FindAnyObjectByType<Emberveil.MawView>();
UnityEngine.Shader.EnableKeyword("_EV_RICH");
var cg = new UnityEngine.GameObject("cam") { hideFlags = hide }; var cam = cg.AddComponent<UnityEngine.Camera>(); cam.farClipPlane = 300; cam.fieldOfView = 38;
UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
const int W = 1600, H = 720;
var rt = new UnityEngine.RenderTexture(W, H, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB); rt.antiAliasing = 4; cam.targetTexture = rt;
UnityEngine.AnimationClip clip = null; foreach (var o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Heroes/boss_clips.asset")) if (o is UnityEngine.AnimationClip c && c.name == "boss/Sleep") clip = c;
var go = UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<UnityEngine.GameObject>("Characters/boss")); go.hideFlags = hide; if (clip != null) clip.SampleAnimation(go, 0f);
var skin = go.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>(); var mesh = new UnityEngine.Mesh(); skin.BakeMesh(mesh, true);
var still = new UnityEngine.GameObject("still", typeof(UnityEngine.MeshFilter), typeof(UnityEngine.MeshRenderer)) { hideFlags = hide };
still.GetComponent<UnityEngine.MeshFilter>().sharedMesh = mesh; still.GetComponent<UnityEngine.MeshRenderer>().sharedMaterial = skin.sharedMaterial; UnityEngine.Object.DestroyImmediate(go);
still.transform.localScale = UnityEngine.Vector3.one * Emberveil.UnitLook.ForPrefab("Characters/boss").Scale; still.transform.rotation = UnityEngine.Quaternion.Euler(0, 180, 0); still.transform.position = Emberveil.GroundHeight.Place(new Emberveil.Sim.Vec2(0, 24));
var sheet = new UnityEngine.Texture2D(W, H, UnityEngine.TextureFormat.RGB24, false);
var views = new (string, int, float, float, float)[] { ("day", 0, 0f, 21f, 28f), ("night", 1, 0f, 21f, 28f), ("west", 0, -7f, 20f, 17f), ("south", 0, 5f, 15f, 17f) };
foreach (var (name, phase, x, y, far) in views) {
  look.SetPhase(phase, true); maw.Rest();
  foreach (var b in UnityEngine.Object.FindObjectsByType<Emberveil.BridgeView>(UnityEngine.FindObjectsInactive.Include)) if (b.phase >= 0 && !b.gate) b.gameObject.SetActive(b.phase == phase);
  cam.transform.rotation = UnityEngine.Quaternion.Euler(53, 0, 0); cam.transform.position = Emberveil.GroundHeight.Place(new Emberveil.Sim.Vec2(x, y)) - cam.transform.forward * far;
  cam.Render(); cam.Render(); UnityEngine.RenderTexture.active = rt; sheet.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0); sheet.Apply();
  System.IO.File.WriteAllBytes("Tools/dev/shots/maw_" + name + ".png", UnityEngine.ImageConversion.EncodeToPNG(sheet));
}
UnityEngine.RenderTexture.active = null; look.SetPhase(0, true); maw.Rest();
foreach (var b in UnityEngine.Object.FindObjectsByType<Emberveil.BridgeView>(UnityEngine.FindObjectsInactive.Include)) b.gameObject.SetActive(true);
UnityEngine.Shader.DisableKeyword("_EV_RICH");
UnityEngine.Object.DestroyImmediate(cg); UnityEngine.Object.DestroyImmediate(still); UnityEngine.Object.DestroyImmediate(mesh); UnityEngine.Object.DestroyImmediate(sheet); rt.Release();
long tris = 0; string parts = ""; foreach (var f in maw.GetComponentsInChildren<UnityEngine.MeshFilter>()) { tris += f.sharedMesh.triangles.Length / 3; parts += f.name + ":" + f.sharedMesh.triangles.Length / 3 + " "; }
return tris + " | " + parts;
