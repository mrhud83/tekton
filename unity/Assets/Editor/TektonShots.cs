// Batch entry points (run WITH graphics, no -nographics):
//   Unity -batchmode -quit -projectPath <project> -executeMethod TektonShots.Render -logFile <log>
// Setup makes the URP asset, the renderer with the mist pass and the scene; Render builds the world, renders the
// generator's cameras (the same list the CLI writes to frames.json) to <project>/shots and times the market camera.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class TektonShots
{
    const string Dir = "Assets/Settings";

    public static UniversalRenderPipelineAsset Setup()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Dir + "/TektonURP.asset");
        if (asset == null)
        {
            Directory.CreateDirectory(Dir);
            var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rd, Dir + "/TektonRenderer.asset");
            var mist = new Material(Shader.Find("Tekton/Mist")); AssetDatabase.CreateAsset(mist, Dir + "/TektonMist.mat");
            var f = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>(); f.name = "TektonMist";
            f.passMaterial = mist; f.passIndex = 0; f.fetchColorBuffer = true; f.requirements = ScriptableRenderPassInput.Depth;
            f.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            AssetDatabase.AddObjectToAsset(f, rd); rd.rendererFeatures.Add(f); EditorUtility.SetDirty(rd);
            asset = UniversalRenderPipelineAsset.Create(rd);
            asset.supportsCameraDepthTexture = true; asset.supportsHDR = true; asset.msaaSampleCount = 4;
            asset.shadowDistance = 110f; asset.shadowCascadeCount = 4;
            AssetDatabase.CreateAsset(asset, Dir + "/TektonURP.asset");
            var so = new SerializedObject(asset);
            Set(so, "m_MainLightShadowmapResolution", 4096); Set(so, "m_SoftShadowsSupported", 1); Set(so, "m_MainLightShadowsSupported", 1);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
        GraphicsSettings.defaultRenderPipeline = asset; QualitySettings.renderPipeline = asset;
        return asset;
    }
    static void Set(SerializedObject so, string name, int v)
    {
        var p = so.FindProperty(name); if (p == null) { Debug.LogWarning("Tekton: no URP setting " + name); return; }
        if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v != 0; else p.intValue = v;
    }

    public static void Render()
    {
        Setup();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var world = new GameObject("World").AddComponent<TektonWorld>();
        var arg = System.Environment.GetEnvironmentVariable("TEKTON_WEATHER"); if (!string.IsNullOrEmpty(arg)) world.weather = arg;
        var cg = new GameObject("Camera"); var cam = cg.AddComponent<Camera>(); cg.tag = "MainCamera";
        cam.nearClipPlane = 0.1f; cam.farClipPlane = 20000f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.allowHDR = true;
        var data = cam.GetUniversalAdditionalCameraData(); data.requiresDepthTexture = true; data.renderPostProcessing = false;
        cg.AddComponent<TektonWalk>().world = world;
        Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(scene, "Assets/Scenes/Tekton.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Tekton.unity", true) };

        world.Build();
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "shots")); Directory.CreateDirectory(outDir);
        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        foreach (var c in world.Town.Cameras)
        {
            Place(cam, world, c); cam.Render(); cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(outDir, c.Name + "-" + world.weather + ".png"), tex.EncodeToPNG());
            Debug.Log("Tekton shot " + c.Name);
        }
        // crude frame time for the market camera: N renders, then one read-back to make the GPU finish
        var m = world.Town.Cameras.Find(x => x.Name == "market"); Place(cam, world, m);
        for (int i = 0; i < 5; i++) cam.Render();
        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null;
        var sw = System.Diagnostics.Stopwatch.StartNew(); int N = 40;
        for (int i = 0; i < N; i++) cam.Render();
        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null;
        double ms = sw.Elapsed.TotalMilliseconds / N;
        // triangles in objects whose bounds meet the market camera's view
        var planes = GeometryUtility.CalculateFrustumPlanes(cam); long seen = 0; int objs = 0;
        foreach (var mf in world.GetComponentsInChildren<MeshFilter>())
            if (GeometryUtility.TestPlanesAABB(planes, mf.GetComponent<Renderer>().bounds)) { seen += mf.sharedMesh.triangles.Length / 3; objs++; }
        string report = $"market camera {w}x{h}, {SystemInfo.graphicsDeviceName}: {ms:0.00} ms per frame over {N} renders (editor batch, Camera.Render, includes shadows and the mist pass)\n" +
                        $"triangles total {world.Triangles} in {world.Objects} objects; in the market view frustum {seen} in {objs} objects\n";
        File.WriteAllText(Path.Combine(outDir, "measure.txt"), report); Debug.Log("Tekton measure: " + report);
        cam.targetTexture = null;
    }

    static void Place(Camera cam, TektonWorld world, Tekton.Camera c)
    {
        var at = world.Local(c.At); var look = world.Local(c.Look);
        var f = look - at; cam.transform.position = at;
        cam.transform.rotation = Quaternion.LookRotation(f, Mathf.Abs(f.normalized.y) > 0.999f ? Vector3.forward : Vector3.up);
        cam.fieldOfView = (float)c.Fov;   // vertical, as in render.py (sensor_fit VERTICAL)
    }
}
