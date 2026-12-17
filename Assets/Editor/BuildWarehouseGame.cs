using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class BuildWarehouseGame
{
    const string ApkPath = "/workspace/unity_depo_tdm.apk";
    static Mesh meshAsset; static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static Light sun;

    // ---------------------------------------------------------------- step 1
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Settings"); Directory.CreateDirectory("Assets/Resources"); Directory.CreateDirectory("Assets/Generated"); Directory.CreateDirectory("Assets/Scenes"); Directory.CreateDirectory("Assets/Prefabs");
        // layers
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        layers.GetArrayElementAtIndex(8).stringValue = "Actor"; layers.GetArrayElementAtIndex(9).stringValue = "Viewmodel";
        tm.ApplyModifiedProperties();

        // URP
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/DepoRenderer.asset");
        if (rd == null)
        {
            rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            AssetDatabase.CreateAsset(rd, "Assets/Settings/DepoRenderer.asset");
        }
        rd.renderingMode = RenderingMode.ForwardPlus;
        EditorUtility.SetDirty(rd);
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/DepoURP.asset");
        if (urp == null) { urp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(urp, "Assets/Settings/DepoURP.asset"); }
        var so = new SerializedObject(urp);
        SetProp(so, "m_SupportsHDR", true); SetProp(so, "m_MSAA", 4); SetProp(so, "m_RenderScale", 1f);
        SetProp(so, "m_MainLightRenderingMode", 1); SetProp(so, "m_MainLightShadowsSupported", true); SetProp(so, "m_MainLightShadowmapResolution", 2048);
        SetProp(so, "m_AdditionalLightsRenderingMode", 1); SetProp(so, "m_AdditionalLightsPerObjectLimit", 8); SetProp(so, "m_AdditionalLightShadowsSupported", false);
        SetProp(so, "m_ShadowDistance", 80f); SetProp(so, "m_ShadowCascadeCount", 2); SetProp(so, "m_SoftShadowsSupported", true);
        SetProp(so, "m_SupportsCameraDepthTexture", false); SetProp(so, "m_SupportsCameraOpaqueTexture", false); SetProp(so, "m_ColorGradingMode", 1);
        SetProp(so, "m_ShadowDepthBias", 1.0f); SetProp(so, "m_ShadowNormalBias", 0.8f);
        so.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline = urp;
        int cur = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);
        QualitySettings.vSyncCount = 0; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
        AssetDatabase.SaveAssets();

        ConfigurePlayer();
        // re-import models so glTFast picks its URP shader graphs
        foreach (var p in Directory.GetFiles("Assets/Art/Models", "*.glb")) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
        AssetDatabase.SaveAssets();
        Debug.Log("DEPO SETUP DONE");
    }

    static void SetProp(SerializedObject so, string name, object v)
    {
        var p = so.FindProperty(name);
        if (p == null) { Debug.LogWarning("DEPO missing URP prop " + name); return; }
        switch (v) { case bool b: p.boolValue = b; break; case int i: if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = i; else p.intValue = i; break; case float f: p.floatValue = f; break; }
    }

    static void ConfigurePlayer()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.companyName = "KabinKisa"; PlayerSettings.productName = "Depo Operasyonu: Taktik TDM";
        PlayerSettings.SetApplicationIdentifier(android, "com.kabinkisa.depourp");
        PlayerSettings.bundleVersion = "1.0.0"; PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;
        PlayerSettings.Android.startInFullscreen = true;
        PlayerSettings.SplashScreen.show = false;
        // Release signing is optional and read from environment variables so no keystore secrets live in source control.
        // Set DEPO_KEYSTORE_PATH, DEPO_KEYSTORE_PASS, DEPO_KEYALIAS_NAME and DEPO_KEYALIAS_PASS to sign with your own keystore.
        var ksPath = System.Environment.GetEnvironmentVariable("DEPO_KEYSTORE_PATH");
        if (!string.IsNullOrEmpty(ksPath))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ksPath;
            PlayerSettings.Android.keystorePass = System.Environment.GetEnvironmentVariable("DEPO_KEYSTORE_PASS") ?? "";
            PlayerSettings.Android.keyaliasName = System.Environment.GetEnvironmentVariable("DEPO_KEYALIAS_NAME") ?? "";
            PlayerSettings.Android.keyaliasPass = System.Environment.GetEnvironmentVariable("DEPO_KEYALIAS_PASS") ?? "";
        }
        else PlayerSettings.Android.useCustomKeystore = false; // debug keystore
        PlayerSettings.gpuSkinning = true;
        EditorUserBuildSettings.buildAppBundle = false;
        var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var ih = so.FindProperty("activeInputHandler"); if (ih != null) { ih.intValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/icon.png");
        if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
    }

    // ---------------------------------------------------------------- step 2
    public static void BuildAll()
    {
        ConfigurePlayer();
        meshAsset = null; meshCache.Clear(); mats.Clear();
        AssetDatabase.DeleteAsset("Assets/Generated/Meshes.asset");
        meshAsset = new Mesh { name = "MeshContainer" };
        AssetDatabase.CreateAsset(meshAsset, "Assets/Generated/Meshes.asset");
        CreateMaterials();
        var ga = CreateGameAssets();
        var profile = CreateVolumeProfile();
        BuildScene("LobbyScene", profile, true);
        BuildScene("WarehouseTDM", profile, false);
        AssetDatabase.SaveAssets();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/LobbyScene.unity", true), new EditorBuildSettingsScene("Assets/Scenes/WarehouseTDM.unity", true) };
        foreach (var p in Directory.GetFiles("Assets/Art/Models", "*.glb"))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            var sh = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.shader.name).Distinct();
            Debug.Log("DEPO model " + Path.GetFileName(p) + " shaders: " + string.Join(",", sh));
        }
        if (System.Environment.GetCommandLineArgs().Contains("-noApk")) { Debug.Log("DEPO SCENES DONE (no apk)"); return; }
        var opts = new BuildPlayerOptions { scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(), locationPathName = ApkPath, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("DEPO BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(2);
    }

    public static void BuildLinuxTest()
    {
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.OpenGLCore });
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 720; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true; PlayerSettings.visibleInBackground = true;
        var opts = new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/LobbyScene.unity", "Assets/Scenes/WarehouseTDM.unity" }, locationPathName = "/workspace/unity-depo/linuxtest/Depo.x86_64", target = BuildTarget.StandaloneLinux64, options = BuildOptions.Development };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("DEPO LINUX RESULT: " + report.summary.result);
    }

    // ---------------------------------------------------------------- materials
    static T Load<T>(string p) where T : Object { var o = AssetDatabase.LoadAssetAtPath<T>(p); if (o == null) Debug.LogWarning("DEPO missing asset " + p); return o; }

    static Material SaveMat(string name, Material m) { var path = "Assets/Generated/M_" + name + ".mat"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); mats[name] = m; return m; }

    static Material Pbr(string name, string set, Color tint, float smooth = 1f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        string b = "Assets/Art/Textures/" + set + "/" + set;
        m.SetTexture("_BaseMap", Load<Texture2D>(b + "_albedo.jpg")); m.SetColor("_BaseColor", tint);
        m.SetTexture("_BumpMap", Load<Texture2D>(b + "_normal.jpg")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", Load<Texture2D>(b + "_ms.png")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", smooth * 0.6f); m.SetFloat("_Metallic", 1f);
        m.SetTexture("_OcclusionMap", Load<Texture2D>(b + "_ao.jpg")); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1f);
        m.SetFloat("_SmoothnessTextureChannel", 0);
        m.enableInstancing = true;
        return SaveMat(name, m);
    }

    static Material Plain(string name, Color c, float metal, float smooth, Color? emission = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth * 0.6f);
        if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        m.enableInstancing = true;
        return SaveMat(name, m);
    }

    static Material Fx(string name, string shader, string tex, Color c, float intensity, float nearFade = 0)
    {
        var m = new Material(Shader.Find(shader));
        m.SetTexture("_MainTex", Load<Texture2D>("Assets/Art/FX/" + tex + ".png")); m.SetColor("_Color", c);
        if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensity);
        if (m.HasProperty("_NearFade")) m.SetFloat("_NearFade", nearFade);
        return SaveMat(name, m);
    }

    static void CreateMaterials()
    {
        Pbr("Floor", "hangar_concrete_floor", Color.white, 0.9f);
        Pbr("FloorWorn", "concrete_floor_worn_001", new Color(0.92f, 0.9f, 0.88f), 0.9f);
        Pbr("Brick", "worn_brick_wall", new Color(0.95f, 0.88f, 0.82f), 0.8f);
        Pbr("Plaster", "worn_plaster_wall", new Color(0.78f, 0.76f, 0.72f), 0.8f);
        Pbr("Roof", "rusty_corrugated_iron", new Color(0.8f, 0.75f, 0.7f), 0.9f);
        Pbr("Corrugated", "worn_corrugated_iron", Color.white, 0.9f);
        Pbr("ContainerBlue", "container_side", new Color(0.55f, 0.72f, 1.0f), 0.9f);
        Pbr("ContainerOrange", "container_side", new Color(1.0f, 0.62f, 0.32f), 0.9f);
        Pbr("ContainerGreen", "container_side", new Color(0.55f, 0.8f, 0.55f), 0.9f);
        Pbr("ContainerRed", "container_side", new Color(1.0f, 0.45f, 0.4f), 0.9f);
        Pbr("Plywood", "plywood", Color.white, 0.8f);
        Pbr("Planks", "worn_planks", Color.white, 0.8f);
        Pbr("Hessian", "hessian_230", new Color(0.85f, 0.78f, 0.62f), 0.7f);
        Plain("Steel", new Color(0.16f, 0.17f, 0.18f), 0.75f, 0.42f);
        Plain("SteelYellow", new Color(0.85f, 0.6f, 0.08f), 0.4f, 0.45f);
        Plain("Paint", new Color(0.95f, 0.72f, 0.1f), 0f, 0.35f);
        Plain("PaintBlue", new Color(0.15f, 0.4f, 0.95f), 0f, 0.35f, new Color(0.1f, 0.35f, 1.2f));
        Plain("PaintRed", new Color(0.95f, 0.2f, 0.15f), 0f, 0.35f, new Color(1.2f, 0.15f, 0.1f));
        Plain("TeamBlue", new Color(0.2f, 0.55f, 1f), 0f, 0.5f, new Color(0.4f, 1.4f, 4.5f));
        Plain("TeamRed", new Color(1f, 0.25f, 0.2f), 0f, 0.5f, new Color(4.5f, 0.6f, 0.4f));
        Plain("Skylight", new Color(1f, 0.95f, 0.85f), 0f, 0.9f, new Color(3.5f, 3.2f, 2.6f));
        Plain("Bulb", new Color(1f, 0.85f, 0.6f), 0f, 0.9f, new Color(6f, 4.2f, 2.4f));
        Fx("Shaft", "Depo/Additive", "fx_shaft", new Color(1f, 0.82f, 0.58f, 1f), 0.16f, 6f);
        Fx("Tracer", "Depo/Additive", "fx_tracer", new Color(1f, 0.78f, 0.45f, 1f), 5f);
        Fx("Muzzle", "Depo/Additive", "fx_muzzle", new Color(1f, 0.85f, 0.6f, 1f), 4f);
        Fx("Spark", "Depo/Additive", "fx_spark", Color.white, 4f);
        Fx("Glow", "Depo/Additive", "fx_glow", Color.white, 2.5f);
        Fx("Mote", "Depo/Additive", "fx_glow", new Color(1f, 0.85f, 0.6f, 1f), 1.2f);
        Fx("Smoke", "Depo/AlphaBlend", "fx_smoke", Color.white, 1f);
        Fx("Blood", "Depo/AlphaBlend", "fx_smoke", new Color(0.7f, 0.08f, 0.05f, 1f), 1f);
        Fx("Badge", "Depo/AlphaBlend", "fx_glow", Color.white, 1f);
    }

    static VolumeProfile CreateVolumeProfile()
    {
        string path = "Assets/Settings/DepoVolume.asset"; AssetDatabase.DeleteAsset(path);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, path);
        var tone = prof.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
        var bloom = prof.Add<Bloom>(true); bloom.intensity.value = 0.9f; bloom.threshold.value = 1.05f; bloom.scatter.value = 0.72f; bloom.tint.value = new Color(1f, 0.92f, 0.82f); bloom.highQualityFiltering.value = false;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.3f; vig.smoothness.value = 0.45f; vig.color.value = Color.black;
        var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.value = 0.6f; ca.contrast.value = 14f; ca.saturation.value = 8f; ca.colorFilter.value = Color.white; ca.hueShift.value = 0;
        var wb = prof.Add<WhiteBalance>(true); wb.temperature.value = 12f; wb.tint.value = 0f;
        var smh = prof.Add<ShadowsMidtonesHighlights>(true); smh.shadows.value = new Vector4(0.95f, 1f, 1.08f, 0f); smh.highlights.value = new Vector4(1.06f, 1f, 0.92f, 0f); smh.midtones.value = new Vector4(1, 1, 1, 0);
        foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
        EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
        return prof;
    }

    // ---------------------------------------------------------------- soldier prefab + clips
    static GameAssets CreateGameAssets()
    {
        var ga = AssetDatabase.LoadAssetAtPath<GameAssets>("Assets/Resources/GameAssets.asset");
        if (ga == null) { ga = ScriptableObject.CreateInstance<GameAssets>(); AssetDatabase.CreateAsset(ga, "Assets/Resources/GameAssets.asset"); }
        string M = "Assets/Art/Models/";
        ga.m4Prefab = Load<GameObject>(M + "m4a1.glb"); ga.akPrefab = Load<GameObject>(M + "ak47.glb"); ga.awmPrefab = Load<GameObject>(M + "awm.glb");
        PrepareSoldier(ga);
        string Au = "Assets/Audio/";
        ga.m4Shot = Load<AudioClip>(Au + "m416_shot.wav"); ga.akShot = Load<AudioClip>(Au + "akm_shot.wav"); ga.awmShot = Load<AudioClip>(Au + "awm_shot.wav");
        ga.m4Far = Load<AudioClip>(Au + "m416_shot_far.wav"); ga.akFar = Load<AudioClip>(Au + "akm_shot_far.wav"); ga.awmFar = Load<AudioClip>(Au + "awm_shot_far.wav");
        ga.magOut = Load<AudioClip>(Au + "reload_mag_out.wav"); ga.magIn = Load<AudioClip>(Au + "reload_mag_in.wav"); ga.bolt = Load<AudioClip>(Au + "reload_bolt.wav");
        ga.emptyClick = Load<AudioClip>(Au + "ui_click.wav"); ga.hitBody = Load<AudioClip>(Au + "hitmarker_body.wav"); ga.hitHead = Load<AudioClip>(Au + "hitmarker_headshot.wav");
        ga.killConfirm = Load<AudioClip>(Au + "kill_confirm.wav"); ga.uiClick = Load<AudioClip>(Au + "ui_click.wav"); ga.uiPlay = Load<AudioClip>(Au + "ui_play.wav"); ga.ambient = Load<AudioClip>(Au + "warehouse_ambient.wav");
        ga.footsteps = Enumerable.Range(1, 4).Select(i => Load<AudioClip>(Au + "footstep_concrete_" + i + ".wav")).ToArray();
        ga.fontBold = Load<Font>("Assets/Fonts/BarlowCondensed-Bold.ttf"); ga.fontSemi = Load<Font>("Assets/Fonts/BarlowCondensed-SemiBold.ttf"); ga.fontMedium = Load<Font>("Assets/Fonts/BarlowCondensed-Medium.ttf");
        string U = "Assets/UI/";
        ga.round = Load<Sprite>(U + "ui_round.png"); ga.roundBorder = Load<Sprite>(U + "ui_round_border.png"); ga.circle = Load<Sprite>(U + "ui_circle.png"); ga.ring = Load<Sprite>(U + "ui_ring.png");
        ga.vignette = Load<Sprite>(U + "ui_vignette.png"); ga.softdot = Load<Sprite>(U + "ui_softdot.png"); ga.scope = Load<Sprite>(U + "ui_scope_awm.png"); ga.reddot = Load<Sprite>(U + "ui_reddot.png"); ga.hitmarker = Load<Sprite>(U + "ui_hitmarker.png");
        string I = U + "Icons/";
        ga.icFire = Load<Sprite>(I + "fire.png"); ga.icReload = Load<Sprite>(I + "reload.png"); ga.icCrouch = Load<Sprite>(I + "crouch.png"); ga.icJump = Load<Sprite>(I + "jump.png");
        ga.icAds = Load<Sprite>(I + "ads_scope.png"); ga.icSwitch = Load<Sprite>(I + "switch_weapon.png"); ga.icPause = Load<Sprite>(I + "pause.png"); ga.icSettings = Load<Sprite>(I + "settings.png");
        ga.icSkull = Load<Sprite>(I + "killfeed_skull.png"); ga.icHeadshot = Load<Sprite>(I + "headshot.png"); ga.icSprint = Load<Sprite>(I + "sprint.png");
        ga.icM4 = Load<Sprite>(I + "weapon_assault_rifle.png"); ga.icAK = Load<Sprite>(I + "weapon_akm.png"); ga.icAWM = Load<Sprite>(I + "weapon_sniper.png");
        ga.tracerMat = mats["Tracer"]; ga.muzzleMat = mats["Muzzle"]; ga.sparkMat = mats["Spark"]; ga.smokeMat = mats["Smoke"]; ga.glowMat = mats["Glow"]; ga.bloodMat = mats["Blood"];
        ga.blueAccent = mats["TeamBlue"]; ga.redAccent = mats["TeamRed"];
        ga.quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        EditorUtility.SetDirty(ga); AssetDatabase.SaveAssets();
        return ga;
    }

    static void PrepareSoldier(GameAssets ga)
    {
        string glb = "Assets/Art/Models/swat_operator.glb";
        var src = Load<GameObject>(glb);
        var full = AssetDatabase.LoadAllAssetsAtPath(glb).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        Debug.Log("DEPO soldier clip: " + (full ? full.name + " len=" + full.length : "NONE"));
        var go = (GameObject)Object.Instantiate(src); go.name = "Soldier";
        var animRoot = go.GetComponentInChildren<Animator>() ? go.GetComponentInChildren<Animator>().gameObject : go;
        if (full) full.SampleAnimation(animRoot, 4.6f);
        Transform Find(string contains) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains(contains));
        Transform Bone(string n) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("mixamorig") && (t.name.EndsWith(":" + n) || t.name.Contains(":" + n + "_")));
        var rhand = Bone("RightHand");
        var rifle = Find("part_2_low");
        if (rifle != null && rhand != null)
        {
            rifle.SetParent(rhand, true);
            var b = Combat.LocalBounds(rifle, rifle);
            int ax = b.size.x > b.size.y ? (b.size.x > b.size.z ? 0 : 2) : (b.size.y > b.size.z ? 1 : 2);
            Vector3 e = Vector3.zero; e[ax] = b.extents[ax];
            Vector3 p1 = rifle.TransformPoint(b.center + e), p2 = rifle.TransformPoint(b.center - e);
            var mz = new GameObject("SoldierMuzzle").transform; mz.SetParent(rifle, false);
            Vector3 end = Vector3.Dot(p1 - p2, go.transform.forward) > 0 ? p1 : p2;
            mz.position = end + (end - (p1 + p2) * 0.5f).normalized * 0.03f;
            mz.rotation = Quaternion.LookRotation((end - (p1 + p2) * 0.5f).normalized, Vector3.up);
            Debug.Log("DEPO rifle attached, axis " + ax + " len " + b.size[ax]);
        }
        else Debug.LogWarning("DEPO rifle/hand not found " + (rifle != null) + " " + (rhand != null));
        foreach (var pn in new[] { "Circle_102", "Plane_103" })
        {
            var p = Find(pn); if (p == null) continue;
            Transform best = null; float bd = 1e9f;
            foreach (var k in new[] { "Spine2", "LeftArm", "RightArm", "LeftShoulder", "RightShoulder" }) { var bn = Bone(k); if (bn == null) continue; float d = Vector3.Distance(bn.position, p.position); if (d < bd) { bd = d; best = bn; } }
            if (best) p.SetParent(best, true);
        }
        Directory.CreateDirectory("Assets/Generated/SoldierMats");
        int mi = 0;
        foreach (var rr in go.GetComponentsInChildren<Renderer>(true))
        {
            var arr = rr.sharedMaterials;
            for (int k = 0; k < arr.Length; k++)
            {
                if (arr[k] == null) continue;
                var cm = new Material(arr[k]);
                if (cm.HasProperty("roughnessFactor")) cm.SetFloat("roughnessFactor", Mathf.Max(cm.GetFloat("roughnessFactor"), 0.62f));
                if (cm.HasProperty("metallicFactor")) cm.SetFloat("metallicFactor", Mathf.Min(cm.GetFloat("metallicFactor"), 0.35f));
                string mp = "Assets/Generated/SoldierMats/SM_" + (mi++) + ".mat"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(cm, mp);
                arr[k] = cm;
            }
            rr.sharedMaterials = arr;
        }
        var animator = go.GetComponentInChildren<Animator>(); if (animator) { animator.runtimeAnimatorController = null; animator.applyRootMotion = false; }
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Soldier.prefab");
        Object.DestroyImmediate(go);
        ga.soldierPrefab = prefab;
        if (full)
        {
            ga.idleClip = SubClip(full, "Soldier_Idle", 0f, 100f / 30f);
            ga.combatClip = SubClip(full, "Soldier_Combat", 124f / 30f, 196f / 30f);
        }
    }

    static AnimationClip SubClip(AnimationClip src, string name, float t0, float t1)
    {
        string path = "Assets/Generated/" + name + ".anim"; AssetDatabase.DeleteAsset(path);
        var clip = new AnimationClip { name = name, frameRate = 30, legacy = false };
        int n = 0;
        foreach (var b in AnimationUtility.GetCurveBindings(src))
        {
            string last = b.path.Split('/').Last();
            if (!last.StartsWith("mixamorig")) continue;
            var c = AnimationUtility.GetEditorCurve(src, b);
            var keys = new List<Keyframe> { new Keyframe(0, c.Evaluate(t0)) };
            foreach (var k in c.keys) if (k.time > t0 + 0.001f && k.time < t1 - 0.001f) { var kk = k; kk.time -= t0; keys.Add(kk); }
            keys.Add(new Keyframe(t1 - t0, c.Evaluate(t1)));
            AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(keys.ToArray()));
            n++;
        }
        var s = AnimationUtility.GetAnimationClipSettings(clip); s.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, s);
        clip.EnsureQuaternionContinuity();
        AssetDatabase.CreateAsset(clip, path);
        Debug.Log("DEPO subclip " + name + " curves=" + n);
        return clip;
    }

    // ---------------------------------------------------------------- geometry helpers
    static Mesh BoxMesh(Vector3 s, float tile)
    {
        string key = s.ToString("F3") + "_" + tile;
        if (meshCache.TryGetValue(key, out var cached)) return cached;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        Vector3 h = s * 0.5f;
        void Face(Vector3 normal, Vector3 u, Vector3 w, float du, float dw)
        {
            int i0 = v.Count; Vector3 c = Vector3.Scale(normal, h);
            Vector3 hu = u * (du * 0.5f), hw = w * (dw * 0.5f);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(du / tile, 0)); uv.Add(new Vector2(du / tile, dw / tile)); uv.Add(new Vector2(0, dw / tile));
            tri.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
        }
        Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
        Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
        Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
        Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
        Face(Vector3.down, Vector3.left, Vector3.forward, s.x, s.z);
        var m = new Mesh { name = "Box_" + key };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(m, meshAsset);
        meshCache[key] = m; return m;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, string mat, float tile = 2f, float rotY = 0, bool collider = true, bool shadows = true)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[mat];
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (collider) go.AddComponent<BoxCollider>().size = size;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    static GameObject Model(string file, Transform parent, Vector3 pos, float rotY, float fitHeight = 0, float uniform = 1f, bool collider = true, bool isStatic = true)
    {
        var src = Load<GameObject>("Assets/Art/Models/" + file + ".glb");
        var holder = new GameObject(file); holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos; holder.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, holder.transform);
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = src.transform.localRotation; go.transform.localScale = src.transform.localScale;
        var b = Combat.LocalBounds(go.transform, holder.transform);
        float sc = fitHeight > 0 ? fitHeight / Mathf.Max(0.001f, b.size.y) : uniform;
        go.transform.localScale = src.transform.localScale * sc;
        b = Combat.LocalBounds(go.transform, holder.transform);
        go.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        b = Combat.LocalBounds(go.transform, holder.transform);
        if (collider) { var bc = holder.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size; }
        foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
        if (isStatic) foreach (var t in holder.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        return holder;
    }

    static void Mirror(System.Action<Vector3, float, int> place, Vector3 p, float rotY)
    {
        place(p, rotY, 0);
        place(new Vector3(-p.x, p.y, -p.z), rotY + 180f, 1);
    }

    // ---------------------------------------------------------------- scene
    static void BuildScene(string sceneName, VolumeProfile profile, bool lobby)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildLighting(profile);
        BuildArena();
        var spawns = new GameObject("Spawns").transform;
        for (int i = 0; i < 4; i++)
        {
            var b = new GameObject("Blue" + i).transform; b.SetParent(spawns); b.position = new Vector3(-28.5f, 0.05f, -6f + i * 4f); b.rotation = Quaternion.Euler(0, 90, 0);
            var r = new GameObject("Red" + i).transform; r.SetParent(spawns); r.position = new Vector3(28.5f, 0.05f, 6f - i * 4f); r.rotation = Quaternion.Euler(0, 270, 0);
        }
        if (lobby)
        {
            var camGo = new GameObject("MainCamera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 42; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            var d = camGo.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.renderShadows = true;
            camGo.transform.position = new Vector3(-28.5f, 1.6f, -1.4f); camGo.transform.LookAt(new Vector3(-24.5f, 1.2f, 0));
            new GameObject("Lobby").AddComponent<LobbyController>();
        }
        else new GameObject("MatchManager").AddComponent<MatchManager>();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/" + sceneName + ".unity");
    }

    static void BuildLighting(VolumeProfile profile)
    {
        var sunGo = new GameObject("Sun");
        sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, 0.86f, 0.68f); sun.intensity = 3.6f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.4f;
        sunGo.transform.rotation = Quaternion.Euler(56f, 32f, 0f);
        var ld = sunGo.AddComponent<UniversalAdditionalLightData>();
        RenderSettings.sun = sun;
        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.05f); sky.SetFloat("_AtmosphereThickness", 1.15f); sky.SetColor("_SkyTint", new Color(0.55f, 0.6f, 0.7f)); sky.SetColor("_GroundColor", new Color(0.36f, 0.32f, 0.28f)); sky.SetFloat("_Exposure", 1.2f);
        RenderSettings.skybox = SaveMat("Sky", sky);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.82f, 0.74f, 0.64f);
        RenderSettings.ambientEquatorColor = new Color(0.6f, 0.52f, 0.43f);
        RenderSettings.ambientGroundColor = new Color(0.34f, 0.3f, 0.25f);
        var cube = Load<Cubemap>("Assets/Art/HDRI/old_depot_2k.hdr");
        if (cube != null) { RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = cube; RenderSettings.reflectionIntensity = 0.4f; }
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.008f; RenderSettings.fogColor = new Color(0.46f, 0.39f, 0.31f);
        var vgo = new GameObject("PostFX"); var vol = vgo.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = profile; vol.priority = 1;
    }

    static void BuildArena()
    {
        var arena = new GameObject("Arena").transform;
        var world = new GameObject("Structure").transform; world.SetParent(arena);
        const float W = 32f, D = 20f, H = 11f;
        // floor
        Box("Floor", world, new Vector3(0, -0.25f, 0), new Vector3(2 * W + 2, 0.5f, 2 * D + 2), "Floor", 4f);
        Box("SpawnPadBlue", world, new Vector3(-28f, 0.006f, 0), new Vector3(8f, 0.012f, 2 * D), "FloorWorn", 4f, 0, false);
        Box("SpawnPadRed", world, new Vector3(28f, 0.006f, 0), new Vector3(8f, 0.012f, 2 * D), "FloorWorn", 4f, 0, false);
        // walls
        Box("WallN", world, new Vector3(0, H / 2 + 0.5f, D + 0.3f), new Vector3(2 * W + 1.2f, H + 1f, 0.6f), "Brick", 3f);
        Box("WallS", world, new Vector3(0, H / 2 + 0.5f, -D - 0.3f), new Vector3(2 * W + 1.2f, H + 1f, 0.6f), "Brick", 3f);
        Box("WallE", world, new Vector3(W + 0.3f, H / 2 + 0.5f, 0), new Vector3(0.6f, H + 1f, 2 * D), "Brick", 3f);
        Box("WallW", world, new Vector3(-W - 0.3f, H / 2 + 0.5f, 0), new Vector3(0.6f, H + 1f, 2 * D), "Brick", 3f);
        Box("BandN", world, new Vector3(0, 0.75f, D - 0.1f), new Vector3(2 * W, 1.5f, 0.25f), "Plaster", 2.5f);
        Box("BandS", world, new Vector3(0, 0.75f, -D + 0.1f), new Vector3(2 * W, 1.5f, 0.25f), "Plaster", 2.5f);
        Box("BandE", world, new Vector3(W - 0.1f, 0.75f, 0), new Vector3(0.25f, 1.5f, 2 * D - 0.5f), "Plaster", 2.5f);
        Box("BandW", world, new Vector3(-W + 0.1f, 0.75f, 0), new Vector3(0.25f, 1.5f, 2 * D - 0.5f), "Plaster", 2.5f);
        // big roll-up doors (corrugated) on the side walls
        foreach (float x in new[] { -12f, 12f }) { Box("DoorN", world, new Vector3(x, 2.6f, D - 0.05f), new Vector3(6f, 5.2f, 0.12f), "Corrugated", 2f); Box("DoorS", world, new Vector3(-x, 2.6f, -D + 0.05f), new Vector3(6f, 5.2f, 0.12f), "Corrugated", 2f); }
        // team stripes on the end walls
        Box("StripeBlue", world, new Vector3(-W + 0.02f, 3.4f, 0), new Vector3(0.06f, 0.35f, 16f), "TeamBlue", 2f, 0, false, false);
        Box("StripeRed", world, new Vector3(W - 0.02f, 3.4f, 0), new Vector3(0.06f, 0.35f, 16f), "TeamRed", 2f, 0, false, false);
        Box("StripeBlue2", world, new Vector3(-W + 0.02f, 2.9f, 0), new Vector3(0.06f, 0.12f, 16f), "TeamBlue", 2f, 0, false, false);
        Box("StripeRed2", world, new Vector3(W - 0.02f, 2.9f, 0), new Vector3(0.06f, 0.12f, 16f), "TeamRed", 2f, 0, false, false);
        // floor paint
        foreach (float z in new[] { -3.5f, 3.5f }) Box("LaneLine", world, new Vector3(0, 0.008f, z), new Vector3(40f, 0.016f, 0.14f), "Paint", 1f, 0, false, false);
        Box("BlueLine", world, new Vector3(-23.6f, 0.008f, 0), new Vector3(0.22f, 0.016f, 2 * D - 1f), "PaintBlue", 1f, 0, false, false);
        Box("RedLine", world, new Vector3(23.6f, 0.008f, 0), new Vector3(0.22f, 0.016f, 2 * D - 1f), "PaintRed", 1f, 0, false, false);
        for (int i = -4; i <= 4; i++) Box("Hatch", world, new Vector3(0, 0.009f, i * 1.0f), new Vector3(0.8f, 0.016f, 0.25f), "Paint", 1f, 45, false, false);

        // ---- roof, trusses, skylights
        var roof = new GameObject("Roof").transform; roof.SetParent(arena);
        var mod = roof.gameObject.AddComponent<NavMeshModifier>(); mod.ignoreFromBuild = true;
        for (float x = -28; x <= 28.1f; x += 8)
        {
            Box("ColN", world, new Vector3(x, H / 2, D - 0.45f), new Vector3(0.5f, H, 0.5f), "Steel", 1f);
            Box("ColS", world, new Vector3(x, H / 2, -D + 0.45f), new Vector3(0.5f, H, 0.5f), "Steel", 1f);
            Box("TrussBottom", roof, new Vector3(x, H - 1.6f, 0), new Vector3(0.28f, 0.3f, 2 * D), "Steel", 1f);
            Box("TrussTop", roof, new Vector3(x, H - 0.1f, 0), new Vector3(0.28f, 0.3f, 2 * D), "Steel", 1f);
            for (float z = -D + 2; z <= D - 2; z += 4)
            {
                Box("TrussV", roof, new Vector3(x, H - 0.85f, z), new Vector3(0.14f, 1.5f, 0.14f), "Steel", 1f, 0, false);
                var dgo = Box("TrussD", roof, new Vector3(x, H - 0.85f, z + 2f), new Vector3(0.12f, 2.5f, 0.12f), "Steel", 1f, 0, false);
                dgo.transform.localRotation = Quaternion.Euler((z / 4) % 2 == 0 ? 53f : -53f, 0, 0);
            }
        }
        for (float z = -16; z <= 16.1f; z += 8) Box("Purlin", roof, new Vector3(0, H + 0.05f, z), new Vector3(2 * W, 0.22f, 0.22f), "Steel", 1f);
        // roof panels with skylight openings
        var skylights = new List<Vector3>();
        float[] skyX = { -20f, -4f, 4f, 20f }; float[] skyZ = { -8f, 8f };
        for (float cx = -W + 4; cx < W; cx += 8)
            for (float cz = -D + 4; cz < D; cz += 8)
            {
                bool hole = skyX.Contains(cx) && skyZ.Contains(cz);
                if (!hole) { Box("RoofPanel", roof, new Vector3(cx, H + 0.3f, cz), new Vector3(8f, 0.2f, 8f), "Roof", 4f); continue; }
                const float hx = 3f, hz = 5f; // opening size
                Box("RoofA", roof, new Vector3(cx, H + 0.3f, cz - (8 + hz) / 4f), new Vector3(8f, 0.2f, (8 - hz) / 2f), "Roof", 4f);
                Box("RoofB", roof, new Vector3(cx, H + 0.3f, cz + (8 + hz) / 4f), new Vector3(8f, 0.2f, (8 - hz) / 2f), "Roof", 4f);
                Box("RoofC", roof, new Vector3(cx - (8 + hx) / 4f, H + 0.3f, cz), new Vector3((8 - hx) / 2f, 0.2f, hz), "Roof", 4f);
                Box("RoofD", roof, new Vector3(cx + (8 + hx) / 4f, H + 0.3f, cz), new Vector3((8 - hx) / 2f, 0.2f, hz), "Roof", 4f);
                // frame
                Box("SkyFrame", roof, new Vector3(cx, H + 0.2f, cz - hz / 2), new Vector3(hx + 0.2f, 0.12f, 0.1f), "Skylight", 1f, 0, false, false);
                Box("SkyFrame", roof, new Vector3(cx, H + 0.2f, cz + hz / 2), new Vector3(hx + 0.2f, 0.12f, 0.1f), "Skylight", 1f, 0, false, false);
                for (int k = -1; k <= 1; k++) Box("SkyBar", roof, new Vector3(cx + k * 1.0f, H + 0.42f, cz), new Vector3(0.06f, 0.06f, hz), "Steel", 1f, 0, false);
                skylights.Add(new Vector3(cx, H + 0.2f, cz));
            }
        // light shafts + dust motes through the skylights
        Vector3 L = sun.transform.forward;
        var fx = new GameObject("LightShafts").transform; fx.SetParent(roof);
        foreach (var s in skylights)
        {
            var go = new GameObject("Shaft"); go.transform.SetParent(fx, false);
            go.AddComponent<MeshFilter>().sharedMesh = ShaftMesh(s, new Vector2(3f, 5f), L);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mats["Shaft"]; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            Motes(fx, s + L * (s.y / -L.y) * 0.5f, L, s.y / -L.y);
        }
        // hanging lamps with warm lights
        var lamps = new GameObject("Lamps").transform; lamps.SetParent(roof);
        foreach (float x in new[] { -24f, -12f, 0f, 12f, 24f })
            foreach (float z in new[] { -14f, 0f, 14f })
            {
                if (x == 0 && z == 0) continue;
                var lamp = Model("ph_hanging_industrial_lamp", lamps, new Vector3(x, H - 1.6f - 1.3f, z), 0, 1.3f, 1, false, true);
                var lgo = new GameObject("LampLight"); lgo.transform.SetParent(lamps, false); lgo.transform.localPosition = new Vector3(x, H - 3.4f, z);
                var l = lgo.AddComponent<Light>(); l.type = LightType.Point; l.range = 18f; l.intensity = 28f; l.color = new Color(1f, 0.76f, 0.5f); l.shadows = LightShadows.None;
                Box("Bulb", lamps, new Vector3(x, H - 3.05f, z), new Vector3(0.18f, 0.1f, 0.18f), "Bulb", 1f, 0, false, false);
            }
        // team base lights
        foreach (var (pos, col) in new[] { (new Vector3(-29.5f, 3.2f, -8f), new Color(0.35f, 0.6f, 1f)), (new Vector3(-29.5f, 3.2f, 8f), new Color(0.35f, 0.6f, 1f)), (new Vector3(29.5f, 3.2f, 8f), new Color(1f, 0.35f, 0.3f)), (new Vector3(29.5f, 3.2f, -8f), new Color(1f, 0.35f, 0.3f)) })
        {
            var lgo = new GameObject("BaseLight"); lgo.transform.SetParent(world, false); lgo.transform.position = pos;
            var l = lgo.AddComponent<Light>(); l.type = LightType.Point; l.range = 15f; l.intensity = 14f; l.color = col; l.shadows = LightShadows.None;
        }

        foreach (var (pos, col) in new[] { (new Vector3(-27.5f, 4.5f, 0f), new Color(1f, 0.8f, 0.6f)), (new Vector3(27.5f, 4.5f, 0f), new Color(1f, 0.8f, 0.6f)) })
        {
            var lgo = new GameObject("SpawnFill"); lgo.transform.SetParent(world, false); lgo.transform.position = pos;
            var l = lgo.AddComponent<Light>(); l.type = LightType.Point; l.range = 16f; l.intensity = 20f; l.color = col; l.shadows = LightShadows.None;
        }
        // ---- cover layout (point-symmetric)
        var cover = new GameObject("Cover").transform; cover.SetParent(arena);
        var cs = new Vector3(6.06f, 2.59f, 2.44f);
        string[] cA = { "ContainerBlue", "ContainerRed" }, cB = { "ContainerOrange", "ContainerOrange" }, cC = { "ContainerGreen", "ContainerGreen" };
        Mirror((p, r, s) => Container(cover, p, r, cA[s]), new Vector3(-9f, 0, 6.5f), 0);
        Mirror((p, r, s) => Container(cover, p, r, cB[s]), new Vector3(-16f, 0, -5f), 90);
        Mirror((p, r, s) => Container(cover, p, r, cC[s]), new Vector3(-16f, 2.59f, -5f), 90);
        Mirror((p, r, s) => Container(cover, p, r, cA[1 - s]), new Vector3(-21f, 0, 13.6f), 0);
        Container(cover, new Vector3(0, 0, 0), 90, "ContainerGreen");
        Mirror((p, r, s) => Model("shipping_containers", cover, p, r, 0, 1f), new Vector3(-26.5f, 0, -15.6f), 90);
        Mirror((p, r, s) => Model("forklift", cover, p, r, 2.4f), new Vector3(-6f, 0, -12f), 30);
        Mirror((p, r, s) => Model("crates_and_barrels", cover, p, r, 0, 1f), new Vector3(-11f, 0, -16.5f), 90);
        // military crate stacks
        foreach (var (p, r) in new[] { (new Vector3(-12f, 0, 1f), 15f), (new Vector3(-4.5f, 0, 4.5f), -10f), (new Vector3(-3f, 0, -7f), 80f), (new Vector3(-26f, 0, 4f), 0f) })
            Mirror((pp, rr, s) => CrateStack(cover, pp, rr), p, r);
        // plywood crates
        foreach (var (p, r, stack) in new[] { (new Vector3(-13f, 0, 12f), 0f, true), (new Vector3(-24f, 0, -7.5f), 10f, false), (new Vector3(-6f, 0, -3.5f), 0f, true), (new Vector3(-19f, 0, 8f), 25f, false) })
            Mirror((pp, rr, s) => { Box("Crate", cover, pp + new Vector3(0, 0.75f, 0), new Vector3(1.5f, 1.5f, 1.5f), "Plywood", 1.5f, rr); if (stack) { var q = Quaternion.Euler(0, rr, 0); Box("Crate", cover, pp + q * new Vector3(1.55f, 0.75f, 0), new Vector3(1.5f, 1.5f, 1.5f), "Plywood", 1.5f, rr); Box("Crate", cover, pp + q * new Vector3(0.8f, 2.05f, 0.1f), new Vector3(1.1f, 1.1f, 1.1f), "Planks", 1.1f, rr + 12); } }, p, r);
        // barrels
        foreach (var p in new[] { new Vector3(-19f, 0, 2f), new Vector3(-8f, 0, 16.5f), new Vector3(-27.5f, 0, 9.5f), new Vector3(-14.5f, 0, -12f) })
            Mirror((pp, rr, s) => { for (int k = 0; k < 3; k++) { var off = Quaternion.Euler(0, rr + k * 120, 0) * new Vector3(0.38f, 0, 0); Model("ph_barrel_03", cover, pp + off, rr + k * 50, 0.95f); } }, p, 0);
        // sandbag walls at the spawn exits
        foreach (var (p, r) in new[] { (new Vector3(-22.5f, 0, 4.5f), 90f), (new Vector3(-22.5f, 0, -4.5f), 90f), (new Vector3(-17.5f, 0, -14f), 0f) })
            Mirror((pp, rr, s) => Sandbags(cover, pp, rr, 3.2f), p, r);
        // decor
        Mirror((p, r, s) => Model("ph_portable_generator", cover, p, r, 0.75f), new Vector3(-30.2f, 0, -3f), 90);
        Mirror((p, r, s) => Model("ph_metal_jerrycan", cover, p, r, 0.5f, 1, false), new Vector3(-30.6f, 0, -1.8f), 70);
        Mirror((p, r, s) => Model("ph_metal_jerrycan", cover, p, r, 0.5f, 1, false), new Vector3(-30.5f, 0, -1.3f), 95);
        Mirror((p, r, s) => Model("ph_ammo_box", cover, p, r, 0.22f, 1, false), new Vector3(-29.8f, 0, 2.5f), 0);
        Mirror((p, r, s) => Model("ph_ammo_box", cover, p, r, 0.22f, 1, false), new Vector3(-29.6f, 0, 2.9f), 30);
        Mirror((p, r, s) => Model("ph_wooden_military_crate", cover, p, r, 0.6f), new Vector3(-30.4f, 0, 5.5f), 90);
    }

    static void Container(Transform parent, Vector3 p, float rotY, string mat)
    {
        var c = Box("Container", parent, p + new Vector3(0, 1.295f, 0), new Vector3(6.06f, 2.59f, 2.44f), mat, 2.6f, rotY);
        // frame posts + door bars
        var q = Quaternion.Euler(0, rotY, 0);
        foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
                Box("Post", parent, p + q * new Vector3(sx * 2.98f, 1.295f, sz * 1.17f), new Vector3(0.14f, 2.62f, 0.14f), "Steel", 1f, rotY, false);
        for (int k = 0; k < 4; k++) Box("DoorBar", parent, p + q * new Vector3(3.04f, 1.3f, -0.9f + k * 0.6f), new Vector3(0.05f, 2.3f, 0.05f), "SteelYellow", 1f, rotY, false);
    }

    static void CrateStack(Transform parent, Vector3 p, float rotY)
    {
        var q = Quaternion.Euler(0, rotY, 0);
        Model("ph_wooden_military_crate", parent, p + q * new Vector3(-0.66f, 0, 0), rotY, 0.62f);
        Model("ph_wooden_military_crate", parent, p + q * new Vector3(0.66f, 0, 0), rotY, 0.62f);
        Model("ph_wooden_military_crate", parent, p + q * new Vector3(0, 0, 0.62f), rotY + 3, 0.62f);
        Model("ph_wooden_military_crate", parent, p + q * new Vector3(-0.3f, 0.62f, 0.1f), rotY - 6, 0.62f);
        Model("ph_wooden_military_crate", parent, p + q * new Vector3(0.45f, 0.62f, 0.3f), rotY + 8, 0.62f);
    }

    static void Sandbags(Transform parent, Vector3 p, float rotY, float len)
    {
        var root = new GameObject("Sandbags"); root.transform.SetParent(parent, false); root.transform.localPosition = p; root.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        var mesh = Resources.GetBuiltinResource<Mesh>("New-Capsule.fbx");
        int per = Mathf.RoundToInt(len / 0.62f);
        for (int row = 0; row < 3; row++)
            for (int i = 0; i < per - (row == 2 ? 1 : 0); i++)
            {
                var b = new GameObject("Bag"); b.transform.SetParent(root.transform, false);
                float x = -len / 2 + 0.31f + i * 0.62f + (row % 2) * 0.31f;
                b.transform.localPosition = new Vector3(x, 0.14f + row * 0.26f, Random.Range(-0.03f, 0.03f));
                b.transform.localRotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(-6f, 6f), 90);
                b.transform.localScale = new Vector3(0.3f, 0.34f, 0.45f);
                b.AddComponent<MeshFilter>().sharedMesh = mesh;
                b.AddComponent<MeshRenderer>().sharedMaterial = mats["Hessian"];
                GameObjectUtility.SetStaticEditorFlags(b, StaticEditorFlags.BatchingStatic);
            }
        var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.42f, 0); bc.size = new Vector3(len, 0.84f, 0.5f);
        GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic);
    }

    static Mesh ShaftMesh(Vector3 c, Vector2 size, Vector3 L)
    {
        float t = c.y / -L.y;
        Vector3[] top = { c + new Vector3(-size.x / 2, 0, -size.y / 2), c + new Vector3(size.x / 2, 0, -size.y / 2), c + new Vector3(size.x / 2, 0, size.y / 2), c + new Vector3(-size.x / 2, 0, size.y / 2) };
        Vector3 bc = c + L * t;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = top[i], b = top[(i + 1) % 4];
            Vector3 a2 = bc + (a - c) * 1.12f, b2 = bc + (b - c) * 1.12f;
            int i0 = v.Count; v.Add(a); v.Add(b); v.Add(b2); v.Add(a2);
            uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0));
            tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
        }
        // a central diagonal sheet for depth when looking along the shaft
        { int i0 = v.Count; v.Add(top[0]); v.Add(top[2]); v.Add(bc + (top[2] - c) * 1.12f); v.Add(bc + (top[0] - c) * 1.12f); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0)); tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 }); }
        var m = new Mesh { name = "Shaft" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(m, meshAsset);
        return m;
    }

    static void Motes(Transform parent, Vector3 center, Vector3 L, float length)
    {
        var go = new GameObject("DustMotes"); go.transform.SetParent(parent, false); go.transform.position = center;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, -L);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main; main.loop = true; main.startLifetime = 9f; main.startSpeed = 0.04f; main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
        main.startColor = new Color(1f, 0.9f, 0.7f, 0.55f); main.maxParticles = 160; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = true;
        var em = ps.emission; em.rateOverTime = 14f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.6f, length * 0.9f, 4.2f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.3f;
        var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mats["Mote"]; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
    }
}
