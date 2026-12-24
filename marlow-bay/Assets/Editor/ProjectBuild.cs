using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MarlowBay.EditorTools
{
    /// <summary>
    /// Prépare le projet (URP, matériaux, scène, réglages Android) et produit l'APK. Ligne de commande :
    /// Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod MarlowBay.EditorTools.ProjectBuild.BuildApk
    /// </summary>
    public static class ProjectBuild
    {
        const string Res = "Assets/Resources/Mat", Pipe = "Assets/Settings", Scene = "Assets/Scenes/Main.unity";

        [MenuItem("Marlow Bay/Setup project")]
        public static void Setup()
        {
            foreach (var d in new[] { Res, Pipe, "Assets/Scenes" }) Directory.CreateDirectory(d); AssetDatabase.Refresh();
            Pipelines(); Materials(); MakeScene(); Player(); AssetDatabase.SaveAssets(); Debug.Log("Marlow Bay : projet prêt.");
        }

        static void Pipelines()
        {
            var levels = new UniversalRenderPipelineAsset[4]; string[] names = { "Low", "Medium", "High", "Ultra" };
            for (int i = 0; i < 4; i++)
            {
                string rp = $"{Pipe}/Renderer{names[i]}.asset", ap = $"{Pipe}/URP{names[i]}.asset"; var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rp);
                if (data == null) { data = ScriptableObject.CreateInstance<UniversalRendererData>(); data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(data, rp); ResourceReloader.ReloadAllNullIn(data, "Packages/com.unity.render-pipelines.universal"); }
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ap); if (a == null) { a = UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(a, ap); }
                a.renderScale = new[] { .7f, .85f, 1f, 1f }[i]; a.msaaSampleCount = new[] { 1, 1, 2, 4 }[i]; a.shadowDistance = new[] { 30f, 50f, 80f, 130f }[i]; a.supportsHDR = i >= 2; a.supportsCameraDepthTexture = false; a.supportsCameraOpaqueTexture = false; a.useSRPBatcher = true;
                var so = new SerializedObject(a); void Int(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; else Debug.LogWarning("Réglage URP absent : " + n); } void Bool(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; else Debug.LogWarning("Réglage URP absent : " + n); }
                Bool("m_MainLightShadowsSupported", i > 0); Int("m_MainLightShadowmapResolution", new[] { 512, 1024, 2048, 2048 }[i]); Bool("m_SoftShadowsSupported", i >= 2); Int("m_ShadowCascadeCount", new[] { 1, 1, 2, 4 }[i]); Int("m_AdditionalLightsPerObjectLimit", new[] { 1, 2, 4, 6 }[i]); so.ApplyModifiedPropertiesWithoutUndo(); levels[i] = a;
            }
            GraphicsSettings.defaultRenderPipeline = levels[1];
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]); var list = qs.FindProperty("m_QualitySettings"); while (list.arraySize < 4) list.InsertArrayElementAtIndex(list.arraySize); while (list.arraySize > 4) list.DeleteArrayElementAtIndex(list.arraySize - 1);
            for (int i = 0; i < 4; i++) { var q = list.GetArrayElementAtIndex(i); q.FindPropertyRelative("name").stringValue = names[i]; q.FindPropertyRelative("customRenderPipeline").objectReferenceValue = levels[i]; q.FindPropertyRelative("realtimeReflectionProbes").boolValue = i == 3; var ex = q.FindPropertyRelative("excludedTargetPlatforms"); if (ex != null) ex.ClearArray(); }
            qs.FindProperty("m_CurrentQuality").intValue = 1; qs.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Mat(string name, string shader)
        {
            string p = $"{Res}/{name}.mat"; var s = Shader.Find(shader); if (s == null) throw new InvalidOperationException("Shader introuvable : " + shader); var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } m.shader = s; return m;
        }
        /// <summary>Texture d'un pixel : garde dans l'APK les variantes de shader utilisées en jeu.</summary>
        static Texture2D Pixel(string name, Color c, bool normal)
        {
            string p = $"{Pipe}/{name}.png"; if (!File.Exists(p)) { var t = new Texture2D(4, 4); var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = c; t.SetPixels(px); File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p); if (normal) { var im = (TextureImporter)AssetImporter.GetAtPath(p); im.textureType = TextureImporterType.NormalMap; im.SaveAndReimport(); } } return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static void Materials()
        {
            var lit = Mat("Lit", "Universal Render Pipeline/Lit"); lit.SetTexture("_EmissionMap", Pixel("White", Color.white, false)); lit.SetColor("_EmissionColor", Color.white * .5f); lit.EnableKeyword("_EMISSION"); lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; lit.SetFloat("_Smoothness", .35f); lit.enableInstancing = true;
            var w = Mat("Water", "Universal Render Pipeline/Lit"); w.SetColor("_BaseColor", new Color(.07f, .3f, .36f, 1)); w.SetFloat("_Smoothness", .93f); w.SetFloat("_Metallic", .1f); w.SetTexture("_BumpMap", Pixel("FlatNormal", new Color(.5f, .5f, 1), true)); w.SetFloat("_BumpScale", .55f); w.EnableKeyword("_NORMALMAP");
            var r = Mat("Rain", "Universal Render Pipeline/Particles/Unlit"); r.SetFloat("_Surface", 1); r.SetFloat("_Blend", 0); r.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); r.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); r.SetFloat("_ZWrite", 0); r.SetColor("_BaseColor", new Color(.8f, .88f, .95f, .35f)); r.SetOverrideTag("RenderType", "Transparent"); r.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); r.renderQueue = (int)RenderQueue.Transparent;
            var s = Mat("Sky", "Skybox/Procedural"); s.SetFloat("_SunSize", .035f); foreach (var m in new[] { lit, w, r, s }) EditorUtility.SetDirty(m);
        }
        static void MakeScene()
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; // garde la variante « brouillard »
            EditorSceneManager.SaveScene(s, Scene); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        }
        static void Player()
        {
            PlayerSettings.companyName = "Marlow Bay"; PlayerSettings.productName = "Marlow Bay"; PlayerSettings.bundleVersion = "0.1.0"; PlayerSettings.Android.bundleVersionCode = 1; PlayerSettings.colorSpace = ColorSpace.Linear;
#if UNITY_6000_0_OR_NEWER
            var android = UnityEditor.Build.NamedBuildTarget.Android; PlayerSettings.SetApplicationIdentifier(android, "com.marlowbay.game"); PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP); PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
#else
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.marlowbay.game"); PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
#endif
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26; PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        }

        [MenuItem("Marlow Bay/Build Android APK")]
        public static void BuildApk()
        {
            Setup(); EditorUserBuildSettings.buildAppBundle = false; string ks = Environment.GetEnvironmentVariable("MB_KEYSTORE"); bool sign = !string.IsNullOrEmpty(ks); PlayerSettings.Android.useCustomKeystore = sign;
            if (sign) { PlayerSettings.Android.keystoreName = ks; PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("MB_KEYSTORE_PASS"); PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("MB_KEY_ALIAS"); PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("MB_KEY_PASS"); }
            else Debug.LogWarning("Pas de MB_KEYSTORE : APK signé avec la clé de débogage (installable, mais non publiable).");
            Directory.CreateDirectory("Build"); var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = "Build/MarlowBay.apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.CompressWithLz4HC });
            if (r.summary.result != BuildResult.Succeeded) { if (Application.isBatchMode) EditorApplication.Exit(1); throw new Exception("Build en échec : " + r.summary.totalErrors + " erreur(s)"); } Debug.Log($"APK prêt : {r.summary.outputPath}, {r.summary.totalSize / 1048576} Mo");
        }
    }
}
