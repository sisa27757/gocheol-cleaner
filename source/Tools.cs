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

    /*
      함수: Setup()
      하는 일: 모델 텍스처 추출과 임포트 설정, 플레이어 설정, 고정 키스토어, Bootstrap만 있는 씬 생성을 한 번에 맞춘다
      입력: 없음 출력: 없음(씬과 설정 저장)
      주의: 키스토어 파일이 없으면 예외로 멈추며, 비밀번호는 파일에서만 읽고 코드에 적지 않는다
    */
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

    /*
      함수: BuildApk()
      하는 일: Setup을 먼저 돌린 뒤 Android APK를 빌드하고 결과를 로그로 남긴다
      입력: 없음 출력: 없음(APK 파일 생성)
      주의: 빌드 실패 시 에디터를 종료 코드 2로 끝낸다
    */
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

    /*
      함수: Tools()
      하는 일: 정적 생성자. 에디터 업데이트에 ShootUpdate를 연결해 검증 스케줄이 돌게 한다
      입력: 없음 출력: 없음
      주의: 클래스가 처음 쓰일 때 한 번만 실행된다
    */
    static Tools()
    {
        EditorApplication.update += ShootUpdate;
    }

    /*
      함수: Shoot()
      하는 일: 검증 캡처를 시작한다. 빌드 타깃을 Standalone으로 바꾸고 Setup 뒤 플레이 모드를 켠다
      입력: 없음 출력: 없음
      주의: Android 타깃에서는 소프트웨어 GL 충돌 우려가 있어 타깃 전환이 먼저다
    */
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

    /*
      함수: Capture(string name)
      하는 일: 현재 화면을 HUD 포함 PNG로 저장하고 경로를 로그로 남긴다
      입력: 파일 이름 name 출력: 없음(파일 저장)
      주의: Bootstrap 인스턴스가 없으면 저장 없이 로그만 남는다
    */
    static void Capture(string name)
    {
        string path = Path.Combine(outDir, name);
        if (Bootstrap.Instance != null) Bootstrap.Instance.CaptureWithHud(path);
        Debug.Log("CAPTURE " + path);
    }

    // v9 verification: punches go through the REAL touch path
    // (Bootstrap.QueueTouch -> HandleInput), not ForcePunch/TryPunch calls.
    static int lastPlayerFrame = -1;
    /*
      함수: PunchPos()
      하는 일: 펀치 스틱 중심의 화면 좌표를 계산한다
      입력: 없음 출력: Vector2 좌표
      주의: 화면 너비·높이 비율 기준이라 해상도가 바뀌어도 같은 위치를 가리킨다
    */
    static Vector2 PunchPos() { return new Vector2(Screen.width * 0.91f, Screen.height * 0.17f); }
    /*
      함수: MovePos()
      하는 일: 이동 스틱 중심의 화면 좌표를 계산한다
      입력: 없음 출력: Vector2 좌표
      주의: 화면 너비·높이 비율 기준이라 해상도가 바뀌어도 같은 위치를 가리킨다
    */
    static Vector2 MovePos() { return new Vector2(Screen.width * 0.09f, Screen.height * 0.17f); }

    // v12 verification: device bug was HIT 65 / destroyed 0 / no HP bar /
    // magenta dust. Root cause: stripped particle shader -> Burst threw
    // between damage and destroy. All punches through the REAL touch path
    // (QueueTouch -> HandleInput). Stages: A fridge hold (user screenshot),
    // B corrupted save values, C moving at 13.8 while holding punch,
    // D press/upgrade regression.
    static int p0, h0, d0;
    static string hpSeq = ""; static int lastHp = -99;
    /*
      함수: Snap(Bootstrap b)
      하는 일: 단계 시작 시점의 펀치·명중·파괴 카운터를 저장한다
      입력: Bootstrap b 출력: 없음
      주의: Report의 증가분 계산 기준이 된다
    */
    static void Snap(Bootstrap b) { p0 = b.punchCount; h0 = b.hitCount; d0 = b.destroyed; }
    /*
      함수: Report(string name, Bootstrap b)
      하는 일: 단계 동안 늘어난 펀치·명중·파괴 수와 남은 물건, 배지, 마지막 이벤트를 로그로 남긴다
      입력: 단계 이름 name, Bootstrap b 출력: 없음(로그 출력)
      주의: Snap을 먼저 부르지 않으면 증가분이 어긋난다
    */
    static void Report(string name, Bootstrap b)
    {
        Debug.Log("V12T " + name + " punch=+" + (b.punchCount - p0) + " hit=+" + (b.hitCount - h0) +
                  " destroyed=+" + (b.destroyed - d0) + " junkLeft=" + b.JunkCount() +
                  " badge=[" + b.BadgeText() + "] last=" + b.lastEvent);
    }
    /*
      함수: TrackHp(Bootstrap b, string kind)
      하는 일: 가장 가까운 지정 종류 물건의 HP가 바뀔 때만 HP 변화 기록에 이어 붙인다
      입력: Bootstrap b, 종류 kind 출력: 없음
      주의: 같은 HP가 반복되면 기록에 중복으로 쌓이지 않는다
    */
    static void TrackHp(Bootstrap b, string kind)
    {
        int hp = b.NearestKindHp(kind);
        if (hp != lastHp) { hpSeq += "->" + hp; lastHp = hp; }
    }
    /*
      함수: ShootUpdate()
      하는 일: 프레임 스케줄에 따라 실제 터치 경로로 냉장고·통·이동 중 펀치와 프레스·강화를 검증하고 캡처와 로그를 남긴다
      입력: 없음(에디터 업데이트가 호출) 출력: 없음
      주의: 세션 플래그가 꺼져 있거나 플레이 중이 아니면 바로 돌아가고, 예외 시 종료 코드 3으로 끝낸다
    */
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
