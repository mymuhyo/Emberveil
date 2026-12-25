Emberveil.FogView.Lift();
// Edit mode: every kind of place from the match camera, by day and by night. The map mirrors, so only the west half and the middle are shown.
var hide = UnityEngine.HideFlags.HideAndDontSave; var look = UnityEngine.Object.FindAnyObjectByType<Emberveil.WorldLook>(); var maw = UnityEngine.Object.FindAnyObjectByType<Emberveil.MawView>();
UnityEngine.Shader.EnableKeyword("_EV_RICH"); var cg = new UnityEngine.GameObject("cam") { hideFlags = hide }; var cam = cg.AddComponent<UnityEngine.Camera>(); cam.farClipPlane = 300; cam.fieldOfView = 38;
UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true; const int W = 1600, H = 720;
var rt = new UnityEngine.RenderTexture(W, H, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB); rt.antiAliasing = 4; cam.targetTexture = rt; var sheet = new UnityEngine.Texture2D(W, H, UnityEngine.TextureFormat.RGB24, false);
var views = new (string, float, float)[] { PLACES };
foreach (var (name, x, y) in views) for (int phase = 0; phase < 2; phase++) {
  look.SetPhase(phase, true); maw.Rest(); foreach (var b in UnityEngine.Object.FindObjectsByType<Emberveil.BridgeView>(UnityEngine.FindObjectsInactive.Include)) if (b.phase >= 0 && !b.gate) b.gameObject.SetActive(b.phase == phase);
  cam.transform.rotation = UnityEngine.Quaternion.Euler(53, 0, 0); cam.transform.position = Emberveil.GroundHeight.Place(new Emberveil.Sim.Vec2(x, y)) - cam.transform.forward * 28f;
  cam.Render(); cam.Render(); UnityEngine.RenderTexture.active = rt; sheet.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0); sheet.Apply(); System.IO.File.WriteAllBytes("Tools/dev/shots/p_" + name + "_" + phase + ".png", UnityEngine.ImageConversion.EncodeToPNG(sheet)); }
UnityEngine.RenderTexture.active = null; look.SetPhase(0, true); maw.Rest(); foreach (var b in UnityEngine.Object.FindObjectsByType<Emberveil.BridgeView>(UnityEngine.FindObjectsInactive.Include)) b.gameObject.SetActive(true);
UnityEngine.Shader.DisableKeyword("_EV_RICH"); UnityEngine.Object.DestroyImmediate(cg); UnityEngine.Object.DestroyImmediate(sheet); rt.Release(); return views.Length;
