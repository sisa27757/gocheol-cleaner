// 개발자 안내: Unity 에디터 도구 모음. 빌드와 검증에 쓰는 메뉴/함수가 들어 있다.
// 동작은 바꾸지 않고 주석만 추가했다.

using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Tools
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    public static void Setup()
    {
        // extract embedded FBX textures so materials keep their maps
        string modelsDir = "Assets/Resources/Models";
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { modelsDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;
            string texDir = modelsDir + "/Textures";
            Directory.CreateDirectory(texDir);
            try { importer.ExtractTextures(texDir); }
            catch (System.Exception e) { Debug.LogWarning("extract tex " + path + ": " + e.Message); }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.isReadable = true; // v6: runtime shatter reads mesh triangles
            importer.SaveAndReimport();
        }
        // cap texture size/compression; v7 Linear: normal maps must be
        // NormalMap type + non-sRGB, diffuse maps sRGB.
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Textures" }))
        {
            string tp = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) continue;
            bool dirty = false;
            if (ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            bool isNormal = tp.Contains("_nor.");
            var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wantType) { ti.textureType = wantType; dirty = true; }
            if (ti.sRGBTexture == isNormal) { ti.sRGBTexture = !isNormal; dirty = true; }
            if (ti.anisoLevel < 4) { ti.anisoLevel = 4; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
        AssetDatabase.Refresh();

        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
        PlayerSettings.companyName = "Study";
        PlayerSettings.productName = "Gocheol Cleaner";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.study.gocheol");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        // GLES3 first (Vulkan post/shader issues are a black-screen suspect), Vulkan fallback
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] {
            UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3,
            UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.bundleVersion = "12.0";
        PlayerSettings.Android.bundleVersionCode = 13;

        // Fixed release keystore: every build MUST use this same keystore,
        // otherwise Android rejects updates ("app not installed").
        // Keystore: keystore/gocheol.keystore (alias "gocheol").
        // Password lives only in keystore/gocheol.pass (chmod 600), never in code/chat.
        string keystorePath = Path.GetFullPath("keystore/gocheol.keystore");
        string keystorePassPath = Path.GetFullPath("keystore/gocheol.pass");
        if (!File.Exists(keystorePath) || !File.Exists(keystorePassPath))
            throw new System.Exception("Fixed keystore missing: " + keystorePath);
        string keystorePass = File.ReadAllText(keystorePassPath).Trim();
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = keystorePath;
        PlayerSettings.Android.keyaliasName = "gocheol";
        PlayerSettings.Android.keystorePass = keystorePass;
        PlayerSettings.Android.keyaliasPass = keystorePass;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Bootstrap");
        go.AddComponent<Bootstrap>();
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("SETUP DONE");
    }

    public static void BuildApk()
    {
        Setup();
        Directory.CreateDirectory("Build");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Build/gocheol-unity-v12.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD_RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors +
                  " size=" + report.summary.totalSize);
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(2);
    }

    static int frame = 0;
    static string outDir;
    static Vector3 speedStartPos;
    static float speedStartTime;

    static Tools()
    {
        EditorApplication.update += ShootUpdate;
    }

    public static void Shoot()
    {
        // play-mode capture must run on Standalone target: after an Android
        // build the editor stays on Android target and software-GL segfaults
        // in dynamic batching during CaptureWithHud.
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64);
        Setup();
        outDir = Path.GetFullPath("verify");
        Directory.CreateDirectory(outDir);
        SessionState.SetBool("gocheolShoot", true);
        SessionState.SetInt("gocheolShootFrame", 0);
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.isPlaying = true;
    }

    static void Capture(string name)
    {
        string path = Path.Combine(outDir, name);
        if (Bootstrap.Instance != null) Bootstrap.Instance.CaptureWithHud(path);
        Debug.Log("CAPTURE " + path);
    }

    // v9 verification: punches go through the REAL touch path
    // (Bootstrap.QueueTouch -> HandleInput), not ForcePunch/TryPunch calls.
    static int lastPlayerFrame = -1;
    static Vector2 PunchPos() { return new Vector2(Screen.width * 0.91f, Screen.height * 0.17f); }
    static Vector2 MovePos() { return new Vector2(Screen.width * 0.09f, Screen.height * 0.17f); }

    // v12 verification: device bug was HIT 65 / destroyed 0 / no HP bar /
    // magenta dust. Root cause: stripped particle shader -> Burst threw
    // between damage and destroy. All punches through the REAL touch path
    // (QueueTouch -> HandleInput). Stages: A fridge hold (user screenshot),
    // B corrupted save values, C moving at 13.8 while holding punch,
    // D press/upgrade regression.
    static int p0, h0, d0;
    static string hpSeq = ""; static int lastHp = -99;
    static void Snap(Bootstrap b) { p0 = b.punchCount; h0 = b.hitCount; d0 = b.destroyed; }
    static void Report(string name, Bootstrap b)
    {
        Debug.Log("V12T " + name + " punch=+" + (b.punchCount - p0) + " hit=+" + (b.hitCount - h0) +
                  " destroyed=+" + (b.destroyed - d0) + " junkLeft=" + b.JunkCount() +
                  " badge=[" + b.BadgeText() + "] last=" + b.lastEvent);
    }
    static void TrackHp(Bootstrap b, string kind)
    {
        int hp = b.NearestKindHp(kind);
        if (hp != lastHp) { hpSeq += "->" + hp; lastHp = hp; }
    }
    static void ShootUpdate()
    {
        if (!SessionState.GetBool("gocheolShoot", false)) return;
        if (!EditorApplication.isPlaying) return;
        if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("verify");
        frame = SessionState.GetInt("gocheolShootFrame", 0) + 1;
        SessionState.SetInt("gocheolShootFrame", frame);
        var b = Bootstrap.Instance;
        if (b == null) return;
        if (!b.loadingDone) { SessionState.SetInt("gocheolShootFrame", 0); return; }
        if (b.playerFrame == lastPlayerFrame) { SessionState.SetInt("gocheolShootFrame", frame - 1); return; }
        lastPlayerFrame = b.playerFrame;
        try
        {
            if (frame == 10)
            {
                b.ResetProgress();
                b.SetDayPhase(0.10f);
                b.helpersFrozen = true;
                b.touchInjectionActive = true;
                Debug.Log("V12 junk=" + b.JunkCount() + " centerJunk=" + b.CenterJunkCount() +
                          " perimeter=" + b.PerimeterCount() + " sounds=" + b.SoundsReady() +
                          " dmg=" + b.punchDamage + " particleShaderOk=" + b.ParticleShaderOk() +
                          " screen=" + Screen.width + "x" + Screen.height);
            }
            else if (frame == 25)
            {
                b.Teleport(0, -7, 0, 3);
                Capture("unity-v12-start-780x360.png");
            }
            // A: fridge hold, exactly the user screenshot situation
            else if (frame == 40)
            {
                bool ok = b.AimAtKindLevel("fridge", 0.8f); Snap(b);
                lastHp = b.NearestKindHp("fridge"); hpSeq = "" + lastHp;
                Debug.Log("V12T A-FRIDGE aim=" + ok + " hp=" + lastHp + " left=" + b.KindCount("fridge"));
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame > 40 && frame < 130)
            {
                b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
                TrackHp(b, "fridge");
                if (frame == 55) Capture("unity-v12-fridge-punch-780x360.png");
            }
            else if (frame == 130)
            {
                b.QueueTouch(7, PunchPos(), TouchPhase.Ended);
                Debug.Log("V12T A-FRIDGE hpSeq=" + hpSeq + " left=" + b.KindCount("fridge"));
                Report("A-FRIDGE hold", b);
                Capture("unity-v12-fridge-after-780x360.png");
            }
            // B: corrupted save (negative punch upgrade etc.) then barrel hold
            else if (frame == 145)
            {
                PlayerPrefs.SetInt("g3_scrap", -50);
                PlayerPrefs.SetInt("g3_cube", -3);
                PlayerPrefs.SetFloat("g3_energy", 99f);
                PlayerPrefs.SetInt("g3_destroyed", -7);
                PlayerPrefs.SetInt("g3_upPunch", -99);
                PlayerPrefs.SetInt("g3_upSpeed", 999);
                PlayerPrefs.SetInt("g3_upMagnet", -5);
                PlayerPrefs.Save();
                b.LoadProgress();
                Debug.Log("V12T B-CORRUPT afterLoad dmg=" + b.punchDamage + " upPunch=" + b.upPunch +
                          " speed=" + b.moveSpeed.ToString("0.0") + " magnet=" + b.magnetRadius.ToString("0.0") +
                          " scrap=" + b.scrapCount + " energy=" + b.energy.ToString("0.00"));
                bool ok = b.AimAtKindLevel("barrel", 0.6f); Snap(b);
                lastHp = b.NearestKindHp("barrel"); hpSeq = "" + lastHp;
                Debug.Log("V12T B-BARREL aim=" + ok + " hp=" + lastHp);
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame > 145 && frame < 215)
            {
                b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
                TrackHp(b, "barrel");
            }
            else if (frame == 215)
            {
                b.QueueTouch(7, PunchPos(), TouchPhase.Ended);
                Debug.Log("V12T B-BARREL hpSeq=" + hpSeq);
                Report("B-CORRUPT barrel hold", b);
                b.ResetProgress();
                Debug.Log("V12T B reset dmg=" + b.punchDamage + " speed=" + b.moveSpeed.ToString("0.0"));
            }
            // C: move forward at full speed while holding punch into a cluster
            else if (frame == 230)
            {
                bool ok = b.AimAtKindLevel("container", 2.5f); Snap(b);
                Debug.Log("V12T C-MOVE aim=" + ok + " pos=" + b.PlayerPos());
                b.QueueTouch(3, MovePos() + new Vector2(0, Screen.height * 0.11f), TouchPhase.Began);
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame > 230 && frame < 380)
            {
                b.QueueTouch(3, MovePos() + new Vector2(0, Screen.height * 0.11f), TouchPhase.Stationary);
                b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
                if (frame == 320) Capture("unity-v12-move-punch-780x360.png");
            }
            else if (frame == 380)
            {
                b.QueueTouch(3, MovePos(), TouchPhase.Ended);
                b.QueueTouch(7, PunchPos(), TouchPhase.Ended);
                Report("C-MOVE hold", b);
            }
            // D: press / upgrade regression
            else if (frame == 400)
            {
                b.touchInjectionActive = false;
                b.helpersFrozen = false;
                b.SimulatePickups(3f);
                b.scrapCount += 10;
                b.Teleport(-6.5f, 3.2f, 0, 6);
                Debug.Log("V12 scrap after collect=" + b.scrapCount + " destroyed=" + b.destroyed);
            }
            else if (frame == 425)
            {
                b.SimulatePress();
                Debug.Log("V12 after scrap press cube=" + b.cubeCount + " scrap=" + b.scrapCount);
            }
            else if (frame == 450)
            {
                b.Teleport(6.5f, 3.2f, 0, 6);
                b.SimulatePress();
                b.scrapCount += 10;
                bool okUp = b.BuyUpgrade(0);
                b.SaveProgress();
                Debug.Log("SIM12 destroyed=" + b.destroyed + " junkLeft=" + b.JunkCount() +
                          " centerJunk=" + b.CenterJunkCount() + " perimeterLeft=" + b.PerimeterCount() +
                          " punch=" + b.punchCount + " hit=" + b.hitCount + " upgrade=" + okUp +
                          " dmg=" + b.punchDamage + " energy=" + b.energy.ToString("0.00") +
                          " badge=[" + b.BadgeText() + "] last=" + b.lastEvent);
            }
            else if (frame > 490)
            {
                SessionState.SetBool("gocheolShoot", false);
                EditorApplication.isPlaying = false;
                EditorApplication.Exit(0);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("SHOOT ERROR " + e);
            EditorApplication.Exit(3);
        }
    }
}
