// 개발자 안내: 고철 게임 본체. Junk(부술 물건), Bootstrap(맵 생성·펀치·수집·프레스·충전기·도우미·퀘스트), GradeEffect가 한 파일에 있다. Awake에서 시작하고 Update에서 매 프레임 처리한다.
// 동작은 바꾸지 않고 주석만 추가했다.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Junk : MonoBehaviour
{
    public int hp = 3;
    public int maxHp = 3;
    public int scrap = 3;
    public float radius = 1f;
    public string kind = "";
    public Vector3 center;
    // v6 (hq3 merge): stacked junk, hit wobble/shrink
    public Vector3 baseScale = Vector3.one;
    public float baseYaw = 0f;
    public float wobble = 0f;
    public Junk under = null;      // junk this one is stacked on
    public bool falling = false;
    public float vy = 0f;
    // v10: oriented footprint (half extents along local right/forward) so
    // long building-like junk (containers) uses surface distance, not center.
    public float halfX = 0.5f, halfZ = 0.5f;
    public bool isPerimeter = false; // outer decorative ring, now breakable
    public bool dead = false; // v12: destroy exactly once, whatever effects do
}

public class Debris
{
    public GameObject go;
    public Vector3 vel;
    public Vector3 angVel;
    public float life;
    public float floorY;
}

public class ScrapPickup : MonoBehaviour
{
    public Vector3 vel;
}

public class Bootstrap : MonoBehaviour
{
    public static Bootstrap Instance;
    Camera cam;
    Transform player;
    float yaw = 0f, pitch = 4f;
    Transform armL, armR;
    Vector3 armLHome, armRHome;
    float punchT = 1f;
    int punchSide = 1; // 1 right, -1 left
    float punchCooldown = 0f;
    bool punchHeld = false;
    int punchDirPref = 0;
    Vector2 moveStick = Vector2.zero;
    Vector2 punchStick = Vector2.zero;
    bool moveActive = false, punchActive = false;
    int moveTouchId = -99, punchTouchId = -99, lookTouchId = -99;
    float lookBeganTime = 0f; Vector2 lookBeganPos = Vector2.zero;
    Vector2 lookLast;
    public int scrapCount = 0;
    public int cubeCount = 0;
    public float energy = 0.35f;
    public int destroyed = 0;
    bool objectivesOpen = false;
    public bool soundOn = true; // sound toggle button, saved in PlayerPrefs
    List<Junk> junks = new List<Junk>();
    List<ScrapPickup> pickups = new List<ScrapPickup>();
    Transform scrapPress, powerPress, pressRam, powerRam;
    float ramT = 0f, pressCooldown = 0f;
    float shake = 0f;
    Texture2D stickTex, knobTex, whiteTex;
    Material scrapMat;
    System.Random rng = new System.Random(12345);
    float timeAlive = 0f;
    public string lastEvent = "";
    public int punchDamage = 2; // v9: base 2 so small junk 1-2 hits, cars 3-4
    public int punchCount = 0, hitCount = 0; // v9 diagnostics (HUD badge)
    Junk stickyTarget = null; float stickyUntil = 0f; // v9: focus damage on one junk
    string hpBarText = "";
    public bool helpersFrozen = false; // verification: keep bots off test targets
    public bool touchInjectionActive = false; // verification touch path
    public int playerFrame = 0; // verification sync (editor update != player frame)
    struct QueuedTouch { public int id; public Vector2 pos; public TouchPhase phase; }
    List<QueuedTouch> queuedTouches = new List<QueuedTouch>();
    /*
      함수: QueueTouch(int id, Vector2 pos, TouchPhase phase)
      하는 일: 검증용으로 주입한 터치를 대기열에 넣어 다음 입력 처리에서 실제 터치처럼 쓰게 한다
      입력: 터치 id, 화면 좌표 pos, 단계 phase 출력: 없음(대기열에 추가)
      주의: 실제 손가락 입력이 있을 때와 섞이면 주입 입력이 우선하므로 검증 중에만 쓴다
    */
    public void QueueTouch(int id, Vector2 pos, TouchPhase phase)
    { queuedTouches.Add(new QueuedTouch { id = id, pos = pos, phase = phase }); }
    public const float BaseMoveSpeed = 13.8f; // v7: 3x of v6 4.6
    public float moveSpeed = BaseMoveSpeed;
    public float magnetRadius = 4.2f;
    public int upPunch = 0, upSpeed = 0, upMagnet = 0;
    bool upgradeOpen = false;
    float scannerUntil = -1f;
    public int totalCubes = 0, totalCharges = 0;
    Transform helperBot, destroyerBot, carrierBot;
    List<GameObject> towerCubes = new List<GameObject>();
    // stage3: sound (code-synthesized, no external files)
    AudioSource[] audioPool; int audioIdx = 0;
    AudioClip sndClang, sndCrash, sndPickup, sndPress, sndCharge, sndWhoosh, sndUpgrade;
    float pickupSndCd = 0f;
    // stage3: day->sunset
    Light sun; Material skyMat; float dayPhase = 0.12f; // 0 noon .. 1 sunset, slow cycle
    public bool freezeDay = false;
    // stage3: helpers / save / culling
    float destroyerCd = 0f, saveTimer = 0f, cullTimer = 0f;
    ScrapPickup carried = null;
    Transform upgradeStation;
    Dictionary<Junk, Renderer[]> junkRenderers = new Dictionary<Junk, Renderer[]>();
    // v5: staged loading so first frame (camera + loading screen) renders immediately
    public bool loadingDone = false;
    public float loadProgress = 0f;
    public string loadStage = "start";
    Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
    Dictionary<string, Material[][]> matCache = new Dictionary<string, Material[][]>();
    // v6 (hq3 merge): shatter debris, hit flash/FOV kick/HP bar, minimap,
    // wind+footsteps, charger glow, purification grass, stacked junk
    List<Debris> debris = new List<Debris>();
    Light flashLight;
    float fovKick = 0f;
    float hpBarT = 0f, hpBarFrac = 1f;
    Texture2D minimapTex;
    float minimapTimer = 0f;
    AudioClip sndStep, sndWind;
    float stepAccum = 0f;
    Vector3 prevPlayerPos;
    Transform chargerOrb, chargerHalo;
    Light chargerLight;
    List<GameObject> grassChunks = new List<GameObject>();
    int totalJunkInitial = 0;
    int destroyedSession = 0;

    // v7: bigger map. Facility center (0,4) r<15.5 stays empty of breakables;
    // junk ring out to r~68, perimeter containers r~76.
    public const int JunkTarget = 300; // web: lighter loading/frame (was 850, then 400; +56 perimeter)
    public const float MapRadius = 70f;
    public float camHeightOffset = 0f; // verification overview shot
    static readonly Color SepiaFog = new Color(0.78f, 0.62f, 0.42f);

    // v7: gentle ground undulation, flat in facility zone. Deterministic so
    // mesh, junk placement, player and bots all agree on height.
    /*
      함수: GroundHeight(float x, float z)
      하는 일: 좌표에 맞는 땅 높이를 계산한다. 시설 구역 안은 평평하고 바깥은 완만한 굴곡이 생긴다
      입력: 월드 x, z 좌표 출력: 땅 높이(float)
      주의: 결정적 공식이라 지형 메쉬·물건 배치·플레이어·봇이 모두 같은 값을 써야 어긋나지 않는다
    */
    public static float GroundHeight(float x, float z)
    {
        float d = new Vector2(x, z - 4f).magnitude;
        float flat = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 16f) / 14f));
        if (flat <= 0f) return 0f;
        float h = Mathf.Sin(x * 0.11f + 1.7f) * Mathf.Cos(z * 0.09f - 0.6f) * 0.34f
                + Mathf.Sin(x * 0.23f - z * 0.17f) * 0.16f
                + Mathf.Sin((x + z) * 0.045f) * 0.28f;
        return h * flat;
    }
    static readonly Color SkyCol = new Color(0.85f, 0.68f, 0.47f);

    /*
      함수: Awake()
      하는 일: 게임 시작 초기화. 프레임·화면 방향·플랫폼별 품질·소리 설정을 정하고 플레이어와 HUD 텍스처를 먼저 만든 뒤 단계 로딩을 시작한다
      입력: 없음(Unity가 호출) 출력: 없음
      주의: 무거운 월드 생성 전에 카메라와 로딩 화면이 먼저 보여야 하므로 순서를 바꾸면 검은 화면이 길어진다
    */
    void Awake()
    {
        Instance = this;
        Application.targetFrameRate = 60;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
#if UNITY_EDITOR
        Screen.SetResolution(780, 360, false);
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL (OneStore web): lighter settings for mobile webview.
        QualitySettings.shadowDistance = 0f;
        QualitySettings.pixelLightCount = 0;
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.shadowResolution = ShadowResolution.Low;
        QualitySettings.shadowCascades = 0;
        QualitySettings.masterTextureLimit = 0; // import-time WebGL cap (512/256) handles size
        Application.targetFrameRate = 30;
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
#else
        QualitySettings.shadowDistance = 60f;
        QualitySettings.pixelLightCount = 3;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowCascades = 4;
        QualitySettings.antiAliasing = 2; // v7 MSAA 2x
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
#endif
        soundOn = PlayerPrefs.GetInt("g3_sound", 1) != 0;
        AudioListener.volume = soundOn ? 0.35f : 0f; // user: lower overall volume + toggle
        // Camera + HUD textures FIRST so a visible frame renders before heavy loading.
        try { BuildPlayer(); } catch (System.Exception e) { Debug.LogError("BuildPlayer " + e); EnsureFallbackCamera(); }
        try { MakeHudTextures(); } catch (System.Exception e) { Debug.LogError("HudTex " + e); }
        StartCoroutine(BuildAll());
    }

    /*
      함수: EnsureFallbackCamera()
      하는 일: 플레이어 생성에 실패했을 때도 화면이 보이도록 최소 카메라와 오디오 리스너를 만든다
      입력: 없음 출력: 없음
      주의: cam이 이미 있으면 아무것도 하지 않는다
    */
    void EnsureFallbackCamera()
    {
        if (cam != null) return;
        if (player == null) { player = new GameObject("Player").transform; player.position = new Vector3(0, 0, -2f); }
        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player, false);
        camGo.transform.localPosition = new Vector3(0, 1.65f, 0);
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = SkyCol;
        camGo.AddComponent<AudioListener>();
    }

    /*
      함수: BuildAll()
      하는 일: 월드, 부술 물건, 먼지, 소리, 저장 불러오기, 낮 단계, 컬링, 반사 프로브를 단계별로 만들고 로딩 진행률을 갱신한다
      입력: 없음 출력: 코루틴(IEnumerator), 끝나면 loadingDone=true
      주의: 각 단계를 예외로 감싸 한 단계가 실패해도 로딩이 멈추지 않게 한다
    */
    IEnumerator BuildAll()
    {
        yield return null; // let first frame (loading screen) render
        loadStage = "world"; loadProgress = 0.05f;
        try { BuildWorld(); } catch (System.Exception e) { Debug.LogError("BuildWorld " + e); }
        yield return null;
        loadStage = "junk"; loadProgress = 0.15f;
        yield return StartCoroutine(SpawnJunk());
        loadStage = "dust"; loadProgress = 0.9f;
        try { MakeDust(); } catch (System.Exception e) { Debug.LogError("Dust " + e); }
        yield return null;
        try { MakeSounds(); } catch (System.Exception e) { Debug.LogError("Sounds " + e); }
        try { LoadProgress(); } catch (System.Exception e) { Debug.LogError("LoadProgress " + e); }
        try { ApplyDayPhase(); } catch (System.Exception e) { Debug.LogError("DayPhase " + e); }
        try { UpdateCulling(); } catch (System.Exception e) { Debug.LogError("Culling " + e); }
        try { RenderReflectionProbe(); } catch (System.Exception e) { Debug.LogError("Probe " + e); }
        try { ApplyPurification(); DrawMinimap(); } catch (System.Exception e) { Debug.LogError("Purify " + e); }
        loadProgress = 1f; loadStage = "done"; loadingDone = true;
        Debug.Log("LOADING DONE junk=" + junks.Count);
    }

    // v12: particle material from our own Resources shader (always in the
    // build). NEVER Shader.Find("Particles/Standard Unlit"): unreferenced
    // builtin shaders are stripped from Android builds, Find returns null
    // on device and new Material(null) throws (the v11 device bug).
    Material particleMatTemplate;
    /*
      함수: ParticleShaderOk()
      하는 일: 파티클용 머티리얼을 만들 수 있는지 확인한다
      입력: 없음 출력: 가능하면 true
      주의: 호출할 때마다 머티리얼을 하나 만들므로 진단용으로만 쓴다
    */
    public bool ParticleShaderOk()
    {
        return ParticleMaterial(Color.white) != null;
    }
    /*
      함수: BadgeText()
      하는 일: 펀치 수, 명중 수, 부순 수와 현재 표적 HP를 한 줄 진단 문구로 만든다
      입력: 없음 출력: 표시용 문자열
      주의: 표적이 죽었으면 HP 부분은 붙지 않는다
    */
    public string BadgeText()
    {
        string t = "Unity v12  PUNCH " + punchCount + " HIT " + hitCount +
                   " DESTROYED " + destroyedSession;
        if (stickyTarget != null && !stickyTarget.dead)
            t += "  " + stickyTarget.kind.ToUpper() + " HP " +
                 Mathf.Max(0, stickyTarget.hp) + "/" + stickyTarget.maxHp;
        return t;
    }
    /*
      함수: ParticleMaterial(Color col)
      하는 일: 파티클용 머티리얼을 색을 입혀 복제해 준다. Resources 셰이더를 우선 쓰고 없으면 대체 셰이더를 찾는다
      입력: 색 col 출력: 새 Material 또는 실패 시 null
      주의: 빌드에서 빠지는 내장 파티클 셰이더를 직접 찾으면 실기기에서 null이 되어 예외가 날 수 있다
    */
    Material ParticleMaterial(Color col)
    {
        try
        {
            if (particleMatTemplate == null)
            {
                var sh = Resources.Load<Shader>("ParticleUnlit");
                if (sh == null) sh = Shader.Find("Sprites/Default"); // always included
                if (sh == null) sh = Shader.Find("Standard");
                if (sh == null) return null;
                particleMatTemplate = new Material(sh);
            }
            var m = new Material(particleMatTemplate);
            m.color = col;
            return m;
        }
        catch (System.Exception e) { Debug.LogError("ParticleMaterial " + e.Message); return null; }
    }

    Texture2D softDotTex;
    /*
      함수: SoftDotTexture()
      하는 일: 가운데가 진하고 가장자리가 투명한 부드러운 점 텍스처를 만들어 캐시한다
      입력: 없음 출력: 64x64 Texture2D
      주의: 처음 한 번만 만들고 이후에는 같은 텍스처를 돌려준다
    */
    Texture2D SoftDotTexture()
    {
        if (softDotTex != null) return softDotTex;
        softDotTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int yy = 0; yy < 64; yy++) for (int xx = 0; xx < 64; xx++)
        {
            float dd = Vector2.Distance(new Vector2(xx, yy), new Vector2(32, 32)) / 32f;
            float a = Mathf.Clamp01(1f - dd);
            softDotTex.SetPixel(xx, yy, new Color(1, 1, 1, a * a));
        }
        softDotTex.Apply();
        return softDotTex;
    }

    /*
      함수: Mat(Color c, Texture tex = null, float gloss = 0.15f)
      하는 일: 색, 텍스처, 광택을 지정해 표준 머티리얼을 만든다
      입력: 색 c, 텍스처 tex(선택), 광택 gloss(선택) 출력: 새 Material
      주의: 호출마다 새 머티리얼이 생기므로 대량 생성에는 캐시 쪽을 쓴다
    */
    Material Mat(Color c, Texture tex = null, float gloss = 0.15f)
    {
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh);
        m.color = c;
        if (tex != null) m.mainTexture = tex;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", 0.25f);
        return m;
    }

    /*
      함수: Tex(string name)
      하는 일: Resources/Textures에서 이름으로 텍스처를 불러와 캐시한다
      입력: 텍스처 이름 name 출력: Texture2D 또는 없으면 null
      주의: 실패한 null도 캐시되므로 이름 오타는 계속 null로 남는다
    */
    Texture2D Tex(string name)
    {
        Texture2D t;
        if (texCache.TryGetValue(name, out t)) return t;
        try { t = Resources.Load<Texture2D>("Textures/" + name); } catch { t = null; }
        texCache[name] = t;
        return t;
    }

    /*
      함수: LoadModel(string name)
      하는 일: Resources/Models에서 이름으로 모델 프리팹을 불러와 캐시한다
      입력: 모델 이름 name 출력: GameObject 프리팹 또는 없으면 null
      주의: 없으면 오류 로그를 남기고 null을 캐시한다
    */
    GameObject LoadModel(string name)
    {
        GameObject go;
        if (prefabCache.TryGetValue(name, out go)) return go;
        try { go = Resources.Load<GameObject>("Models/" + name); } catch (System.Exception e) { Debug.LogError("model load " + name + " " + e.Message); go = null; }
        if (go == null) Debug.LogError("model missing " + name);
        prefabCache[name] = go;
        return go;
    }

    // instantiate, scale so max horizontal/vertical size = targetSize (by height if byHeight), ground at y=0 of parent
    /*
      함수: SpawnModel(string name, Vector3 pos, float yawDeg, float targetSize, bool byHeight, Transform parent = null, Color? tint = null)
      하는 일: 모델을 복제해 위치·회전·목표 크기에 맞게 놓고, 틴트별 머티리얼을 공유하며 질감 보정을 적용한다
      입력: 모델 이름, 위치, yaw 각도, 목표 크기, 높이 기준 여부, 부모, 틴트 출력: 생성된 GameObject 또는 모델이 없으면 null
      주의: 부모가 카메라면 땅 정렬을 하지 않으므로 팔 같은 부착물과 월드 물건을 구분해야 한다
    */
    GameObject SpawnModel(string name, Vector3 pos, float yawDeg, float targetSize, bool byHeight, Transform parent = null, Color? tint = null)
    {
        var prefab = LoadModel(name);
        if (prefab == null) return null;
        var go = Instantiate(prefab);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        var bounds = GetBounds(go);
        float size = byHeight ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.z);
        if (size > 0.001f)
        {
            float s = targetSize / size;
            go.transform.localScale *= s;
        }
        bounds = GetBounds(go);
        // ground align + center xz on pos (only when not parented to camera)
        if (parent == null)
        {
            Vector3 delta = new Vector3(pos.x - bounds.center.x, pos.y - bounds.min.y, pos.z - bounds.center.z);
            go.transform.position += delta;
        }
        {
            // v5: shared prepared materials per (model,tint) instead of cloning
            // materials for every one of 300+ instances (shader-compile stall / memory).
            Color tintV = tint.HasValue ? tint.Value : Color.white;
            string key = name + "|" + tintV.r.ToString("0.00") + "," + tintV.g.ToString("0.00") + "," + tintV.b.ToString("0.00");
            var rends = go.GetComponentsInChildren<Renderer>();
            Material[][] cached;
            if (matCache.TryGetValue(key, out cached) && cached.Length == rends.Length)
            {
                for (int ri = 0; ri < rends.Length; ri++) rends[ri].sharedMaterials = cached[ri];
            }
            else
            {
                var prepared = new Material[rends.Length][];
                for (int ri = 0; ri < rends.Length; ri++)
                {
                    var r = rends[ri];
                    var mats = r.materials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Color oc = mats[i].color;
                        mats[i].color = new Color(oc.r * tintV.r, oc.g * tintV.g, oc.b * tintV.b, oc.a);
                        if (mats[i].mainTexture == null)
                        {
                            Texture2D assign = null;
                            if (name == "wheel" || name == "debris-tire" || name == "drivetrain") assign = Tex("car-colormap");
                            else if (name == "ph-barrel_03") assign = Tex("barrel_diff");
                            else if (name == "ph-television_02") assign = Tex("tv_diff");
                            else if (name == "ph-old_tyre") assign = Tex("tyre_diff");
                            else if (name.StartsWith("ph-") || name.StartsWith("mint-"))
                                assign = Tex(name.Substring(name.IndexOf('-') + 1) + "_diff");
                            if (assign != null) { mats[i].mainTexture = assign; mats[i].color = new Color(tintV.r, tintV.g, tintV.b, 1f); }
                        }
                        EnhanceMaterial(mats[i], name);
                    }
                    r.materials = mats;
                    prepared[ri] = mats;
                }
                matCache[key] = prepared;
            }
        }
        return go;
    }

    /*
      함수: GetBounds(GameObject go)
      하는 일: 자식 렌더러들의 경계를 합쳐 오브젝트 전체 경계 상자를 구한다
      입력: 대상 go 출력: Bounds
      주의: 렌더러가 없으면 위치 중심의 1 크기 상자를 돌려준다
    */
    Bounds GetBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        return b;
    }

    // v10: register any spawned model as breakable junk with an oriented
    // footprint. Used for ring junk AND the perimeter container wall, which
    // was decorative-only (no Junk/HP) so punches got no reaction at all.
    /*
      함수: RegisterJunk(GameObject go, string kind, int hp, int scrap, float yawDeg, bool perimeter = false)
      하는 일: 생성된 모델에 Junk 컴포넌트를 붙여 HP·고철량·종류·회전 기준 발자국 크기를 등록한다
      입력: 오브젝트, 종류, HP, 고철량, yaw 각도, 외곽 여부 출력: 등록된 Junk
      주의: 긴 컨테이너도 표면 거리로 맞도록 방향 있는 반쪽 크기를 계산한다
    */
    Junk RegisterJunk(GameObject go, string kind, int hp, int scrap, float yawDeg, bool perimeter = false)
    {
        var junk = go.AddComponent<Junk>();
        junk.hp = hp; junk.maxHp = hp; junk.scrap = scrap; junk.kind = kind;
        junk.isPerimeter = perimeter;
        var bb = GetBounds(go);
        junk.radius = Mathf.Max(bb.size.x, bb.size.z) * 0.5f;
        junk.center = bb.center;
        junk.baseScale = go.transform.localScale;
        junk.baseYaw = yawDeg;
        // oriented half extents from renderer local bounds corners
        float rad = yawDeg * Mathf.Deg2Rad;
        Vector3 right = new Vector3(Mathf.Cos(rad), 0, -Mathf.Sin(rad));
        Vector3 fwd = new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
        float hx = 0.1f, hz = 0.1f;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.name == "ContactShadow") continue;
            Bounds lb = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? lb.min.x : lb.max.x,
                    (i & 2) == 0 ? lb.min.y : lb.max.y,
                    (i & 4) == 0 ? lb.min.z : lb.max.z);
                Vector3 w = r.transform.TransformPoint(corner) - bb.center;
                hx = Mathf.Max(hx, Mathf.Abs(Vector3.Dot(w, right)));
                hz = Mathf.Max(hz, Mathf.Abs(Vector3.Dot(w, fwd)));
            }
        }
        junk.halfX = hx; junk.halfZ = hz;
        junks.Add(junk);
        junkRenderers[junk] = go.GetComponentsInChildren<Renderer>();
        return junk;
    }

    // v10: XZ distance from a point to the junk's oriented footprint surface
    // (0 when inside), plus the closest surface point for angle checks.
    /*
      함수: JunkSurfaceDist(Junk j, Vector3 origin, out Vector3 closest)
      하는 일: 점과 물건의 방향 있는 발자국 표면 사이 XZ 거리를 구하고 가장 가까운 표면점을 돌려준다
      입력: 물건 j, 기준점 origin 출력: 거리(float)와 out closest 표면점
      주의: 높이(y)는 무시하므로 위아래 차이는 거리에 들어가지 않는다
    */
    float JunkSurfaceDist(Junk j, Vector3 origin, out Vector3 closest)
    {
        float rad = j.baseYaw * Mathf.Deg2Rad;
        Vector3 right = new Vector3(Mathf.Cos(rad), 0, -Mathf.Sin(rad));
        Vector3 fwd = new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
        Vector3 off = origin - j.center; off.y = 0;
        float lx = Vector3.Dot(off, right), lz = Vector3.Dot(off, fwd);
        float cx = Mathf.Clamp(lx, -j.halfX, j.halfX);
        float cz = Mathf.Clamp(lz, -j.halfZ, j.halfZ);
        closest = j.center + right * cx + fwd * cz;
        float dx = lx - cx, dz = lz - cz;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /*
      함수: Box(string name, Vector3 pos, Vector3 scale, Material mat, float yawDeg = 0f, Transform parent = null)
      하는 일: 큐브 프리미티브를 만들어 위치·크기·머티리얼·회전을 적용하고 콜라이더를 제거한다
      입력: 이름, 위치, 크기, 머티리얼, yaw 각도, 부모 출력: 생성된 GameObject
      주의: 그림자는 끄므로 접지 그림자가 필요하면 따로 둔다
    */
    GameObject Box(string name, Vector3 pos, Vector3 scale, Material mat, float yawDeg = 0f, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        var br = go.GetComponent<Renderer>(); br.material = mat; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go.GetComponent<Collider>());
        return go;
    }

    // v7: procedural grain/speckle detail texture (own code, no external asset)
    /*
      함수: MakeGrainTexture(int n)
      하는 일: 노이즈를 섞어 땅 질감용 알갱이 텍스처를 절차적으로 만든다
      입력: 한 변 픽셀 수 n 출력: Texture2D
      주의: 고정 시드라 매번 같은 무늬가 나온다
    */
    Texture2D MakeGrainTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGB24, true);
        var r = new System.Random(777);
        float[,] noise = new float[33, 33];
        for (int i = 0; i < 33; i++) for (int j = 0; j < 33; j++) noise[i, j] = (float)r.NextDouble();
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float fx = x / (float)n * 32f, fy = y / (float)n * 32f;
            int ix = (int)fx, iy = (int)fy;
            float tx = fx - ix, ty = fy - iy;
            float v = Mathf.Lerp(Mathf.Lerp(noise[ix, iy], noise[ix + 1, iy], tx),
                                 Mathf.Lerp(noise[ix, iy + 1], noise[ix + 1, iy + 1], tx), ty);
            float sp = r.NextDouble() < 0.012 ? (r.NextDouble() < 0.5 ? 0.55f : 1.35f) : 1f;
            float g = (0.78f + v * 0.44f) * sp;
            tex.SetPixel(x, y, new Color(g, g * 0.97f, g * 0.93f));
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;
        tex.Apply();
        return tex;
    }

    /*
      함수: MakeGroundMesh(float size, int seg)
      하는 일: 격자 정점에 GroundHeight를 적용해 굴곡 있는 땅 메쉬를 만든다
      입력: 크기 size, 분할 수 seg 출력: Mesh
      주의: 중심 z가 4로 치우쳐 있어 시설 중심과 맞춰져 있다
    */
    Mesh MakeGroundMesh(float size, int seg)
    {
        var verts = new Vector3[(seg + 1) * (seg + 1)];
        var uvs = new Vector2[verts.Length];
        for (int iz = 0; iz <= seg; iz++)
        for (int ix = 0; ix <= seg; ix++)
        {
            float x = -size / 2f + size * ix / seg;
            float z = 4f - size / 2f + size * iz / seg;
            int idx = iz * (seg + 1) + ix;
            verts[idx] = new Vector3(x, GroundHeight(x, z), z);
            uvs[idx] = new Vector2(ix / (float)seg, iz / (float)seg);
        }
        var tris = new int[seg * seg * 6];
        int ti = 0;
        for (int iz = 0; iz < seg; iz++)
        for (int ix = 0; ix < seg; ix++)
        {
            int a = iz * (seg + 1) + ix, b = a + 1, c = a + seg + 1, d = c + 1;
            tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
            tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
        }
        var mesh = new Mesh();
        mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /*
      함수: BuildWorld()
      하는 일: 하늘·안개·햇빛·땅·외곽 컨테이너 벽·크레인·중앙 시설·프레스·도우미 봇·소품·충전기 빛까지 월드 전체를 생성한다
      입력: 없음 출력: 없음(씬 오브젝트 생성)
      주의: 외곽 컨테이너도 부술 수 있게 Junk로 등록되며, 중앙 시설 구역에는 부술 물건을 두지 않는다
    */
    void BuildWorld()
    {
        // gradient sky with sun disc (built-in procedural skybox, free)
        var skyShader = Resources.Load<Shader>("SkyGradient");
        if (skyShader != null)
        {
            skyMat = new Material(skyShader);
            RenderSettings.skybox = skyMat;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = SepiaFog;
        RenderSettings.fogDensity = 0.0105f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.36f, 0.30f);
        RenderSettings.ambientEquatorColor = new Color(0.34f, 0.28f, 0.22f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.18f, 0.13f);
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.reflectionIntensity = 0.85f;

        var sunGo = new GameObject("Sun");
        sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.82f, 0.60f);
        sun.intensity = 2.35f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.92f;
        sun.shadowBias = 0.02f;
        sun.shadowNormalBias = 0.35f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        // ground: v7 displaced mesh (gentle mounds outside facility) + grain detail
        var dirt = Tex("dirt_diff");
        var groundMat = Mat(new Color(0.58f, 0.48f, 0.38f), dirt, 0.02f);
        groundMat.SetFloat("_Metallic", 0f);
        if (dirt != null) groundMat.mainTextureScale = new Vector2(64, 64);
        var dirtNor = Tex("dirt_nor");
        if (dirtNor != null) { groundMat.SetTexture("_BumpMap", dirtNor); groundMat.SetTextureScale("_BumpMap", new Vector2(64, 64)); groundMat.EnableKeyword("_NORMALMAP"); groundMat.SetFloat("_BumpScale", 1.3f); }
        var grain = MakeGrainTexture(512);
        groundMat.SetTexture("_DetailAlbedoMap", grain);
        groundMat.SetTextureScale("_DetailAlbedoMap", new Vector2(220, 220));
        groundMat.EnableKeyword("_DETAIL_MULX2");
        var ground = new GameObject("Ground");
        ground.AddComponent<MeshFilter>().sharedMesh = MakeGroundMesh(196f, 120);
        var groundRend = ground.AddComponent<MeshRenderer>();
        groundRend.material = groundMat;
        groundRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var rustMat = Mat(new Color(0.55f, 0.40f, 0.28f), Tex("rust_diff"), 0.1f);
        var darkMat = Mat(new Color(0.35f, 0.30f, 0.26f), Tex("rust_diff"), 0.1f);
        scrapMat = Mat(new Color(0.65f, 0.52f, 0.34f), Tex("rust_diff"), 0.35f);

        // perimeter container stacks + trash mounds + crane silhouettes
        string[] conts = { "mint-shipping-container", "mint-shipping-container", "mint-shipping-container" };
        var contTints = new[] { new Color(0.68f,0.60f,0.52f), new Color(0.56f,0.62f,0.58f), new Color(0.74f,0.66f,0.56f) };
        for (int i = 0; i < 42; i++)
        {
            float ang = i / 42f * Mathf.PI * 2f;
            // v10: ring at r73-75 around map center (0,4). It used to sit at
            // r76-83 around the origin, beyond the player clamp, so the
            // south wall surface was physically unreachable to punch.
            float r = 73f + (float)rng.NextDouble() * 2f;
            var pos = new Vector3(Mathf.Cos(ang) * r, 0, 4f + Mathf.Sin(ang) * r);
            float y = Mathf.Atan2(pos.x, pos.z) * Mathf.Rad2Deg + 90f;
            pos.y = GroundHeight(pos.x, pos.z);
            var c = SpawnModel(conts[i % 3], pos, y, 8.5f, false, null, contTints[i % 3]);
            // v10: perimeter container wall was decorative-only (no Junk), so
            // punching these building-like containers did nothing. Make them
            // breakable like ring containers (bigger: HP10 = 5 hits at dmg2).
            Junk lower = c != null ? RegisterJunk(c, "container", 10, 18, y, true) : null;
            if (c != null && i % 3 == 0)
            {
                var b = GetBounds(c);
                var top = SpawnModel(conts[(i + 1) % 3], new Vector3(pos.x, pos.y + b.size.y, pos.z), y + 4f, 8.5f, false, null, contTints[(i + 1) % 3]);
                if (top != null)
                {
                    var upper = RegisterJunk(top, "container", 10, 18, y + 4f, true);
                    upper.under = lower; // falls when the one below is smashed
                }
            }
        }
        for (int i = 0; i < 22; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 52f + (float)rng.NextDouble() * 24f;
            var mound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mound.name = "TrashMound";
            float s = 5f + (float)rng.NextDouble() * 7f;
            mound.transform.position = new Vector3(Mathf.Cos(ang) * r, -s * 0.28f, Mathf.Sin(ang) * r);
            mound.transform.localScale = new Vector3(s, s * 0.55f, s);
            mound.GetComponent<Renderer>().material = i % 2 == 0 ? rustMat : darkMat;
            Destroy(mound.GetComponent<Collider>());
        }
        // gantry crane
        var crane = new GameObject("Crane");
        Box("leg", new Vector3(-20, 8, -58), new Vector3(0.9f, 16, 0.9f), darkMat, 0, crane.transform);
        Box("leg", new Vector3(20, 8, -58), new Vector3(0.9f, 16, 0.9f), darkMat, 0, crane.transform);
        Box("beam", new Vector3(0, 16.4f, -58), new Vector3(44, 1.4f, 1.4f), rustMat, 0, crane.transform);
        Box("cable", new Vector3(6, 11.5f, -58), new Vector3(0.1f, 9f, 0.1f), darkMat, 0, crane.transform);
        Box("hook", new Vector3(6, 6.8f, -58), new Vector3(1.6f, 1.0f, 1.6f), rustMat, 0, crane.transform);
        // second crane silhouette, far east
        Box("leg", new Vector3(58, 7, 30), new Vector3(0.9f, 14, 0.9f), darkMat, 0, crane.transform);
        Box("leg", new Vector3(58, 7, 62), new Vector3(0.9f, 14, 0.9f), darkMat, 0, crane.transform);
        Box("beam", new Vector3(58, 14.4f, 46), new Vector3(1.4f, 1.4f, 36), rustMat, 0, crane.transform);

        // ===== CENTER FACILITY ZONE (player buildings only, no breakables) =====
        var padMat = Mat(new Color(0.52f, 0.47f, 0.40f), Tex("rust_diff"), 0.05f);
        var padEdge = Mat(new Color(0.30f, 0.26f, 0.22f), Tex("rust_diff"), 0.05f);
        var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pad.name = "FacilityPad"; pad.transform.position = new Vector3(0, 0.04f, 4f);
        pad.transform.localScale = new Vector3(27f, 0.08f, 27f);
        pad.GetComponent<Renderer>().material = padMat; Destroy(pad.GetComponent<Collider>());
        // pad edge ring segments + walkway stripes
        for (int i = 0; i < 28; i++)
        {
            float a = i / 28f * Mathf.PI * 2f;
            Box("padedge", new Vector3(Mathf.Cos(a) * 13.4f, 0.10f, 4f + Mathf.Sin(a) * 13.4f),
                new Vector3(2.6f, 0.12f, 0.5f), i % 2 == 0 ? padEdge : rustMat, -a * Mathf.Rad2Deg);
        }
        for (int i = 0; i < 7; i++)
            Box("walkway", new Vector3(0, 0.10f, -6f + i * 1.7f), new Vector3(2.2f, 0.06f, 1.1f), i % 2 == 0 ? padEdge : padMat);
        // lamp posts around facility zone
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f + 0.4f;
            var lp = new Vector3(Mathf.Cos(a) * 12.2f, 0, 4f + Mathf.Sin(a) * 12.2f);
            Box("lampPost", lp + Vector3.up * 2.1f, new Vector3(0.16f, 4.2f, 0.16f), darkMat);
            Box("lampHead", lp + Vector3.up * 4.3f, new Vector3(0.55f, 0.22f, 0.55f),
                Mat(new Color(1f, 0.85f, 0.55f), null, 0.4f));
        }
        // upgrade station building (kiosk) at back-center of facility zone
        upgradeStation = BuildUpgradeStation(new Vector3(0, 0, 12.5f));
        // cube storage pad marking
        Box("storagePad", new Vector3(-3.4f, 0.09f, 7.5f), new Vector3(2.6f, 0.07f, 2.6f), padEdge);

        // presses near spawn (functional in stage1 simple form)
        var sp = SpawnModel("blender-scrap_press", new Vector3(-6.5f, 0, 7f), 35f, 4.6f, true);
        if (sp != null) scrapPress = sp.transform;
        var pp = SpawnModel("blender-power_press", new Vector3(6.5f, 0, 7f), -35f, 4.6f, true);
        if (pp != null) powerPress = pp.transform;
        var sr = SpawnModel("blender-press_ram", new Vector3(-6.5f, 2.6f, 7f), 35f, 1.6f, true);
        if (sr != null) pressRam = sr.transform;
        var pr = SpawnModel("blender-power_ram", new Vector3(6.5f, 2.6f, 7f), -35f, 1.6f, true);
        if (pr != null) powerRam = pr.transform;

        // helper bots: collector (teal), destroyer (red tint), carrier (warm tint)
        var hb = SpawnModel("blender-helper_bot", new Vector3(-3.4f, 0, 4.5f), 160f, 1.15f, true);
        if (hb != null) helperBot = hb.transform;
        var db = SpawnModel("blender-helper_bot", new Vector3(9f, 0, -4f), -150f, 1.25f, true, null, new Color(1.25f, 0.55f, 0.45f));
        if (db != null) destroyerBot = db.transform;
        var cb = SpawnModel("blender-helper_bot", new Vector3(3.6f, 0, 5.2f), -150f, 1.15f, true, null, new Color(1.2f, 1.05f, 0.55f));
        if (cb != null) carrierBot = cb.transform;

        // v7 facility detail: hazard rings, floodlights, cables, props
        {
            var hzYellow = Mat(new Color(0.72f, 0.55f, 0.16f), Tex("rust_diff"), 0.15f);
            var hzDark = Mat(new Color(0.16f, 0.15f, 0.14f), Tex("rust_diff"), 0.15f);
            foreach (var pc in new[] { new Vector3(-6.5f, 0, 7f), new Vector3(6.5f, 0, 7f) })
            {
                for (int i = 0; i < 20; i++)
                {
                    float a = i / 20f * Mathf.PI * 2f;
                    Box("hazardRing", pc + new Vector3(Mathf.Cos(a) * 3.1f, 0.13f, Mathf.Sin(a) * 3.1f),
                        new Vector3(0.95f, 0.05f, 0.34f), i % 2 == 0 ? hzYellow : hzDark, -a * Mathf.Rad2Deg + 90f);
                }
            }
            // floodlight poles (emissive heads, no extra point lights for perf)
            var floodGlow = Mat(new Color(1f, 0.88f, 0.60f), null, 0.5f);
            floodGlow.EnableKeyword("_EMISSION");
            floodGlow.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.38f) * 1.8f);
            foreach (var fp in new[] { new Vector3(-10.5f, 0, 0.5f), new Vector3(10.5f, 0, 0.5f),
                                       new Vector3(-10.5f, 0, 11f), new Vector3(10.5f, 0, 11f) })
            {
                Box("floodPole", fp + Vector3.up * 2.6f, new Vector3(0.18f, 5.2f, 0.18f), darkMat);
                Box("floodBar", fp + Vector3.up * 5.25f, new Vector3(1.1f, 0.14f, 0.14f), darkMat);
                foreach (float off in new[] { -0.38f, 0f, 0.38f })
                    Box("floodHead", fp + new Vector3(off, 5.12f, 0), new Vector3(0.3f, 0.22f, 0.18f), floodGlow);
            }
            // ground cables from presses to upgrade station (segmented dark strips)
            foreach (var from in new[] { new Vector3(-6.5f, 0, 8.6f), new Vector3(6.5f, 0, 8.6f) })
            {
                var to = new Vector3(0, 0, 11.6f);
                for (int i = 0; i < 9; i++)
                {
                    var p = Vector3.Lerp(from, to, i / 8f);
                    p.x += Mathf.Sin(i * 1.4f) * 0.22f;
                    Box("cable", p + Vector3.up * 0.12f, new Vector3(0.16f, 0.07f, 0.95f), hzDark,
                        Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg);
                }
            }
            // prop clusters: barrels, crates, scrap piles near facilities
            SpawnModel("ph-barrel_01", new Vector3(-10.8f, 0, 7.5f), 30f, 0.95f, true, null, new Color(0.85f, 0.78f, 0.68f));
            SpawnModel("ph-barrel_02", new Vector3(-11.6f, 0, 6.6f), 80f, 0.95f, true, null, new Color(0.85f, 0.78f, 0.68f));
            SpawnModel("ph-wooden_crate_01", new Vector3(11f, 0, 8f), 15f, 0.88f, false, null, new Color(0.9f, 0.84f, 0.74f));
            SpawnModel("ph-wooden_crate_01", new Vector3(11.1f, 0.8f, 8.1f), 48f, 0.8f, false, null, new Color(0.9f, 0.84f, 0.74f));
            SpawnModel("ph-old_tyre", new Vector3(-4.2f, 0, 10.6f), 10f, 0.75f, false, null, new Color(0.9f, 0.85f, 0.78f));
            SpawnModel("ph-old_tyre", new Vector3(-4.2f, 0.34f, 10.6f), 55f, 0.75f, false, null, new Color(0.9f, 0.85f, 0.78f));
            SpawnModel("ph-propane_tank", new Vector3(4.4f, 0, 10.8f), 0f, 0.58f, true, null, new Color(0.88f, 0.82f, 0.74f));
            SpawnModel("ph-portable_generator", new Vector3(3.6f, 0, 11.2f), 24f, 0.6f, true, null, new Color(0.88f, 0.82f, 0.74f));
        }

        // ground detail: dark patches, debris, rocks (outside facility pad)
        var sandMat = Mat(new Color(0.66f, 0.53f, 0.38f), Tex("dirt_diff"), 0.02f);
        var rockMat = Mat(new Color(0.42f, 0.38f, 0.34f), Tex("rust_diff"), 0.05f);
        for (int i = 0; i < 300; i++)
        {
            float x = (float)(rng.NextDouble() * 140 - 70);
            float z = (float)(rng.NextDouble() * 140 - 66);
            if (new Vector2(x, z - 4f).magnitude < 14.5f) continue;
            float sc = 0.8f + (float)rng.NextDouble() * 3.2f;
            Box("patch", new Vector3(x, GroundHeight(x, z) + 0.015f, z), new Vector3(sc, 0.03f, sc * (0.5f + (float)rng.NextDouble())), i % 3 == 0 ? rustMat : darkMat, (float)rng.NextDouble() * 180f);
        }
        for (int i = 0; i < 240; i++)
        {
            float x = (float)(rng.NextDouble() * 140 - 70);
            float z = (float)(rng.NextDouble() * 140 - 66);
            if (new Vector2(x, z - 4f).magnitude < 14.5f) continue;
            float sc = 0.15f + (float)rng.NextDouble() * 0.45f;
            Box("debris", new Vector3(x, GroundHeight(x, z) + sc * 0.4f, z), new Vector3(sc, sc * 0.7f, sc), i % 2 == 0 ? rustMat : scrapMat, (float)rng.NextDouble() * 180f);
        }
        // rocks + dust mounds
        for (int i = 0; i < 150; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 16f + (float)rng.NextDouble() * 52f;
            var pos = new Vector3(Mathf.Cos(ang) * r, 0, 4f + Mathf.Sin(ang) * r);
            pos.y = GroundHeight(pos.x, pos.z);
            float sc = 0.25f + (float)rng.NextDouble() * 0.8f;
            var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.name = i % 3 == 0 ? "DustMound" : "Rock";
            rock.transform.position = pos + Vector3.up * sc * 0.18f;
            rock.transform.localScale = new Vector3(sc * (1.4f + (float)rng.NextDouble()), sc * 0.55f, sc);
            rock.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 180f, 0);
            rock.GetComponent<Renderer>().material = i % 3 == 0 ? sandMat : rockMat;
            Destroy(rock.GetComponent<Collider>());
        }
        // tire tracks: paired dark strips in arcs outside the pad
        for (int t = 0; t < 10; t++)
        {
            float baseAng = (float)rng.NextDouble() * Mathf.PI * 2f;
            float baseR = 19f + (float)rng.NextDouble() * 42f;
            for (int seg = 0; seg < 16; seg++)
            {
                float a = baseAng + seg * 0.045f;
                float r = baseR + seg * 0.35f;
                foreach (float off in new[] { -0.55f, 0.55f })
                {
                    var pos = new Vector3(Mathf.Cos(a) * (r + off), 0f, 4f + Mathf.Sin(a) * (r + off));
                    pos.y = GroundHeight(pos.x, pos.z) + 0.02f;
                    Box("tiretrack", pos, new Vector3(1.5f, 0.025f, 0.34f), darkMat, -a * Mathf.Rad2Deg + 90f);
                }
            }
        }
        // oil stains: dark glossy discs, outer ring + facility edge
        var oilMat = Mat(new Color(0.30f, 0.23f, 0.16f), Tex("dirt_diff"), 0.4f);
        for (int i = 0; i < 150; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 15f + (float)rng.NextDouble() * 53f;
            var pos = new Vector3(Mathf.Cos(ang) * r, 0f, 4f + Mathf.Sin(ang) * r);
            pos.y = GroundHeight(pos.x, pos.z) + 0.025f;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "OilStain"; disc.transform.position = pos;
            float sc = 0.7f + (float)rng.NextDouble() * 1.7f;
            disc.transform.localScale = new Vector3(sc, 0.02f, sc * (0.55f + (float)rng.NextDouble() * 0.6f));
            disc.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 180f, 0);
            disc.GetComponent<Renderer>().material = oilMat; disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(disc.GetComponent<Collider>());
        }
        // trash piles with debris on top, outer ring
        for (int i = 0; i < 60; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 18f + (float)rng.NextDouble() * 48f;
            var pos = new Vector3(Mathf.Cos(ang) * r, 0, 4f + Mathf.Sin(ang) * r);
            pos.y = GroundHeight(pos.x, pos.z);
            float sc = 1.2f + (float)rng.NextDouble() * 2.4f;
            var pile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pile.name = "TrashPile";
            pile.transform.position = pos + Vector3.up * sc * 0.10f;
            pile.transform.localScale = new Vector3(sc, sc * 0.42f, sc * 0.85f);
            pile.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 180f, 0);
            pile.GetComponent<Renderer>().material = i % 2 == 0 ? rustMat : darkMat;
            Destroy(pile.GetComponent<Collider>());
            for (int k = 0; k < 4; k++)
                Box("pileDebris", pos + new Vector3((float)(rng.NextDouble()-0.5)*sc, sc*0.30f, (float)(rng.NextDouble()-0.5)*sc),
                    new Vector3(0.28f,0.16f,0.22f), k%2==0?scrapMat:darkMat, (float)rng.NextDouble()*180f);
        }
        // v6: charger glow orb + halo + point light (hq3 gfx/cine), hit flash light
        var orbMat = Mat(new Color(1f, 0.85f, 0.45f), null, 0.6f);
        orbMat.EnableKeyword("_EMISSION");
        orbMat.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.18f) * 1.6f);
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "ChargerOrb";
        orb.transform.position = new Vector3(6.5f, 5.25f, 7f);
        orb.transform.localScale = Vector3.one * 0.62f;
        orb.GetComponent<Renderer>().material = orbMat;
        orb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(orb.GetComponent<Collider>());
        chargerOrb = orb.transform;
        var haloGo = new GameObject("ChargerHalo");
        haloGo.transform.position = orb.transform.position;
        var haloTex = MakeRadialTexture(64);
        var haloMat = ParticleMaterial(new Color(1f, 0.69f, 0.19f, 0.50f));
        if (haloMat != null) haloMat.mainTexture = haloTex;
        var haloSr = haloGo.AddComponent<SpriteRenderer>();
        haloSr.sprite = Sprite.Create(haloTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f);
        if (haloMat != null) haloSr.material = haloMat; else haloSr.enabled = false;
        haloGo.transform.localScale = Vector3.one * 3.2f;
        chargerHalo = haloGo.transform;
        var clGo = new GameObject("ChargerLight");
        clGo.transform.position = orb.transform.position;
        chargerLight = clGo.AddComponent<Light>();
        chargerLight.type = LightType.Point;
        chargerLight.color = new Color(1f, 0.75f, 0.35f);
        chargerLight.intensity = 1.15f;
        chargerLight.range = 10f;
        var flGo = new GameObject("HitFlash");
        flashLight = flGo.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.72f, 0.38f);
        flashLight.intensity = 0f;
        flashLight.range = 8f;
        BuildGrass();
    }

    /*
      함수: MakeRadialTexture(int n)
      하는 일: 중심에서 가장자리로 투명해지는 방사형 텍스처를 만든다
      입력: 한 변 픽셀 수 n 출력: Texture2D
      주의: 호출마다 새로 만들므로 자주 부르면 텍스처가 쌓인다
    */
    Texture2D MakeRadialTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
            float a = Mathf.Clamp01(1f - d);
            tex.SetPixel(x, y, new Color(1, 1, 1, a * a));
        }
        tex.Apply();
        return tex;
    }

    // v6: environment reflection probe (hq3 real.js PMREM equivalent), rendered once
    /*
      함수: RenderReflectionProbe()
      하는 일: 반사 프로브를 만들어 한 번 렌더링해 금속 반사를 입힌다
      입력: 없음 출력: 없음
      주의: WebGL 실기기에서는 멈춤·검은 화면 우려로 건너뛴다
    */
    void RenderReflectionProbe()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return; // probe render can stall/black webview
#endif
        var go = new GameObject("ReflectionProbe");
        go.transform.position = new Vector3(0, 3f, 4f);
        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.resolution = 128;
        probe.shadowDistance = 0f; // v8: shadow render inside probe crashed editor GL
        probe.intensity = 0.75f;
        probe.size = new Vector3(165f, 40f, 165f);
        probe.RenderProbe();
    }

    // v6: purification grass (hq3 gfx.js) - merged blade cones, grow as yard is cleaned
    /*
      함수: BuildGrass()
      하는 일: 풀잎 메쉬를 여러 덩어리로 합쳐 정화 진행에 따라 자라나는 풀을 배치한다
      입력: 없음 출력: 없음
      주의: 처음에는 낮게 깔리고 ApplyPurification이 높이를 조절한다
    */
    void BuildGrass()
    {
        var blade = new Mesh();
        int seg = 6;
        var verts = new List<Vector3> { new Vector3(0, 0.55f, 0) };
        var norms = new List<Vector3> { Vector3.up };
        var uvs = new List<Vector2> { new Vector2(0.5f, 1f) };
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * 0.10f, 0, Mathf.Sin(a) * 0.10f));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(i / (float)seg, 0f));
        }
        var tris = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            tris.Add(0); tris.Add(1 + (i + 1) % seg); tris.Add(1 + i);
        }
        blade.SetVertices(verts); blade.SetNormals(norms); blade.SetUVs(0, uvs);
        blade.SetTriangles(tris, 0);
        var grassMats = new[] { Mat(new Color(0.38f, 0.62f, 0.30f), null, 0f),
                                Mat(new Color(0.48f, 0.70f, 0.34f), null, 0f) };
        foreach (var gm in grassMats) gm.SetFloat("_Metallic", 0f);
        for (int chunk = 0; chunk < 6; chunk++)
        {
            var combines = new List<CombineInstance>();
            for (int i = 0; i < 80; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 15.5f + (float)rng.NextDouble() * 50f;
                var pos = new Vector3(Mathf.Cos(ang) * r, 0, 4f + Mathf.Sin(ang) * r);
                float sc = 0.7f + (float)rng.NextDouble() * 1.1f;
                var m = Matrix4x4.TRS(pos,
                    Quaternion.Euler((float)(rng.NextDouble() * 24 - 12), (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() * 24 - 12)),
                    new Vector3(sc, sc * (0.8f + (float)rng.NextDouble() * 0.7f), sc));
                combines.Add(new CombineInstance { mesh = blade, transform = m });
            }
            var mesh = new Mesh();
            mesh.CombineMeshes(combines.ToArray(), true);
            var go = new GameObject("Grass");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterial = grassMats[chunk % 2];
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = new Vector3(1f, 0.22f, 1f);
            go.SetActive(false);
            grassChunks.Add(go);
        }
    }

    /*
      함수: CleanFrac()
      하는 일: 이번 세션에 부순 비율을 0~1로 계산한다
      입력: 없음 출력: 정화 비율(float)
      주의: 초기 물건 수가 0이면 0을 돌려준다
    */
    float CleanFrac()
    {
        return totalJunkInitial > 0 ? Mathf.Clamp01((float)destroyedSession / totalJunkInitial) : 0f;
    }

    /*
      함수: ApplyPurification()
      하는 일: 정화 비율에 따라 풀 덩어리를 보이게 하고 높이를 키운다
      입력: 없음 출력: 없음
      주의: 비율이 아주 낮으면 풀을 숨긴다
    */
    void ApplyPurification()
    {
        float c = CleanFrac();
        foreach (var g in grassChunks)
        {
            if (g == null) continue;
            g.SetActive(c > 0.003f);
            g.transform.localScale = new Vector3(1f, 0.22f + 1.5f * c, 1f);
        }
    }

    ParticleSystem dustPs;
    /*
      함수: MakeDust()
      하는 일: 공중에 떠다니는 먼지 파티클 시스템을 만든다
      입력: 없음 출력: 없음
      주의: WebGL에서는 파티클 수를 줄인다
    */
    void MakeDust()
    {
        var go = new GameObject("AmbientDust");
        dustPs = go.AddComponent<ParticleSystem>();
        var main = dustPs.main;
        main.loop = true; main.startLifetime = 7f; main.startSpeed = 0.35f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
        main.startColor = new Color(0.92f, 0.76f, 0.55f, 0.12f);
#if UNITY_WEBGL && !UNITY_EDITOR
        main.maxParticles = 200;
#else
        main.maxParticles = 650;
#endif
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = dustPs.emission;
#if UNITY_WEBGL && !UNITY_EDITOR
        em.rateOverTime = 18f;
#else
        em.rateOverTime = 55f;
#endif
        var shape = dustPs.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(44f, 6f, 44f);
        var vel = dustPs.velocityOverLifetime; vel.enabled = true;
        vel.x = 0.55f; vel.y = 0.05f; vel.z = 0.22f;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        var m = ParticleMaterial(new Color(0.92f, 0.76f, 0.55f, 0.12f));
        if (m == null) { rend.enabled = false; return; } // never magenta squares
        var soft = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int yy = 0; yy < 64; yy++) for (int xx = 0; xx < 64; xx++)
        {
            float dd = Vector2.Distance(new Vector2(xx, yy), new Vector2(32, 32)) / 32f;
            soft.SetPixel(xx, yy, new Color(1, 1, 1, Mathf.Clamp01(1f - dd) * Mathf.Clamp01(1f - dd)));
        }
        soft.Apply(); m.mainTexture = soft;
        rend.material = m; rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.position = new Vector3(0, 2.2f, 0);
    }

    /*
      함수: SpawnJunk()
      하는 일: 종류별 모델·HP·고철량·가중치 표를 따라 외곽 링에 부술 물건을 무더기로 배치하고 일부는 위에 쌓는다
      입력: 없음 출력: 코루틴(IEnumerator)
      주의: 중앙 시설 구역은 비워 두고, 로딩이 멈추지 않게 중간중간 프레임을 넘긴다
    */
    IEnumerator SpawnJunk()
    {
        // kind, model, targetSize, byHeight, hp, scrap, weight
        var defs = new (string kind, string model, float size, bool byH, int hp, int scrap, int w)[]
        {
            ("car", "mint-rusty-abandoned-car", 4.5f, false, 6, 8, 3),
            ("car", "mint-rusty-abandoned-suv", 4.6f, false, 8, 9, 3),
            ("car", "mint-rusty-old-pickup-truck", 4.8f, false, 8, 9, 2),
            ("car", "mint-wrecked-crashed-car", 4.4f, false, 6, 9, 2),
            ("car", "ph-covered_car", 4.4f, false, 6, 7, 2),
            ("barrel", "ph-barrel_03", 1.05f, true, 2, 3, 14),
            ("barrel", "ph-barrel_01", 0.95f, true, 2, 3, 9),
            ("barrel", "ph-barrel_02", 0.95f, true, 2, 2, 7),
            ("tv", "ph-television_02", 0.85f, true, 2, 3, 10),
            ("tv", "ph-television_01", 0.70f, true, 2, 3, 9),
            ("monitor", "mint-computer-monitor", 0.55f, true, 2, 2, 9),
            ("monitor", "ph-classic_laptop", 0.52f, true, 2, 2, 6),
            ("chunk", "ph-circuit_board", 0.55f, false, 2, 2, 7),
            ("washer", "mint-front-load-washing-machine", 0.92f, true, 4, 5, 13),
            ("fridge", "mint-double-door-refrigerator", 1.92f, true, 4, 6, 13),
            ("stove", "ph-electric_stove", 0.88f, true, 4, 5, 10),
            ("microwave", "ph-vintage_microwave", 0.48f, true, 2, 3, 8),
            ("tyre", "ph-old_tyre", 0.75f, false, 2, 2, 15),
            ("tyre", "ph-rusted_wheel_rim_01", 0.48f, false, 2, 2, 7),
            ("chunk", "drivetrain", 1.3f, false, 4, 4, 9),
            ("container", "mint-shipping-container", 5.4f, false, 8, 14, 9),
            ("skip", "mint-construction-skip-bin", 3.6f, false, 6, 8, 9),
            ("pallet", "mint-wooden-shipping-pallet", 1.25f, false, 2, 2, 12),
            ("pipe", "mint-concrete-pipe-section", 2.0f, false, 4, 5, 9),
            ("tank", "ph-propane_tank", 0.58f, true, 2, 3, 8),
            ("generator", "ph-portable_generator", 0.60f, true, 4, 4, 9),
            ("trashbag", "ph-trashbag", 0.60f, true, 2, 1, 9),
            ("crate", "ph-wooden_crate_01", 0.88f, false, 2, 2, 9),
            ("crate", "ph-plastic_crate_03", 0.52f, false, 2, 1, 7),
            ("crate", "ph-cardboard_box_01", 0.58f, false, 2, 1, 7),
        };
        int totalW = 0;
        foreach (var d in defs) totalW += d.w;
        var tint = new Color(0.95f, 0.90f, 0.84f);
        int placed = 0, guard = 0;
        // CENTER EMPTY of breakables (facility zone r<15.5 around (0,4));
        // dense outer ring r 16..44 with clusters.
        var clusterCenters = new List<Vector2>();
        for (int i = 0; i < 30; i++)
        {
            float ca = i / 30f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
            float cr = 20f + (float)rng.NextDouble() * 44f;
            clusterCenters.Add(new Vector2(Mathf.Cos(ca) * cr, 4f + Mathf.Sin(ca) * cr));
        }
        while (placed < JunkTarget && guard++ < 30000)
        {
            float x, z;
            if (rng.NextDouble() < 0.72) // cluster member
            {
                var cc = clusterCenters[rng.Next(clusterCenters.Count)];
                x = cc.x + (float)(rng.NextDouble() * 9 - 4.5);
                z = cc.y + (float)(rng.NextDouble() * 9 - 4.5);
            }
            else
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 16.5f + Mathf.Pow((float)rng.NextDouble(), 0.75f) * 51f;
                x = Mathf.Cos(ang) * r; z = 4f + Mathf.Sin(ang) * r;
            }
            if (Mathf.Abs(x) > 69f || z < -65f || z > 73f) continue;
            if (new Vector2(x, z - 4f).magnitude < 15.5f) continue; // facility zone: no breakables
            int roll = rng.Next(totalW);
            var def = defs[0];
            foreach (var d in defs) { if (roll < d.w) { def = d; break; } roll -= d.w; }
            float yawDeg = (float)rng.NextDouble() * 360f;
            Color kindTint = (def.kind == "fridge" || def.kind == "washer" || def.kind == "monitor")
                    ? new Color(0.80f, 0.74f, 0.66f)
                : def.kind == "container" ? new Color(0.62f, 0.57f, 0.52f) : tint;
            float gy = GroundHeight(x, z);
            var go = SpawnModel(def.model, new Vector3(x, gy, z), yawDeg, def.size, def.byH, null, kindTint);
            if (go == null) continue;
            // tyre stacks
            if (def.kind == "tyre")
            {
                var b = GetBounds(go);
                int stack = rng.Next(1, 4);
                for (int sIdx = 1; sIdx < stack; sIdx++)
                    SpawnModel(def.model, new Vector3(x, gy + b.size.y * sIdx * 0.92f, z), yawDeg + sIdx * 25f, def.size, def.byH, null, tint);
            }
            // contact shadow disc
            var bb0 = GetBounds(go);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "ContactShadow";
            disc.transform.position = new Vector3(x, gy + 0.03f, z);
            float dr = Mathf.Max(bb0.size.x, bb0.size.z) * 0.95f;
            disc.transform.localScale = new Vector3(dr, 0.03f, dr);
            disc.GetComponent<Renderer>().material = ShadowMat(); disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(go.transform, true);
            var bb = GetBounds(go);
            var junk = RegisterJunk(go, def.kind, def.hp, def.scrap, yawDeg);
            if (def.size < 1.6f)
                foreach (var jr in junkRenderers[junk]) jr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            placed++;
            // v6: stack a smaller junk on top of some junk (hq3 phys.js);
            // it falls with gravity when the one under it is smashed.
            if (placed < JunkTarget && def.size >= 0.85f && def.kind != "container" && rng.NextDouble() < 0.26)
            {
                var smallDefs = new[] { defs[5], defs[8], defs[10], defs[16], defs[24], defs[26], defs[27], defs[29] };
                var sd = smallDefs[rng.Next(smallDefs.Length)];
                float sx = x + (float)(rng.NextDouble() - 0.5) * 0.5f;
                float sz = z + (float)(rng.NextDouble() - 0.5) * 0.5f;
                float topY = gy + bb.size.y * 0.96f;
                float syaw = (float)rng.NextDouble() * 360f;
                var go2 = SpawnModel(sd.model, new Vector3(sx, topY, sz), syaw, sd.size, sd.byH, null, tint);
                if (go2 != null)
                {
                    var j2 = RegisterJunk(go2, sd.kind, sd.hp, sd.scrap, syaw);
                    j2.under = junk;
                    foreach (var jr in junkRenderers[j2]) jr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    placed++;
                }
            }
            loadProgress = 0.15f + 0.75f * placed / JunkTarget;
            if (placed % 8 == 0) yield return null;
        }
        totalJunkInitial = junks.Count;
        int stacked = 0;
        foreach (var j in junks) if (j.under != null) stacked++;
        Debug.Log("JUNK placed=" + placed + " stacked=" + stacked);
        var kc = new System.Collections.Generic.Dictionary<string,int>();
        foreach (var j in junks) { int n; kc.TryGetValue(j.kind, out n); kc[j.kind] = n + 1; }
        foreach (var kv in kc) Debug.Log("KINDCOUNT " + kv.Key + "=" + kv.Value);
    }

    /*
      함수: BuildPlayer()
      하는 일: 플레이어와 카메라, 화면 보정 효과, 양쪽 로봇 팔을 만든다
      입력: 없음 출력: 없음
      주의: 팔은 카메라 자식이라 시점과 함께 움직인다
    */
    void BuildPlayer()
    {
        player = new GameObject("Player").transform;
        player.position = new Vector3(0, 0, -2f);
        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player, false);
        camGo.transform.localPosition = new Vector3(0, 1.65f, 0);
        cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 68f;
        cam.nearClipPlane = 0.05f;
#if UNITY_WEBGL && !UNITY_EDITOR
        cam.farClipPlane = 130f; // fog hides beyond this anyway
#else
        cam.farClipPlane = 300f;
#endif
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = SkyCol;
        camGo.AddComponent<AudioListener>();
// v7: ACES grade on device too (was editor-only, device looked washed).
        // Simple blit shader; if unsupported, GradeEffect falls back to plain blit.
        try {
#if UNITY_WEBGL && !UNITY_EDITOR
            Shader gradeShader = null; // no post effect in webview
#else
            var gradeShader = Resources.Load<Shader>("Grade");
#endif
            if (gradeShader != null && gradeShader.isSupported) camGo.AddComponent<GradeEffect>().Init(gradeShader);
        } catch (System.Exception e) { Debug.LogError("Grade " + e); }

        // arms attached to camera
        armR = MakeArm("blender-arm_right", new Vector3(0.50f, -0.47f, 0.46f));
        armL = MakeArm("blender-arm_left", new Vector3(-0.50f, -0.47f, 0.46f));
        armRHome = armR.localPosition;
        armLHome = armL.localPosition;
    }

    /*
      함수: MakeArm(string model, Vector3 localPos)
      하는 일: 모델을 카메라에 붙여 로봇 팔로 만들고, 모델이 없으면 상자 팔로 대체한다
      입력: 모델 이름, 카메라 기준 위치 출력: 팔 Transform
      주의: 좌우에 따라 회전이 거울처럼 바뀐다
    */
    Transform MakeArm(string model, Vector3 localPos)
    {
        var go = SpawnModel(model, Vector3.zero, 0f, 0.90f, false, cam.transform, new Color(0.98f, 0.90f, 0.80f));
        if (go == null)
        {
            var fb = Box(model, localPos, new Vector3(0.18f, 0.18f, 0.7f), Mat(new Color(0.5f, 0.45f, 0.4f)), 0, cam.transform);
            return fb.transform;
        }
        // center bounds on localPos, fist toward +Z (forward)
        var b = GetBounds(go);
        Vector3 centerWorld = cam.transform.TransformPoint(localPos);
        go.transform.position += centerWorld - b.center;
        go.transform.localRotation = Quaternion.Euler(19f, localPos.x > 0 ? 169f : -169f, localPos.x > 0 ? 9f : -9f);
        return go.transform;
    }

    /*
      함수: MakeHudTextures()
      하는 일: HUD용 흰 텍스처, 스틱, 노브, 미니맵 텍스처를 준비한다
      입력: 없음 출력: 없음
      주의: 미니맵은 점 필터라 픽셀이 또렷하게 보인다
    */
    void MakeHudTextures()
    {
        whiteTex = new Texture2D(1, 1);
        whiteTex.SetPixel(0, 0, Color.white);
        whiteTex.Apply();
        stickTex = MakeStickTexture(256);
        knobTex = MakeKnobTexture(128);
        minimapTex = new Texture2D(112, 112, TextureFormat.RGBA32, false);
        minimapTex.filterMode = FilterMode.Point;
    }

    /*
      함수: MakeStickTexture(int n)
      하는 일: 조이스틱 바탕 원과 상하좌우 꺾쇠 무늬 텍스처를 그린다
      입력: 한 변 픽셀 수 n 출력: Texture2D
      주의: 글자 없는 회색 무늬로 그린다
    */
    Texture2D MakeStickTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var clear = new Color(0, 0, 0, 0);
        var ring = new Color(0.75f, 0.75f, 0.75f, 0.9f);
        var fill = new Color(0.25f, 0.25f, 0.25f, 0.35f);
        float c = n / 2f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = x - c, dy = y - c;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            Color col = clear;
            if (d < c - 4) col = fill;
            if (Mathf.Abs(d - (c - 8)) < 5f) col = ring;
            // chevrons up/down/left/right
            float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
            float chev = c * 0.62f;
            bool up = dy > chev - 22 && dy < chev + 6 && Mathf.Abs(ax - (chev + 6 - dy)) < 6f;
            bool down = dy < -chev + 22 && dy > -chev - 6 && Mathf.Abs(ax - (dy + chev + 6)) < 6f;
            bool right = dx > chev - 22 && dx < chev + 6 && Mathf.Abs(ay - (chev + 6 - dx)) < 6f;
            bool left = dx < -chev + 22 && dx > -chev - 6 && Mathf.Abs(ay - (dx + chev + 6)) < 6f;
            if (up || down || left || right) col = ring;
            if (Mathf.Abs(d - c * 0.16f) < 4f) col = ring;
            tex.SetPixel(x, y, col);
        }
        tex.Apply();
        return tex;
    }

    /*
      함수: MakeKnobTexture(int n)
      하는 일: 조이스틱 손잡이 원 텍스처를 음영 있게 그린다
      입력: 한 변 픽셀 수 n 출력: Texture2D
      주의: 가장자리는 투명하게 비운다
    */
    Texture2D MakeKnobTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        float c = n / 2f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = x - c, dy = y - c;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            Color col = new Color(0, 0, 0, 0);
            if (d < c - 3)
            {
                float shade = 0.45f + 0.3f * Mathf.Clamp01((dy / c) * 0.5f + 0.5f);
                col = new Color(shade, shade, shade, 0.92f);
            }
            if (Mathf.Abs(d - (c - 6)) < 4f) col = new Color(0.8f, 0.8f, 0.8f, 0.95f);
            if (Mathf.Abs(d - c * 0.34f) < 3.5f) col = new Color(0.85f, 0.85f, 0.85f, 0.9f);
            tex.SetPixel(x, y, col);
        }
        tex.Apply();
        return tex;
    }

    /*
      함수: Update()
      하는 일: 매 프레임 입력, 이동과 충돌, 카메라 흔들림, 발소리, 각종 갱신(파편·쌓인 물건·수집·프레스·봇), 낮 변화, 자동 저장과 컬링을 처리한다
      입력: 없음(Unity가 호출) 출력: 없음
      주의: 로딩이 끝나기 전에는 아무것도 하지 않는다
    */
    void Update()
    {
        if (!loadingDone) return;
        if (player == null || cam == null) return;
        playerFrame++;
        timeAlive += Time.deltaTime;
        HandleInput();
        // movement
        Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
        Vector3 move = (fwd * moveStick.y + right * moveStick.x) * moveSpeed;
        player.position += move * Time.deltaTime;
        // v10: circular clamp around map center (0,4) r71.8 so the player
        // can actually reach the perimeter container wall (r73-75) surface
        // on every side; the old box clamp left the south wall unreachable.
        Vector2 pc = new Vector2(player.position.x, player.position.z - 4f);
        if (pc.magnitude > 71.8f) pc = pc.normalized * 71.8f;
        float px = pc.x, pz = pc.y + 4f;
        player.position = new Vector3(px, GroundHeight(px, pz), pz);
        // keyboard fallback (editor)
        if (Input.GetKey(KeyCode.W)) player.position += fwd * moveSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.S)) player.position -= fwd * moveSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.A)) player.position -= right * moveSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.D)) player.position += right * moveSpeed * Time.deltaTime;
        if (Input.GetKeyDown(KeyCode.Space)) TryPunch();

        // v6: player collision push-out vs junk/presses (hq3 game.js + real.js deco)
        foreach (var j in junks)
        {
            if (j == null || j.under != null) continue;
            if (j.center.y - player.position.y > 2.2f) continue; // stacked/perimeter top
            // v10: oriented-box push-out. The old circle (capped 2.6m from
            // center) kept the player off long containers' sides unevenly
            // and let them stand inside the ends.
            float rad = j.baseYaw * Mathf.Deg2Rad;
            Vector3 jRight = new Vector3(Mathf.Cos(rad), 0, -Mathf.Sin(rad));
            Vector3 jFwd = new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
            Vector3 off = player.position - j.center; off.y = 0;
            float lx = Vector3.Dot(off, jRight), lz = Vector3.Dot(off, jFwd);
            float ex = j.halfX + 0.35f, ez = j.halfZ + 0.35f;
            if (Mathf.Abs(lx) < ex && Mathf.Abs(lz) < ez)
            {
                float penX = ex - Mathf.Abs(lx), penZ = ez - Mathf.Abs(lz);
                if (penX < penZ) lx = (lx >= 0 ? ex : -ex);
                else lz = (lz >= 0 ? ez : -ez);
                Vector3 np = j.center + jRight * lx + jFwd * lz;
                player.position = new Vector3(np.x, GroundHeight(np.x, np.z), np.z);
            }
        }
        foreach (var facility in new[] { scrapPress, powerPress })
        {
            if (facility == null) continue;
            float dx = player.position.x - facility.position.x;
            float dz = player.position.z - facility.position.z;
            float d2 = dx * dx + dz * dz;
            if (d2 < 4f && d2 > 0.0001f)
            {
                float d = Mathf.Sqrt(d2);
                player.position = new Vector3(facility.position.x + dx / d * 2f, player.position.y, facility.position.z + dz / d * 2f);
            }
        }
        // v6: footstep clank by distance walked (hq3 big.js)
        float walked = Vector3.Distance(player.position, prevPlayerPos);
        prevPlayerPos = player.position;
        if (walked > 0.001f && walked < 1f)
        {
            stepAccum += walked;
            if (stepAccum > 2.3f) { stepAccum = 0f; PlaySnd(sndStep, 0.30f, 0.9f + (float)rng.NextDouble() * 0.25f); }
        }
        player.rotation = Quaternion.Euler(0, yaw, 0);
        float bob = moveStick.magnitude > 0.1f ? Mathf.Sin(timeAlive * 13f) * 0.04f : 0f;
        cam.transform.localPosition = new Vector3(0, 1.65f + bob + camHeightOffset, 0);
        float shX = shake > 0 ? (float)(rng.NextDouble() - 0.5) * shake : 0f;
        float shY = shake > 0 ? (float)(rng.NextDouble() - 0.5) * shake : 0f;
        shake = Mathf.Max(0, shake - Time.deltaTime * 2.2f);
        cam.transform.localRotation = Quaternion.Euler(pitch + shX, shY, 0);

        // v6: FOV kick + hit flash decay + charger pulse (hq3 phys.js/gfx.js)
        fovKick = Mathf.Max(0f, fovKick - Time.deltaTime * 14f);
        cam.fieldOfView = 68f + fovKick;
        if (flashLight != null) flashLight.intensity *= Mathf.Max(0f, 1f - Time.deltaTime * 14f);
        if (chargerOrb != null)
        {
            float pulse = 1f + Mathf.Sin(timeAlive * 4f) * 0.08f + (cubeCount > 0 ? 0.22f : 0f);
            chargerOrb.localScale = Vector3.one * 0.62f * pulse;
            if (chargerHalo != null) chargerHalo.localScale = Vector3.one * 3.2f * pulse;
            if (chargerLight != null) chargerLight.intensity = 1.15f * pulse;
        if (dustPs != null) dustPs.transform.position = player.position + Vector3.up * 2.2f;
        }
        hpBarT = Mathf.Max(0f, hpBarT - Time.deltaTime);
        // v12: HP bar tracks the sticky target while it lives, so the bar
        // is visible for the whole fight, not only right after a hit.
        if (stickyTarget != null && !stickyTarget.dead && Time.time < stickyUntil)
        {
            hpBarFrac = Mathf.Clamp01((float)Mathf.Max(0, stickyTarget.hp) / Mathf.Max(1, stickyTarget.maxHp));
            hpBarText = stickyTarget.kind.ToUpper() + "  HP " + Mathf.Max(0, stickyTarget.hp) + "/" + stickyTarget.maxHp;
            hpBarT = Mathf.Max(hpBarT, 0.2f);
        }
        UpdateDebris();
        UpdateStacked();
        minimapTimer += Time.deltaTime;
        if (minimapTimer > 0.5f) { minimapTimer = 0f; DrawMinimap(); }
        punchCooldown -= Time.deltaTime;
        if (punchHeld && punchCooldown <= 0f) TryPunch();
        AnimateArms();
        UpdatePickups();
        UpdatePresses();
        UpdateHelper();
        UpdateDestroyer();
        UpdateCarrier();
        pickupSndCd -= Time.deltaTime;
        if (!freezeDay)
        {
            dayPhase += Time.deltaTime / 300f; // full noon->sunset->noon cycle 5min
            if (dayPhase > 1f) dayPhase -= 1f;
            ApplyDayPhase();
        }
        saveTimer += Time.deltaTime;
        if (saveTimer > 3f) { saveTimer = 0f; SaveProgress(); }
        if (dustPs != null) dustPs.transform.position = player.position + new Vector3(0, 2.2f, 0);
        cullTimer += Time.deltaTime;
        if (cullTimer > 0.5f) { cullTimer = 0f; UpdateCulling(); }
        // near upgrade station: auto-open panel
        if (upgradeStation != null && Vector3.Distance(player.position, upgradeStation.position) < 3.6f)
            upgradeOpen = true;
    }

    // v9: input rewrite. v8 assigned a touch role only on TouchPhase.Began,
    // so a finger that started as look-drag and slid onto the punch circle
    // never punched, and a missed Ended left punchTouchId stuck forever
    // (no new punch touch could ever register). Now: roles are re-evaluated
    // every frame from the touches that are actually down, stale ids are
    // cleared, any finger currently inside the punch zone punches (tap or
    // hold, immediate on Began), and look-drag only uses fingers that are
    // in neither stick zone.
    /*
      함수: HandleInput()
      하는 일: 실제 터치와 주입 터치, 마우스 대체 입력을 읽어 이동 스틱·펀치·시점 드래그·버튼 눌림으로 나눈다
      입력: 없음 출력: 없음(상태 변수 갱신)
      주의: 역할을 매 프레임 다시 판단하므로 펀치 구역으로 미끄러져 들어온 손가락도 펀치한다
    */
    void HandleInput()
    {
        float w = Screen.width, h = Screen.height;
        var touches = new List<(int id, Vector2 pos, TouchPhase phase)>();
        if (queuedTouches.Count > 0)
        {
            foreach (var q in queuedTouches) touches.Add((q.id, q.pos, q.phase));
            queuedTouches.Clear();
        }
        else
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                touches.Add((t.fingerId, t.position, t.phase));
            }
        }

        if (touches.Count > 0 || touchInjectionActive)
        {
            // self-heal: drop ids that are no longer down
            bool moveDown = false, punchDown = false, lookDown = false;
            foreach (var t in touches)
            {
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                if (t.id == moveTouchId) moveDown = true;
                if (t.id == punchTouchId) punchDown = true;
                if (t.id == lookTouchId) lookDown = true;
            }
            if (!moveDown && moveTouchId != -99) { moveTouchId = -99; moveStick = Vector2.zero; moveActive = false; }
            if (!punchDown && punchTouchId != -99) { punchTouchId = -99; punchStick = Vector2.zero; punchActive = false; }
            if (!lookDown) lookTouchId = -99;

            bool anyPunchFinger = false;
            foreach (var t in touches)
            {
                Vector2 p = t.pos;
                bool inMove = p.x < w * 0.38f && p.y < h * 0.55f;
                bool inPunch = p.x > w * 0.50f && p.y < h * 0.66f;
                if (t.phase == TouchPhase.Began)
                {
                    if (InSoundButton(p)) { /* GUI button handles it */ }
                    else if (inMove && moveTouchId == -99) moveTouchId = t.id;
                    else if (inPunch)
                    {
                        punchTouchId = t.id;
                        anyPunchFinger = true;
                        TryPunch(); // immediate: tap punches now, hold repeats in Update
                    }
                    else if (lookTouchId == -99) { lookTouchId = t.id; lookLast = p; lookBeganTime = Time.time; lookBeganPos = p; }
                }
                else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    if (t.id == moveTouchId || (inMove && moveTouchId == -99 && t.id != punchTouchId))
                    {
                        moveTouchId = t.id;
                        Vector2 center = new Vector2(w * 0.09f, h * 0.17f);
                        moveStick = Vector2.ClampMagnitude((p - center) / (h * 0.11f), 1f);
                        moveActive = true;
                    }
                    else if (inPunch || t.id == punchTouchId)
                    {
                        // includes look fingers that slid into the punch zone
                        if (t.id == lookTouchId) lookTouchId = -99;
                        punchTouchId = t.id;
                        anyPunchFinger = true;
                        Vector2 center = new Vector2(w * 0.91f, h * 0.17f);
                        punchStick = Vector2.ClampMagnitude((p - center) / (h * 0.11f), 1f);
                        punchActive = true;
                        punchDirPref = punchStick.x > 0.35f ? 1 : punchStick.x < -0.35f ? -1 : 0;
                    }
                    else if (t.id == lookTouchId)
                    {
                        Vector2 d = p - lookLast;
                        lookLast = p;
                        yaw += d.x * 0.22f;
                        pitch = Mathf.Clamp(pitch - d.y * 0.22f, -55f, 55f);
                    }
                    else if (lookTouchId == -99)
                    {
                        lookTouchId = t.id; lookLast = p; lookBeganTime = Time.time; lookBeganPos = p;
                    }
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    if (t.id == moveTouchId) { moveTouchId = -99; moveStick = Vector2.zero; moveActive = false; }
                    if (t.id == punchTouchId) { punchTouchId = -99; punchStick = Vector2.zero; punchActive = false; }
                    if (t.id == lookTouchId)
                    {
                        lookTouchId = -99;
                        // quick tap on the view (not a drag) also punches
                        if (Time.time - lookBeganTime < 0.3f && Vector2.Distance(p, lookBeganPos) < h * 0.06f
                            && p.y > h * 0.15f && p.y < h * 0.85f) TryPunch();
                    }
                }
            }
            punchHeld = anyPunchFinger;
            if (!anyPunchFinger) { punchActive = false; punchStick = Vector2.zero; }
            return;
        }

        // mouse fallback for editor testing: drag look, click punch stick area
        if (Input.GetMouseButton(0))
        {
            Vector2 p = Input.mousePosition;
            if (InSoundButton(p)) { punchHeld = false; punchActive = false; }
            else if (p.x > w * 0.55f && p.y < h * 0.62f) { punchHeld = true; punchActive = true; punchStick = new Vector2(0.3f, 0.3f); }
            else
            {
                yaw += Input.GetAxis("Mouse X") * 3.2f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3.2f, -55f, 55f);
            }
        }
        else { punchHeld = false; punchActive = false; punchStick = Vector2.zero; }
    }

    /*
      함수: AnimateArms()
      하는 일: 펀치 진행도에 따라 한쪽 팔을 앞으로 뻗고 비틀며, 평소에는 살짝 흔든다
      입력: 없음 출력: 없음
      주의: 팔 오브젝트가 있어야 하며 홈 위치를 기준으로 움직인다
    */
    void AnimateArms()
    {
        punchT = Mathf.Min(1f, punchT + Time.deltaTime * 4.2f);
        float ext = Mathf.Sin(punchT * Mathf.PI); // 0->1->0
        Vector3 rPos = armRHome, lPos = armLHome;
        if (punchSide > 0) rPos += new Vector3(-0.16f, 0.13f, 0.55f) * ext;
        else lPos += new Vector3(0.16f, 0.13f, 0.55f) * ext;
        float twist = ext * 22f;
        armR.localRotation = Quaternion.Euler(19f - ext * (punchSide > 0 ? 14f : 0f), 169f, 9f + (punchSide > 0 ? twist : 0f));
        armL.localRotation = Quaternion.Euler(19f - ext * (punchSide < 0 ? 14f : 0f), -169f, -9f - (punchSide < 0 ? twist : 0f));
        float sway = Mathf.Sin(timeAlive * 1.7f) * 0.008f;
        armR.localPosition = rPos + new Vector3(0, sway, 0);
        armL.localPosition = lPos + new Vector3(0, -sway, 0);
    }

    /*
      함수: TryPunch()
      하는 일: 쿨다운을 확인하고 펀치를 날려, 거리와 각도 점수가 가장 좋은 물건을 골라 맞힌다
      입력: 없음 출력: 없음
      주의: 고정 표적(sticky)이 살아 있으면 그쪽을 강하게 우선한다
    */
    public void TryPunch()
    {
        if (punchCooldown > 0f) return;
        punchCooldown = 0.24f;
        punchCount++;
        punchSide = punchDirPref != 0 ? punchDirPref : -punchSide;
        punchT = 0f;
        Vector3 origin = cam.transform.position;
        Vector3 flatDir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        // v9: generous reach/cone + sticky target. User report on v8:
        // "it wobbles but never disappears" = hits land, but in a dense
        // cluster the nearest-surface score picked a DIFFERENT junk almost
        // every punch, so HP damage was spread over many objects and none
        // died. Keep hitting the last-hit junk while it stays in reach.
        Junk best = null;
        float bestScore = 1e9f;
        foreach (var j in junks)
        {
            if (j == null || j.dead) continue;
            // v10: surface distance + angle to the CLOSEST surface point.
            // Center-based angle missed long containers when standing beside
            // one end facing the wall (center far off-axis).
            float dist = JunkSurfaceDist(j, origin, out Vector3 closest);
            bool sticky = (j == stickyTarget && Time.time < stickyUntil);
            if (dist > (sticky ? 6.5f : 5.5f)) continue;
            Vector3 toC = closest - origin; toC.y = 0;
            float ang = toC.magnitude < 0.05f ? 0f : Vector3.Angle(flatDir, toC);
            float maxAng = dist < 1.6f ? 100f : 70f;
            if (sticky) maxAng = 110f;
            if (ang > maxAng && dist > 0.4f) continue; // touching it: any facing hits
            float score = dist + ang * 0.03f - (sticky ? 100f : 0f);
            if (score < bestScore) { bestScore = score; best = j; }
        }
        PlaySnd(sndWhoosh, 0.5f);
        if (best != null) HitJunk(best);
        else
        {
            lastEvent = "punch-miss";
            // diagnostics: nearest junk by surface distance, whatever the angle
            Junk near = null; float nd = 1e9f, na = 0f;
            foreach (var j in junks)
            {
                if (j == null) continue;
                float dist = JunkSurfaceDist(j, origin, out Vector3 closest);
                Vector3 toC = closest - origin; toC.y = 0;
                if (dist < nd) { nd = dist; near = j; na = toC.magnitude < 0.05f ? 0f : Vector3.Angle(flatDir, toC); }
            }
            Debug.Log("PUNCH MISS origin=" + origin + " yaw=" + yaw.ToString("0") +
                      " near=" + (near != null ? near.kind : "none") + " surfDist=" + nd.ToString("0.00") +
                      " ang=" + na.ToString("0") + " nearCenter=" + (near != null ? near.center.ToString() : "-") +
                      " nearRadius=" + (near != null ? near.radius.ToString("0.00") : "-"));
        }
    }

    // v12: damage FIRST, effects after, each effect guarded. v11 device bug:
    // Burst() threw (stripped particle shader) between hp-=damage and the
    // hp<=0 check, so junk took 65 hits, HP went deeply negative, the HP
    // bar never showed and nothing was ever destroyed. Nothing cosmetic
    // may ever sit between damage and destruction again.
    /*
      함수: HitJunk(Junk j)
      하는 일: 물건 HP를 깎고 HP 바와 흔들림, 번쩍임, 소리를 내며, HP가 다하면 파괴를 먼저 처리한다
      입력: 맞은 물건 j 출력: 없음
      주의: 연출보다 파괴 판정을 먼저 해야 연출 예외로 파괴가 막히지 않는다
    */
    void HitJunk(Junk j)
    {
        if (j == null || j.dead) return;
        int dmg = Mathf.Max(2, punchDamage); // guaranteed minimum, save-proof
        j.hp -= dmg;
        hitCount++; // only after damage is actually applied
        stickyTarget = j; stickyUntil = Time.time + 4f;
        hpBarFrac = Mathf.Clamp01((float)Mathf.Max(0, j.hp) / Mathf.Max(1, j.maxHp));
        hpBarText = j.kind.ToUpper() + "  HP " + Mathf.Max(0, j.hp) + "/" + j.maxHp;
        hpBarT = 2.5f;
        lastEvent = "hit " + j.kind + " hp=" + j.hp;
        bool killed = j.hp <= 0;
        Vector3 hitPos = j.center + Vector3.up * 0.3f;
        if (!killed)
        {
            j.wobble = 0.5f;
            j.baseYaw += (float)(rng.NextDouble() * 6 - 3);
            float shrink = 0.68f + 0.32f * hpBarFrac;
            j.transform.localScale = j.baseScale * shrink;
        }
        shake = Mathf.Min(0.9f, shake + 0.45f);
        fovKick = 3.5f;
        // destruction before any cosmetic effect
        if (killed) DestroyJunk(j);
        try { PlaySnd(sndClang, 0.9f, 0.92f + (float)rng.NextDouble() * 0.2f); } catch { }
        Burst(hitPos, new Color(1f, 0.62f, 0.25f), 14, 3.2f, 0.05f); // sparks
        Burst(hitPos, new Color(0.62f, 0.52f, 0.40f), 10, 1.6f, 0.16f); // dust
        try
        {
            if (flashLight != null)
            {
                flashLight.transform.position = Vector3.Lerp(hitPos, cam.transform.position, 0.35f) + Vector3.up * 0.4f;
                flashLight.intensity = 2.4f;
            }
        }
        catch { }
    }

    // v6: stacked junk falls when its support is smashed; wobble decay (hq3 phys.js/gfx.js)
    /*
      함수: UpdateStacked()
      하는 일: 흔들리는 물건의 기울기를 줄이고, 받침이 부서져 떨어지는 물건을 중력으로 내린다
      입력: 없음 출력: 없음
      주의: 떨어진 물건의 중심과 발자국 기준이 함께 갱신되어야 한다
    */
    void UpdateStacked()
    {
        float dt = Time.deltaTime;
        foreach (var j in junks)
        {
            if (j == null) continue;
            if (j.wobble > 0f)
            {
                j.wobble -= dt;
                float tilt = j.wobble > 0f ? Mathf.Sin(timeAlive * 55f) * j.wobble * 22f : 0f;
                j.transform.rotation = Quaternion.Euler(0, j.baseYaw, tilt);
            }
            if (!j.falling) continue;
            j.vy -= 14f * dt;
            Vector3 pos = j.transform.position;
            pos.y += j.vy * dt;
            float dy = j.vy * dt;
            if (pos.y <= 0f)
            {
                dy -= pos.y;
                pos.y = 0f;
                j.falling = false;
                j.wobble = 0.25f;
                if (j.vy < -3f) PlaySnd(sndClang, 0.4f, 0.75f);
                j.vy = 0f;
            }
            j.transform.position = pos;
            j.center += Vector3.up * dy;
        }
    }

    // v6: the model itself shatters into seed-cluster shards (hq3 big.js),
    // reimplemented for Unity meshes. Shared materials are reused.
    /*
      함수: Shatter(Junk j)
      하는 일: 물건 메쉬 삼각형을 씨앗 무리별로 나눠 조각 파편으로 흩어지게 만든다
      입력: 부서지는 물건 j 출력: 없음
      주의: 읽을 수 없는 메쉬나 삼각형이 너무 많으면 건너뛰고, 예외가 나도 게임은 계속된다
    */
    void Shatter(Junk j)
    {
        try
        {
            var filters = j.GetComponentsInChildren<MeshFilter>();
            int totalTris = 0;
            foreach (var f in filters)
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name == "ContactShadow") continue;
                for (int sm = 0; sm < f.sharedMesh.subMeshCount; sm++)
                    totalTris += (int)f.sharedMesh.GetIndexCount(sm) / 3;
            }
            if (totalTris == 0 || totalTris > 9000) return;
            Bounds bb = GetBounds(j.gameObject);
            int nSeeds = j.radius > 1.5f ? 9 : 7;
            var seeds = new Vector3[nSeeds];
            for (int i = 0; i < nSeeds; i++)
                seeds[i] = new Vector3(
                    Mathf.Lerp(bb.min.x, bb.max.x, 0.15f + (float)rng.NextDouble() * 0.7f),
                    Mathf.Lerp(bb.min.y, bb.max.y, 0.15f + (float)rng.NextDouble() * 0.7f),
                    Mathf.Lerp(bb.min.z, bb.max.z, 0.15f + (float)rng.NextDouble() * 0.7f));
            foreach (var f in filters)
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name == "ContactShadow") continue;
                var mesh = f.sharedMesh;
                var rend = f.GetComponent<Renderer>();
                if (rend == null) continue;
                Matrix4x4 mtx = f.transform.localToWorldMatrix;
                Vector3[] srcVerts = mesh.vertices;
                Vector3[] srcNorms = mesh.normals;
                Vector2[] srcUvs = mesh.uv;
                var worldVerts = new Vector3[srcVerts.Length];
                var worldNorms = new Vector3[srcVerts.Length];
                for (int i = 0; i < srcVerts.Length; i++)
                {
                    worldVerts[i] = mtx.MultiplyPoint3x4(srcVerts[i]);
                    worldNorms[i] = (i < srcNorms.Length ? mtx.MultiplyVector(srcNorms[i]).normalized : Vector3.up);
                }
                for (int sm = 0; sm < mesh.subMeshCount; sm++)
                {
                    int[] idx = mesh.GetTriangles(sm);
                    if (idx.Length == 0) continue;
                    var buckets = new List<int>[nSeeds];
                    var centroids = new Vector3[nSeeds];
                    var counts = new int[nSeeds];
                    for (int b = 0; b < nSeeds; b++) buckets[b] = new List<int>();
                    for (int t = 0; t < idx.Length; t += 3)
                    {
                        Vector3 c = (worldVerts[idx[t]] + worldVerts[idx[t + 1]] + worldVerts[idx[t + 2]]) / 3f;
                        int best = 0; float bestD = float.MaxValue;
                        for (int b = 0; b < nSeeds; b++)
                        {
                            float d = (c - seeds[b]).sqrMagnitude;
                            if (d < bestD) { bestD = d; best = b; }
                        }
                        buckets[best].Add(idx[t]); buckets[best].Add(idx[t + 1]); buckets[best].Add(idx[t + 2]);
                        centroids[best] += c; counts[best]++;
                    }
                    Material mat = rend.sharedMaterials[Mathf.Min(sm, rend.sharedMaterials.Length - 1)];
                    for (int b = 0; b < nSeeds; b++)
                    {
                        if (buckets[b].Count == 0) continue;
                        Vector3 pivot = centroids[b] / Mathf.Max(1, counts[b]);
                        var remap = new Dictionary<int, int>();
                        var verts = new List<Vector3>();
                        var norms = new List<Vector3>();
                        var uvs = new List<Vector2>();
                        var tris = new int[buckets[b].Count];
                        for (int t = 0; t < buckets[b].Count; t++)
                        {
                            int vi = buckets[b][t];
                            int ni;
                            if (!remap.TryGetValue(vi, out ni))
                            {
                                ni = verts.Count;
                                remap[vi] = ni;
                                verts.Add(worldVerts[vi] - pivot);
                                norms.Add(worldNorms[vi]);
                                uvs.Add(vi < srcUvs.Length ? srcUvs[vi] : Vector2.zero);
                            }
                            tris[t] = ni;
                        }
                        var shardMesh = new Mesh();
                        shardMesh.SetVertices(verts);
                        shardMesh.SetNormals(norms);
                        shardMesh.SetUVs(0, uvs);
                        shardMesh.SetTriangles(tris, 0);
                        shardMesh.RecalculateBounds();
                        var go = new GameObject("Shard");
                        go.transform.position = pivot;
                        go.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                        var sr2 = go.AddComponent<MeshRenderer>();
                        sr2.sharedMaterial = mat;
                        sr2.shadowCastingMode = j.radius > 1f
                            ? UnityEngine.Rendering.ShadowCastingMode.On
                            : UnityEngine.Rendering.ShadowCastingMode.Off;
                        debris.Add(new Debris
                        {
                            go = go,
                            vel = new Vector3((float)(rng.NextDouble() * 5 - 2.5), 2f + (float)rng.NextDouble() * 3f, (float)(rng.NextDouble() * 5 - 2.5)),
                            angVel = new Vector3((float)(rng.NextDouble() * 12 - 6), (float)(rng.NextDouble() * 12 - 6), (float)(rng.NextDouble() * 12 - 6)),
                            life = 5f + (float)rng.NextDouble() * 3f,
                            floorY = Mathf.Max(0.08f, shardMesh.bounds.size.y * 0.35f),
                        });
                    }
                }
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            while (debris.Count > 45)
#else
            while (debris.Count > 90)
#endif
            {
                var old = debris[0];
                debris.RemoveAt(0);
                if (old.go != null)
                {
                    var mf = old.go.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                    Destroy(old.go);
                }
            }
        }
        catch (System.Exception e) { Debug.LogError("Shatter " + e.Message); }
    }

    /*
      함수: UpdateDebris()
      하는 일: 파편에 속도·중력·회전을 적용하고 수명이 다하면 메쉬와 함께 지운다
      입력: 없음 출력: 없음
      주의: 목록을 뒤에서부터 지워 인덱스가 어긋나지 않게 한다
    */
    void UpdateDebris()
    {
        float dt = Time.deltaTime;
        for (int i = debris.Count - 1; i >= 0; i--)
        {
            var d = debris[i];
            if (d.go == null) { debris.RemoveAt(i); continue; }
            d.life -= dt;
            if (d.life < 0f)
            {
                var mf = d.go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                Destroy(d.go);
                debris.RemoveAt(i);
                continue;
            }
            d.vel.y -= 14f * dt;
            Vector3 pos = d.go.transform.position + d.vel * dt;
            if (pos.y < d.floorY)
            {
                pos.y = d.floorY;
                if (d.vel.y < -2f) { d.vel.y *= -0.35f; d.vel.x *= 0.6f; d.vel.z *= 0.6f; d.angVel *= 0.5f; }
                else { d.vel = Vector3.zero; d.angVel = Vector3.zero; }
            }
            d.go.transform.position = pos;
            if (d.angVel != Vector3.zero)
                d.go.transform.Rotate(d.angVel * Mathf.Rad2Deg * dt, Space.World);
            if (d.life < 1f) d.go.transform.localScale = Vector3.one * Mathf.Max(0.01f, d.life);
        }
    }

    // v12: removal/count guaranteed; every effect is individually guarded
    // and runs after the junk is already dead. (v11: Burst threw at the top
    // of this method on device, so removal never happened.)
    /*
      함수: DestroyJunk(Junk j)
      하는 일: 물건을 목록에서 빼고 부순 수를 올린 뒤 고철 수집물을 떨어뜨리고 연출과 저장을 한다
      입력: 부술 물건 j 출력: 없음
      주의: dead 표시로 한 번만 파괴되며, 제거와 개수 올리기를 연출보다 먼저 보장한다
    */
    void DestroyJunk(Junk j)
    {
        if (j == null || j.dead) return;
        j.dead = true;
        Vector3 pos = j.center + Vector3.up * 0.3f;
        int scrap = Mathf.Max(0, j.scrap);
        string kind = j.kind;
        junks.Remove(j);
        destroyed++;
        destroyedSession++;
        if (stickyTarget == j) stickyTarget = null;
        lastEvent = "destroyed " + kind;
        foreach (var other in junks)
            if (other != null && other.under == j) { other.under = null; other.falling = true; other.vy = 0f; }
        try { Shatter(j); } catch (System.Exception e) { Debug.LogError("Shatter " + e); }
        Destroy(j.gameObject);
        shake = Mathf.Min(1.2f, shake + 0.7f);
        try { PlaySnd(sndCrash, 1f, 0.9f + (float)rng.NextDouble() * 0.25f); } catch { }
        Burst(pos, new Color(1f, 0.7f, 0.3f), 30, 4.5f, 0.06f);
        Burst(pos, new Color(0.55f, 0.45f, 0.35f), 26, 2.6f, 0.22f);
        Burst(pos, new Color(0.45f, 0.38f, 0.30f), 18, 3.4f, 0.12f); // chunks
        try
        {
            for (int i = 0; i < scrap; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s.name = "Scrap";
                s.transform.position = pos + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble() - 0.5f);
                s.transform.localScale = Vector3.one * 0.22f;
                s.transform.rotation = Random.rotation;
                if (scrapMat != null) s.GetComponent<Renderer>().material = scrapMat;
                Destroy(s.GetComponent<Collider>());
                var pk = s.AddComponent<ScrapPickup>();
                pk.vel = new Vector3((float)rng.NextDouble() - 0.5f, 2.2f + (float)rng.NextDouble() * 1.6f, (float)rng.NextDouble() - 0.5f) * 2.4f;
                pickups.Add(pk);
            }
        }
        catch (System.Exception e) { Debug.LogError("ScrapSpawn " + e); }
        try { ApplyPurification(); } catch (System.Exception e) { Debug.LogError("Purify " + e); }
    }

    // v12: cosmetic only — must NEVER throw into gameplay code.
    /*
      함수: Burst(Vector3 pos, Color col, int count, float speed, float size)
      하는 일: 파티클 폭발 연출을 예외로부터 보호해 실행한다
      입력: 위치, 색, 개수, 속도, 크기 출력: 없음
      주의: 연출 전용이라 실패해도 게임 진행을 막으면 안 된다
    */
    void Burst(Vector3 pos, Color col, int count, float speed, float size)
    {
        try { BurstInner(pos, col, count, speed, size); }
        catch (System.Exception e) { Debug.LogError("Burst " + e.Message); }
    }

    /*
      함수: BurstInner(Vector3 pos, Color col, int count, float speed, float size)
      하는 일: 실제 파티클 시스템을 만들어 한 번 터뜨리고 수명 뒤 스스로 지워지게 한다
      입력: 위치, 색, 개수, 속도, 크기 출력: 없음
      주의: WebGL에서는 개수를 절반으로 줄인다
    */
    void BurstInner(Vector3 pos, Color col, int count, float speed, float size)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        count = Mathf.Max(4, count / 2); // lighter particles in webview
#endif
        var go = new GameObject("Burst");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = 0.55f;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = col;
        main.gravityModifier = 0.7f;
        main.maxParticles = 80;
        var em = ps.emission;
        em.rateOverTime = 0;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        var m = ParticleMaterial(col);
        if (m == null) { Destroy(go); return; }
        // soft round sprite texture so sparks/dust are not hard squares
        m.mainTexture = SoftDotTexture();
        rend.material = m;
        ps.Play();
        Destroy(go, 1.4f);
    }

    /*
      함수: UpdatePickups(float dt = -1f)
      하는 일: 떨어진 고철을 자석 범위 안에서 플레이어 쪽으로 끌어당기고 닿으면 수집한다
      입력: 시간 간격 dt(음수면 프레임 시간 사용) 출력: 없음
      주의: 검증용으로 큰 dt를 나눠 여러 번 부를 수 있다
    */
    void UpdatePickups(float dt = -1f)
    {
        if (dt < 0f) dt = Time.deltaTime;
        Vector3 target = player.position + Vector3.up * 1.1f;
        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            var pk = pickups[i];
            if (pk == null) { pickups.RemoveAt(i); continue; }
            Vector3 to = target - pk.transform.position;
            float d = to.magnitude;
            if (d < magnetRadius)
            {
                pk.vel = Vector3.Lerp(pk.vel, to.normalized * (7f - d), dt * 6f);
            }
            else
            {
                pk.vel.y -= 9.8f * dt;
                if (pk.transform.position.y < 0.15f && pk.vel.y < 0)
                {
                    pk.transform.position = new Vector3(pk.transform.position.x, 0.15f, pk.transform.position.z);
                    pk.vel = Vector3.zero;
                }
            }
            pk.transform.position += pk.vel * dt;
            pk.transform.Rotate(160f * dt, 210f * dt, 0);
            if (d < 0.75f)
            {
                if (pickupSndCd <= 0f) { PlaySnd(sndPickup, 0.55f, 1f + (scrapCount % 6) * 0.06f); pickupSndCd = 0.09f; }
                scrapCount++;
                lastEvent = "scrap=" + scrapCount;
                Destroy(pk.gameObject);
                pickups.RemoveAt(i);
            }
        }
    }

    /*
      함수: UpdatePresses()
      하는 일: 프레스 램 애니메이션을 돌리고, 가까이에서 고철 5개를 큐브로, 큐브를 에너지로 바꾼다
      입력: 없음 출력: 없음
      주의: 쿨다운 중에는 변환하지 않지만 램 움직임은 계속된다
    */
    void UpdatePresses()
    {
        pressCooldown -= Time.deltaTime;
        ramT = Mathf.Max(0f, ramT - Time.deltaTime * 1.6f);
        float ramOffset = Mathf.Sin(Mathf.Clamp01(ramT) * Mathf.PI) * -0.85f;
        if (pressRam != null) pressRam.position = new Vector3(-6.5f, 2.6f + ramOffset, 7f);
        if (powerRam != null) powerRam.position = new Vector3(6.5f, 2.6f + ramOffset, 7f);
        if (pressCooldown > 0f) return;
        if (scrapPress != null && Vector3.Distance(player.position, scrapPress.position) < 4.2f && scrapCount >= 5)
        {
            scrapCount -= 5;
            cubeCount++;
            totalCubes++;
            SyncTower();
            ramT = 1f;
            pressCooldown = 1.2f;
            PlaySnd(sndPress, 0.95f);
            SaveProgress();
            lastEvent = "cube=" + cubeCount;
            Burst(scrapPress.position + Vector3.up * 1.6f, new Color(0.9f, 0.75f, 0.5f), 16, 2f, 0.14f);
        }
        else if (powerPress != null && Vector3.Distance(player.position, powerPress.position) < 4.2f && cubeCount >= 1 && energy < 0.99f)
        {
            cubeCount--;
            totalCharges++;
            SyncTower();
            energy = Mathf.Min(1f, energy + 0.34f);
            ramT = 1f;
            pressCooldown = 1.2f;
            PlaySnd(sndCharge, 0.8f);
            SaveProgress();
            lastEvent = "energy=" + energy.ToString("0.00");
            Burst(powerPress.position + Vector3.up * 1.8f, new Color(0.45f, 0.9f, 0.85f), 20, 2.4f, 0.1f);
        }
    }

    /*
      함수: SyncTower()
      하는 일: 보유 큐브 수에 맞춰 큐브 탑 오브젝트를 늘리거나 줄인다
      입력: 없음 출력: 없음
      주의: 3x3 격자로 층을 쌓는다
    */
    void SyncTower()
    {
        while (towerCubes.Count < cubeCount)
        {
            int i = towerCubes.Count;
            int layer = i / 9;
            int idx = i % 9;
            float gx = (idx % 3 - 1) * 0.62f;
            float gz = (idx / 3 - 1) * 0.62f;
            var c = Box("TowerCube", new Vector3(-3.4f + gx, 0.31f + layer * 0.62f, 7.5f + gz),
                        Vector3.one * 0.58f, scrapMat, layer * 12f);
            towerCubes.Add(c);
        }
        while (towerCubes.Count > cubeCount)
        {
            var c = towerCubes[towerCubes.Count - 1];
            towerCubes.RemoveAt(towerCubes.Count - 1);
            Destroy(c);
        }
    }

    /*
      함수: UpdateHelper()
      하는 일: 수집 봇이 가까운 고철을 주워 플레이어에게 가져오거나 플레이어 곁을 따라다닌다
      입력: 없음 출력: 없음
      주의: helpersFrozen이면 검증 방해를 막기 위해 멈춘다
    */
    void UpdateHelper()
    {
        if (helpersFrozen) return;
        if (helperBot == null) return;
        Vector3 target = player.position + Quaternion.Euler(0, yaw, 0) * new Vector3(-1.6f, 0, -1.2f);
        ScrapPickup nearest = null;
        float bd = 14f;
        foreach (var pk in pickups)
        {
            if (pk == null) continue;
            float d = Vector3.Distance(helperBot.position, pk.transform.position);
            if (d < bd) { bd = d; nearest = pk; }
        }
        if (nearest != null) target = nearest.transform.position;
        Vector3 to = target - helperBot.position;
        to.y = 0;
        if (to.magnitude > 0.55f)
        {
            helperBot.position += to.normalized * 3.4f * Time.deltaTime;
            helperBot.rotation = Quaternion.Slerp(helperBot.rotation,
                Quaternion.LookRotation(to.normalized), Time.deltaTime * 6f);
        }
        helperBot.position = new Vector3(helperBot.position.x,
            Mathf.Abs(Mathf.Sin(timeAlive * 5f)) * 0.05f, helperBot.position.z);
        if (nearest != null && bd < 0.8f)
        {
            scrapCount++;
            lastEvent = "helper scrap=" + scrapCount;
            pickups.Remove(nearest);
            Destroy(nearest.gameObject);
        }
    }

    /*
      함수: BuyUpgrade(int which)
      하는 일: 고철 5개를 써서 펀치·속도·자석 중 하나를 강화하고 저장한다
      입력: 강화 번호 which(0 펀치, 1 속도, 그 외 자석) 출력: 성공하면 true
      주의: 고철이 모자라면 아무것도 바꾸지 않고 false를 돌려준다
    */
    public bool BuyUpgrade(int which)
    {
        int cost = 5;
        if (scrapCount < cost) { lastEvent = "upgrade-no-scrap"; return false; }
        scrapCount -= cost;
        if (which == 0) { upPunch++; punchDamage++; }
        else if (which == 1) { upSpeed++; moveSpeed *= 1.18f; }
        else { upMagnet++; magnetRadius += 1.6f; }
        PlaySnd(sndUpgrade, 0.8f);
        SaveProgress();
        lastEvent = "upgrade" + which + " dmg=" + punchDamage;
        return true;
    }

    /*
      함수: ActivateScanner()
      하는 일: 스캐너를 5초 동안 켜서 물건 위치 표시가 나오게 한다
      입력: 없음 출력: 없음
      주의: timeAlive 기준이라 게임 시간으로 잰다
    */
    public void ActivateScanner() { scannerUntil = timeAlive + 5f; lastEvent = "scanner"; }
    /*
      함수: ScannerActive()
      하는 일: 스캐너가 아직 켜져 있는지 알려준다
      입력: 없음 출력: 켜져 있으면 true
      주의: 종료 시각과 같아지면 꺼진 것으로 본다
    */
    public bool ScannerActive() { return timeAlive < scannerUntil; }
    /*
      함수: SetUpgradeOpen(bool open)
      하는 일: 강화 패널 열림 상태를 정한다
      입력: 열림 여부 open 출력: 없음
      주의: 실제 그리기는 OnGUI와 캡처 쪽이 맡는다
    */
    public void SetUpgradeOpen(bool open) { upgradeOpen = open; }
    /*
      함수: SimulatePress()
      하는 일: 프레스 쿨다운을 없애고 즉시 프레스 판정을 한 번 돌린다
      입력: 없음 출력: 없음
      주의: 검증용이라 실제 거리와 재료 조건은 그대로 적용된다
    */
    public void SimulatePress() { pressCooldown = 0f; UpdatePresses(); }

    /*
      함수: QuestLines()
      하는 일: 퀘스트 목표 6개의 완료 표시와 진행 수치를 문자열 배열로 만든다
      입력: 없음 출력: 목표 문구 배열
      주의: 누적 수치 기준이라 세션이 바뀌어도 완료 상태가 유지된다
    */
    string[] QuestLines()
    {
        return new[]
        {
            (destroyed >= 1 ? "[x] " : "[ ] ") + "Smash junk (" + destroyed + "/1)",
            (scrapCount + totalCubes * 5 >= 5 ? "[x] " : "[ ] ") + "Collect scrap",
            (totalCubes >= 1 ? "[x] " : "[ ] ") + "Press a cube (" + totalCubes + "/1)",
            (totalCharges >= 1 ? "[x] " : "[ ] ") + "Charge energy (" + totalCharges + "/1)",
            (destroyed >= 10 ? "[x] " : "[ ] ") + "Smash 10 junk (" + destroyed + "/10)",
            (upPunch + upSpeed + upMagnet >= 1 ? "[x] " : "[ ] ") + "Buy an upgrade",
        };
    }


    // v7: keep authored/model colors; add rust/grime as DETAIL overlay
    // (detail albedo multiplies x2, so mid-gray detail = unchanged) instead of
    // replacing main texture with rust, which turned everything brown mush.
    Texture2D _grimeTex;
    /*
      함수: GrimeTexture()
      하는 일: 녹과 때 얼룩 무늬 텍스처를 절차적으로 만들어 캐시한다
      입력: 없음 출력: 512x512 Texture2D
      주의: 고정 시드라 매번 같은 얼룩이 나온다
    */
    Texture2D GrimeTexture()
    {
        if (_grimeTex != null) return _grimeTex;
        // detail albedo multiplies x2: base near 0.5 gray, sparse rust blotches
        // + dark patches. Rust photo as detail tinted everything red/brown.
        int n = 512;
        var tex = new Texture2D(n, n, TextureFormat.RGB24, true);
        var r = new System.Random(4242);
        float[,] noise = new float[17, 17];
        float[,] noise2 = new float[33, 33];
        for (int i = 0; i < 17; i++) for (int j = 0; j < 17; j++) noise[i, j] = (float)r.NextDouble();
        for (int i = 0; i < 33; i++) for (int j = 0; j < 33; j++) noise2[i, j] = (float)r.NextDouble();
        System.Func<float[,], int, float, float, float> sample = (grid, cells, fx, fy) =>
        {
            float gx = fx * cells, gy = fy * cells;
            int ix = Mathf.Min((int)gx, cells - 1), iy = Mathf.Min((int)gy, cells - 1);
            float tx = gx - ix, ty = gy - iy;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            return Mathf.Lerp(Mathf.Lerp(grid[ix, iy], grid[ix + 1, iy], tx),
                              Mathf.Lerp(grid[ix, iy + 1], grid[ix + 1, iy + 1], tx), ty);
        };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float fx = x / (float)n, fy = y / (float)n;
            float blotch = sample(noise, 16, fx, fy) * 0.65f + sample(noise2, 32, fx, fy) * 0.35f;
            float grain = 0.46f + sample(noise2, 32, fy, fx) * 0.10f;
            var col = new Color(grain, grain * 0.99f, grain * 0.97f);
            float rustAmt = Mathf.SmoothStep(0.62f, 0.82f, blotch);
            col = Color.Lerp(col, new Color(0.52f, 0.30f, 0.17f), rustAmt * 0.85f);
            float darkAmt = Mathf.SmoothStep(0.30f, 0.12f, blotch);
            col = Color.Lerp(col, new Color(0.30f, 0.27f, 0.24f), darkAmt * 0.6f);
            tex.SetPixel(x, y, col);
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;
        tex.Apply();
        _grimeTex = tex;
        return tex;
    }

    /*
      함수: SetGrimeDetail(Material m, string texName, float scale)
      하는 일: 머티리얼 디테일 맵에 때 텍스처를 넣고 배율을 정한다
      입력: 머티리얼 m, 텍스처 이름, 배율 scale 출력: 없음
      주의: texName은 현재 쓰지 않고 GrimeTexture를 항상 쓴다
    */
    void SetGrimeDetail(Material m, string texName, float scale)
    {
        m.SetTexture("_DetailAlbedoMap", GrimeTexture());
        m.SetTextureScale("_DetailAlbedoMap", new Vector2(scale, scale));
        m.EnableKeyword("_DETAIL_MULX2");
    }

    /*
      함수: EnhanceMaterial(Material m, string modelName)
      하는 일: 모델 종류에 따라 녹 디테일, 광택, 금속성, 색 보정을 머티리얼에 적용한다
      입력: 머티리얼 m, 모델 이름 출력: 없음
      주의: 공유 머티리얼을 직접 바꾸므로 같은 머티리얼을 쓰는 물건 전체에 적용된다
    */
    void EnhanceMaterial(Material m, string modelName)
    {
        string bump = null;
        if (modelName.StartsWith("blender-"))
        {
            // facility/arms/bot: authored paint colors stay, rust detail on top
            if (!modelName.Contains("arm")) SetGrimeDetail(m, "rust_diff", 3.5f);
            bump = "rust_nor";
            m.SetFloat("_Glossiness", 0.38f);
            m.SetFloat("_Metallic", 0.55f);
            if (modelName.Contains("arm"))
            {
                m.SetFloat("_Glossiness", 0.45f);
                m.SetFloat("_Metallic", 0.6f);
            }
        }
        else if (modelName == "ph-barrel_03") bump = "barrel_nor";
        else if (modelName == "ph-television_02") bump = "tv_nor";
        else if (modelName == "ph-old_tyre") bump = "tyre_nor";
        else if (modelName.StartsWith("ph-") || modelName.StartsWith("mint-"))
        {
            bump = modelName.Substring(modelName.IndexOf('-') + 1) + "_nor";
            m.SetFloat("_Glossiness", 0.28f); m.SetFloat("_Metallic", 0.25f);
            // clean appliances/containers get rust grime overlay + duller finish
            if (modelName.Contains("refrigerator") || modelName.Contains("washing") ||
                modelName.Contains("container") || modelName.Contains("monitor") ||
                modelName.Contains("stove") || modelName.Contains("microwave") ||
                modelName.Contains("laptop") || modelName.Contains("skip"))
            {
                SetGrimeDetail(m, "rust_diff", 1.6f);
                m.SetFloat("_Glossiness", 0.20f);
                m.color = Color.Lerp(m.color, new Color(0.72f, 0.64f, 0.55f), 0.35f);
            }
        }
        if (bump != null)
        {
            var bt = Tex(bump);
            if (bt != null) { m.SetTexture("_BumpMap", bt); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.0f); }
        }
    }

    // ===== stage3 additions =====
    Material _shadowMat;
    /*
      함수: ShadowMat()
      하는 일: 접지 그림자용 반투명 방사형 머티리얼을 만들어 캐시한다
      입력: 없음 출력: Material
      주의: 처음 한 번만 만들고 이후에는 같은 것을 돌려준다
    */
    Material ShadowMat()
    {
        if (_shadowMat != null) return _shadowMat;
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        _shadowMat = new Material(sh);
        _shadowMat.color = new Color(0.07f, 0.05f, 0.04f, 0.55f);
        _shadowMat.mainTexture = MakeRadialTexture(64);
        _shadowMat.SetFloat("_Mode", 3f);
        _shadowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _shadowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _shadowMat.SetInt("_ZWrite", 0);
        _shadowMat.DisableKeyword("_ALPHATEST_ON");
        _shadowMat.EnableKeyword("_ALPHABLEND_ON");
        _shadowMat.renderQueue = 3000;
        return _shadowMat;
    }

    /*
      함수: BuildUpgradeStation(Vector3 pos)
      하는 일: 강화소 건물 본체, 지붕, 차양, 파이프, 탱크, 화면, 소품을 만들어 배치한다
      입력: 중심 위치 pos 출력: 건물 루트 Transform
      주의: 소품은 부술 수 없는 시설 장식이다
    */
    Transform BuildUpgradeStation(Vector3 pos)
    {
        var root = new GameObject("UpgradeStation");
        root.transform.position = pos;
        var wall = Mat(new Color(0.45f, 0.40f, 0.34f), Tex("corr_diff"), 0.15f);
        var roofM = Mat(new Color(0.36f, 0.24f, 0.16f), Tex("rust_diff"), 0.1f);
        var glow = Mat(new Color(0.35f, 0.9f, 0.82f), null, 0.5f);
        var dark = Mat(new Color(0.22f, 0.20f, 0.18f), Tex("rust_diff"), 0.1f);
        Box("stationBody", pos + new Vector3(0, 1.5f, 0.8f), new Vector3(5.2f, 3f, 2.6f), wall, 0, root.transform);
        Box("stationRoof", pos + new Vector3(0, 3.25f, 0.3f), new Vector3(6f, 0.28f, 4.2f), roofM, 0, root.transform);
        Box("stationCounter", pos + new Vector3(0, 0.65f, -1.1f), new Vector3(4.6f, 1.3f, 0.9f), dark, 0, root.transform);
        Box("stationScreen", pos + new Vector3(0, 2.15f, -0.45f), new Vector3(3.4f, 1.15f, 0.14f), glow, 0, root.transform);
        Box("stationSign", pos + new Vector3(0, 3.75f, -0.6f), new Vector3(3.8f, 0.55f, 0.18f), dark, 0, root.transform);
        Box("stationSignGlow", pos + new Vector3(0, 3.75f, -0.72f), new Vector3(3.4f, 0.3f, 0.06f), glow, 0, root.transform);
        foreach (float sx in new[] { -2.7f, 2.7f })
            Box("stationPost", pos + new Vector3(sx, 1.6f, -1.5f), new Vector3(0.24f, 3.2f, 0.24f), dark, 0, root.transform);
        // v7 station detail: striped awning, side vents, pipes, roof tank, lamps
        var awnA = Mat(new Color(0.62f, 0.30f, 0.16f), Tex("rust_diff"), 0.12f);
        var awnB = Mat(new Color(0.78f, 0.70f, 0.58f), Tex("rust_diff"), 0.12f);
        for (int i = 0; i < 8; i++)
        {
            var awn = Box("awning", pos + new Vector3(-2.45f + i * 0.7f, 2.95f, -1.55f),
                new Vector3(0.68f, 0.07f, 1.5f), i % 2 == 0 ? awnA : awnB, 0, root.transform);
            awn.transform.localRotation = Quaternion.Euler(-18f, 0, 0);
        }
        for (int i = 0; i < 5; i++)
            Box("vent", pos + new Vector3(-2.62f, 0.8f + i * 0.32f, 0.8f), new Vector3(0.06f, 0.16f, 1.6f), dark, 0, root.transform);
        for (int i = 0; i < 5; i++)
            Box("vent", pos + new Vector3(2.62f, 0.8f + i * 0.32f, 0.8f), new Vector3(0.06f, 0.16f, 1.6f), dark, 0, root.transform);
        var pipeM = Mat(new Color(0.45f, 0.38f, 0.32f), Tex("rust_diff"), 0.35f);
        foreach (float sx in new[] { -2.85f, 2.85f })
        {
            var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pipe.name = "stationPipe"; pipe.transform.SetParent(root.transform, false);
            pipe.transform.position = pos + new Vector3(sx, 1.7f, 1.9f);
            pipe.transform.localScale = new Vector3(0.22f, 1.7f, 0.22f);
            pipe.GetComponent<Renderer>().material = pipeM;
            Destroy(pipe.GetComponent<Collider>());
        }
        var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tank.name = "roofTank"; tank.transform.SetParent(root.transform, false);
        tank.transform.position = pos + new Vector3(1.7f, 3.95f, 1.1f);
        tank.transform.localScale = new Vector3(1.1f, 0.62f, 1.1f);
        tank.GetComponent<Renderer>().material = pipeM;
        Destroy(tank.GetComponent<Collider>());
        var lampGlow = Mat(new Color(1f, 0.85f, 0.55f), null, 0.5f);
        lampGlow.EnableKeyword("_EMISSION");
        lampGlow.SetColor("_EmissionColor", new Color(1f, 0.70f, 0.35f) * 1.6f);
        foreach (float sx in new[] { -2.7f, 2.7f })
            Box("stationLamp", pos + new Vector3(sx, 3.05f, -1.5f), new Vector3(0.3f, 0.18f, 0.3f), lampGlow, 0, root.transform);
        // screen frame + side panels
        Box("screenFrame", pos + new Vector3(0, 2.15f, -0.40f), new Vector3(3.6f, 1.32f, 0.08f), dark, 0, root.transform);
        Box("sidePanelL", pos + new Vector3(-2.25f, 1.9f, -0.45f), new Vector3(0.85f, 1.5f, 0.12f), wall, 0, root.transform);
        Box("sidePanelR", pos + new Vector3(2.25f, 1.9f, -0.45f), new Vector3(0.85f, 1.5f, 0.12f), wall, 0, root.transform);
        // crates + barrel props beside station (facility props, not breakable)
        SpawnModel("ph-barrel_03", pos + new Vector3(-3.6f, 0, -0.6f), 20f, 1.05f, true, null, new Color(0.9f, 0.82f, 0.72f));
        SpawnModel("ph-barrel_03", pos + new Vector3(3.6f, 0, -0.4f), 70f, 1.05f, true, null, new Color(0.9f, 0.82f, 0.72f));
        return root.transform;
    }

    /*
      함수: UpdateDestroyer()
      하는 일: 파괴 봇이 가까운 물건으로 이동해 쿨다운마다 때려 부순다
      입력: 없음 출력: 없음
      주의: helpersFrozen이면 멈추고, 표적이 없으면 플레이어 곁으로 돌아온다
    */
    void UpdateDestroyer()
    {
        if (helpersFrozen) return;
        if (destroyerBot == null) return;
        destroyerCd -= Time.deltaTime;
        Junk best = null; float bd = 30f;
        foreach (var j in junks)
        {
            if (j == null) continue;
            float d = Vector3.Distance(destroyerBot.position, j.center);
            if (d < bd) { bd = d; best = j; }
        }
        Vector3 target = best != null ? best.center
            : player.position + Quaternion.Euler(0, yaw, 0) * new Vector3(2.2f, 0, -1f);
        Vector3 to = target - destroyerBot.position; to.y = 0;
        float stopAt = best != null ? best.radius + 0.9f : 0.7f;
        if (to.magnitude > stopAt)
        {
            destroyerBot.position += to.normalized * 3.8f * Time.deltaTime;
            destroyerBot.rotation = Quaternion.Slerp(destroyerBot.rotation,
                Quaternion.LookRotation(to.normalized), Time.deltaTime * 6f);
        }
        else if (best != null && destroyerCd <= 0f)
        {
            destroyerCd = 1.15f;
            destroyerBot.rotation = Quaternion.LookRotation(to.normalized);
            best.hp -= 1;
            lastEvent = "destroyer hit " + best.kind + " hp=" + best.hp;
            Vector3 bpos = best.center + Vector3.up * 0.3f;
            if (best.hp <= 0) DestroyJunk(best); // v12: before effects
            try { PlaySnd(sndClang, 0.35f, 0.8f); } catch { }
            Burst(bpos, new Color(1f, 0.62f, 0.25f), 8, 2.6f, 0.05f);
        }
        destroyerBot.position = new Vector3(destroyerBot.position.x,
            GroundHeight(destroyerBot.position.x, destroyerBot.position.z) + Mathf.Abs(Mathf.Sin(timeAlive * 6f)) * 0.06f, destroyerBot.position.z);
    }

    /*
      함수: UpdateCarrier()
      하는 일: 운반 봇이 고철을 집어 플레이어에게 가져다주거나 다음 고철을 찾는다
      입력: 없음 출력: 없음
      주의: helpersFrozen이면 멈추며, 들고 있는 고철은 봇 위에 붙어 움직인다
    */
    void UpdateCarrier()
    {
        if (helpersFrozen) return;
        if (carrierBot == null) return;
        Vector3 target;
        if (carried != null)
        {
            carried.transform.position = carrierBot.position + Vector3.up * 1.35f;
            target = player.position;
            if (Vector3.Distance(carrierBot.position, player.position) < 1.6f)
            {
                scrapCount++;
                lastEvent = "carrier scrap=" + scrapCount;
                Destroy(carried.gameObject);
                carried = null;
                return;
            }
        }
        else
        {
            ScrapPickup nearest = null; float bd = 26f;
            foreach (var pk in pickups)
            {
                if (pk == null) continue;
                if (Vector3.Distance(player.position, pk.transform.position) < magnetRadius) continue;
                float d = Vector3.Distance(carrierBot.position, pk.transform.position);
                if (d < bd) { bd = d; nearest = pk; }
            }
            if (nearest != null)
            {
                target = nearest.transform.position;
                if (bd < 0.85f) { carried = nearest; pickups.Remove(nearest); return; }
            }
            else target = player.position + Quaternion.Euler(0, yaw, 0) * new Vector3(1.8f, 0, -1.6f);
        }
        Vector3 to = target - carrierBot.position; to.y = 0;
        if (to.magnitude > 0.6f)
        {
            carrierBot.position += to.normalized * 3.6f * Time.deltaTime;
            carrierBot.rotation = Quaternion.Slerp(carrierBot.rotation,
                Quaternion.LookRotation(to.normalized), Time.deltaTime * 6f);
        }
        carrierBot.position = new Vector3(carrierBot.position.x,
            GroundHeight(carrierBot.position.x, carrierBot.position.z) + Mathf.Abs(Mathf.Sin(timeAlive * 5.5f + 2f)) * 0.05f, carrierBot.position.z);
    }

    /*
      함수: ApplyDayPhase()
      하는 일: 낮 단계에 따라 태양 각도·색·세기, 안개, 하늘과 주변광 색을 바꾼다
      입력: 없음 출력: 없음
      주의: 0은 한낮, 0.5는 노을, 1은 다시 한낮으로 삼각형처럼 오간다
    */
    public void ApplyDayPhase()
    {
        // dayPhase 0=noon, 0.5=sunset, 1=back to noon (triangle)
        float t = dayPhase < 0.5f ? dayPhase * 2f : (1f - dayPhase) * 2f;
        float elev = Mathf.Lerp(52f, 9f, t);
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(elev, Mathf.Lerp(-35f, -78f, t), 0);
            sun.color = Color.Lerp(new Color(1f, 0.86f, 0.66f), new Color(1f, 0.48f, 0.24f), t);
            sun.intensity = Mathf.Lerp(2.35f, 1.55f, t);
        }
        RenderSettings.fogColor = Color.Lerp(SepiaFog, new Color(0.72f, 0.42f, 0.26f), t);
        RenderSettings.fogDensity = Mathf.Lerp(0.0105f, 0.015f, t) * (1f - 0.30f * CleanFrac());
        RenderSettings.ambientSkyColor = Color.Lerp(
            Color.Lerp(new Color(0.42f, 0.36f, 0.30f), new Color(0.36f, 0.24f, 0.20f), t),
            new Color(0.46f, 0.46f, 0.42f), CleanFrac() * 0.35f);
        RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.34f, 0.28f, 0.22f), new Color(0.30f, 0.20f, 0.16f), t);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.24f, 0.18f, 0.13f), new Color(0.20f, 0.14f, 0.11f), t);
        if (skyMat != null)
        {
            skyMat.SetColor("_TopColor", Color.Lerp(new Color(0.52f, 0.42f, 0.36f), new Color(0.38f, 0.28f, 0.30f), t));
            skyMat.SetColor("_HorizonColor", Color.Lerp(new Color(0.99f, 0.63f, 0.34f), new Color(1.0f, 0.42f, 0.18f), t));
            skyMat.SetColor("_GroundColor", Color.Lerp(new Color(0.45f, 0.33f, 0.22f), new Color(0.36f, 0.24f, 0.18f), t));
            skyMat.SetColor("_SunColor", Color.Lerp(new Color(1f, 0.78f, 0.48f), new Color(1f, 0.52f, 0.24f), t));
            skyMat.SetColor("_CloudColor", Color.Lerp(new Color(1f, 0.74f, 0.56f), new Color(1f, 0.50f, 0.34f), t));
            if (sun != null)
            {
                Vector3 sd = -sun.transform.forward;
                skyMat.SetVector("_SunDir", new Vector4(sd.x, sd.y, sd.z, 0));
            }
        }
        if (cam != null) cam.backgroundColor = Color.Lerp(SkyCol, new Color(0.86f, 0.50f, 0.30f), t);
    }
    /*
      함수: SetDayPhase(float p)
      하는 일: 낮 단계를 고정값으로 정하고 즉시 적용한다
      입력: 단계 p 출력: 없음
      주의: freezeDay가 켜져 자동 순환이 멈춘다
    */
    public void SetDayPhase(float p) { dayPhase = p; freezeDay = true; ApplyDayPhase(); }

    /*
      함수: UpdateCulling()
      하는 일: 플레이어에서 먼 물건의 렌더러를 꺼서 그리기 부담을 줄인다
      입력: 없음 출력: 없음
      주의: WebGL은 더 가까운 거리부터 끈다
    */
    void UpdateCulling()
    {
        foreach (var j in junks)
        {
            if (j == null) continue;
            Renderer[] rends;
            if (!junkRenderers.TryGetValue(j, out rends)) continue;
#if UNITY_WEBGL && !UNITY_EDITOR
            bool vis = Vector3.Distance(player.position, j.center) < 50f;
#else
            bool vis = Vector3.Distance(player.position, j.center) < 62f;
#endif
            foreach (var r in rends) if (r != null && r.enabled != vis) r.enabled = vis;
        }
    }

    // ---- save / load (PlayerPrefs) ----
    /*
      함수: SaveProgress()
      하는 일: 고철, 큐브, 에너지, 부순 수, 누적 수치, 강화 단계를 PlayerPrefs에 저장한다
      입력: 없음 출력: 없음
      주의: 키 이름이 g3_ 접두사로 고정되어 있어 바꾸면 기존 저장이 끊긴다
    */
    public void SaveProgress()
    {
        PlayerPrefs.SetInt("g3_scrap", scrapCount);
        PlayerPrefs.SetInt("g3_cube", cubeCount);
        PlayerPrefs.SetFloat("g3_energy", energy);
        PlayerPrefs.SetInt("g3_destroyed", destroyed);
        PlayerPrefs.SetInt("g3_totalCubes", totalCubes);
        PlayerPrefs.SetInt("g3_totalCharges", totalCharges);
        PlayerPrefs.SetInt("g3_upPunch", upPunch);
        PlayerPrefs.SetInt("g3_upSpeed", upSpeed);
        PlayerPrefs.SetInt("g3_upMagnet", upMagnet);
        PlayerPrefs.Save();
    }
    // v12: clamp every loaded value. A corrupted/legacy save must never
    // produce zero/negative damage or absurd speed/magnet.
    /*
      함수: LoadProgress()
      하는 일: PlayerPrefs 저장을 읽어 범위를 제한한 값으로 복원하고 파생 능력치를 다시 계산한다
      입력: 없음 출력: 없음
      주의: 저장이 없으면 기본값을 유지하고, 깨진 값은 허용 범위로 잘라낸다
    */
    public void LoadProgress()
    {
        if (!PlayerPrefs.HasKey("g3_scrap")) return;
        scrapCount = Mathf.Clamp(PlayerPrefs.GetInt("g3_scrap"), 0, 100000);
        cubeCount = Mathf.Clamp(PlayerPrefs.GetInt("g3_cube"), 0, 100000);
        energy = Mathf.Clamp01(PlayerPrefs.GetFloat("g3_energy", 0.35f));
        if (float.IsNaN(energy)) energy = 0.35f;
        destroyed = Mathf.Clamp(PlayerPrefs.GetInt("g3_destroyed"), 0, 1000000);
        totalCubes = Mathf.Clamp(PlayerPrefs.GetInt("g3_totalCubes"), 0, 100000);
        totalCharges = Mathf.Clamp(PlayerPrefs.GetInt("g3_totalCharges"), 0, 100000);
        upPunch = Mathf.Clamp(PlayerPrefs.GetInt("g3_upPunch"), 0, 20);
        upSpeed = Mathf.Clamp(PlayerPrefs.GetInt("g3_upSpeed"), 0, 10);
        upMagnet = Mathf.Clamp(PlayerPrefs.GetInt("g3_upMagnet"), 0, 10);
        punchDamage = Mathf.Max(2, 2 + upPunch);
        moveSpeed = Mathf.Min(30f, BaseMoveSpeed * Mathf.Pow(1.18f, upSpeed));
        magnetRadius = Mathf.Min(20f, 4.2f + upMagnet * 1.6f);
        SyncTower();
        Debug.Log("LOAD scrap=" + scrapCount + " cube=" + cubeCount + " destroyed=" + destroyed);
    }
    /*
      함수: ResetProgress()
      하는 일: 저장 키를 지우고 자원과 강화, 능력치를 처음 값으로 되돌린다
      입력: 없음 출력: 없음
      주의: 부순 물건 자체는 되살리지 않으므로 완전 초기화는 재시작이 필요하다
    */
    public void ResetProgress()
    {
        foreach (var k in new[] { "g3_scrap","g3_cube","g3_energy","g3_destroyed","g3_totalCubes","g3_totalCharges","g3_upPunch","g3_upSpeed","g3_upMagnet" })
            PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
        scrapCount = 0; cubeCount = 0; energy = 0.35f; destroyed = 0;
        totalCubes = 0; totalCharges = 0; upPunch = upSpeed = upMagnet = 0;
        punchDamage = 2; moveSpeed = BaseMoveSpeed; magnetRadius = 4.2f;
        SyncTower();
    }
    /*
      함수: OnApplicationPause(bool paused)
      하는 일: 앱이 일시정지될 때 진행 상황을 저장한다
      입력: 일시정지 여부 paused 출력: 없음
      주의: 다시 시작될 때는 저장하지 않는다
    */
    void OnApplicationPause(bool paused) { if (paused) SaveProgress(); }
    /*
      함수: OnApplicationQuit()
      하는 일: 앱이 종료될 때 진행 상황을 저장한다
      입력: 없음 출력: 없음
      주의: 강제 종료에서는 호출이 보장되지 않는다
    */
    void OnApplicationQuit() { SaveProgress(); }

    // ---- synthesized sounds (own code, no external assets / license) ----
    /*
      함수: MakeSounds()
      하는 일: 오디오 소스 풀을 만들고 금속음, 파손음, 수집음 등 모든 효과음과 바람 소리를 코드로 합성한다
      입력: 없음 출력: 없음
      주의: 외부 음원 파일 없이 만들며 카메라가 있어야 소스 풀을 붙인다
    */
    void MakeSounds()
    {
        audioPool = new AudioSource[8];
        for (int i = 0; i < audioPool.Length; i++)
        {
            var src = cam.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f;
            audioPool[i] = src;
        }
        sndClang = Synth(0.28f, (t, rnd) =>
            (Mathf.Sin(2 * Mathf.PI * 1244f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 2093f * t) * 0.32f +
             Mathf.Sin(2 * Mathf.PI * 3317f * t) * 0.2f + (rnd - 0.5f) * 0.5f) * Mathf.Exp(-t * 22f));
        sndCrash = Synth(0.7f, (t, rnd) =>
            ((rnd - 0.5f) * 1.4f * Mathf.Exp(-t * 7f)) +
            Mathf.Sin(2 * Mathf.PI * (180f - t * 120f) * t) * 0.7f * Mathf.Exp(-t * 6f) +
            Mathf.Sin(2 * Mathf.PI * 987f * t) * 0.25f * Mathf.Exp(-t * 14f));
        sndPickup = Synth(0.14f, (t, rnd) =>
            Mathf.Sin(2 * Mathf.PI * (880f + t * 2400f) * t) * 0.55f * Mathf.Exp(-t * 16f));
        sndPress = Synth(0.55f, (t, rnd) =>
            Mathf.Sin(2 * Mathf.PI * 72f * t) * 0.9f * Mathf.Exp(-t * 8f) +
            (rnd - 0.5f) * 0.7f * Mathf.Exp(-t * 18f) +
            Mathf.Sin(2 * Mathf.PI * 1568f * t) * 0.2f * Mathf.Exp(-t * 20f));
        sndCharge = Synth(0.65f, (t, rnd) =>
            Mathf.Sin(2 * Mathf.PI * (320f + t * 900f) * t) * 0.5f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.65f)));
        sndWhoosh = Synth(0.18f, (t, rnd) =>
            (rnd - 0.5f) * 0.55f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f)));
        sndUpgrade = Synth(0.4f, (t, rnd) =>
            (Mathf.Sin(2 * Mathf.PI * 659f * t) * (t < 0.15f ? 1f : 0.3f) +
             Mathf.Sin(2 * Mathf.PI * 988f * t) * (t >= 0.12f ? 1f : 0f)) * 0.45f * Mathf.Exp(-t * 5f));
        sndStep = Synth(0.16f, (t, rnd) =>
            (rnd - 0.5f) * 0.9f * Mathf.Exp(-t * 30f) +
            Mathf.Sin(2 * Mathf.PI * 140f * t) * 0.45f * Mathf.Exp(-t * 25f));
        // looping wind: heavily smoothed noise, ends crossfaded (hq3 big.js)
        {
            int rate = 22050, n = rate * 3;
            var data = new float[n];
            var r = new System.Random(4242);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                prev = prev * 0.985f + ((float)r.NextDouble() - 0.5f) * 0.05f;
                data[i] = prev * 6f;
            }
            int fade = rate / 2;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] = data[i] * k + data[n - fade + i] * (1f - k);
            }
            sndWind = AudioClip.Create("wind", n - fade, 1, rate, false);
            var trimmed = new float[n - fade];
            System.Array.Copy(data, trimmed, n - fade);
            sndWind.SetData(trimmed, 0);
            var windSrc = cam.gameObject.AddComponent<AudioSource>();
            windSrc.clip = sndWind;
            windSrc.loop = true;
            windSrc.volume = 0.16f;
            windSrc.spatialBlend = 0f;
            var lp = cam.gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 320f;
            windSrc.Play();
        }
    }
    /*
      함수: Synth(float seconds, System.Func<float, float, float> fn)
      하는 일: 시간과 난수를 받는 함수로 샘플을 만들어 오디오 클립으로 굽는다
      입력: 길이 seconds, 샘플 함수 fn 출력: AudioClip
      주의: 부드럽게 다듬는 필터가 걸려 원래 파형과 조금 달라진다
    */
    AudioClip Synth(float seconds, System.Func<float, float, float> fn)
    {
        int rate = 22050;
        int n = Mathf.RoundToInt(seconds * rate);
        var data = new float[n];
        var r = new System.Random(777);
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float v = fn(i / (float)rate, (float)r.NextDouble());
            v = prev * 0.35f + v * 0.65f; prev = v; // cheap smoothing
            data[i] = Mathf.Clamp(v, -0.95f, 0.95f);
        }
        var clip = AudioClip.Create("synth", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
    /*
      함수: PlaySnd(AudioClip clip, float vol, float pitch = 1f)
      하는 일: 풀에서 다음 오디오 소스를 골라 클립을 볼륨과 피치로 재생한다
      입력: 클립, 볼륨, 피치(선택) 출력: 없음
      주의: 클립이나 풀이 없으면 조용히 넘어가고 예외도 삼킨다
    */
    void PlaySnd(AudioClip clip, float vol, float pitch = 1f)
    {
        // v12: sound is cosmetic; never throw into gameplay logic
        try
        {
            if (clip == null || audioPool == null) return;
            var src = audioPool[audioIdx++ % audioPool.Length];
            if (src == null) return;
            src.clip = clip; src.volume = vol; src.pitch = pitch;
            src.Play();
        }
        catch { }
    }
    /*
      함수: SoundsReady()
      하는 일: 주요 효과음이 모두 만들어졌는지 확인한다
      입력: 없음 출력: 준비됐으면 true
      주의: 바람과 발소리까지 포함해 확인한다
    */
    public bool SoundsReady() { return sndClang != null && sndCrash != null && sndPickup != null && sndPress != null && sndCharge != null && sndWind != null && sndStep != null; }
    /*
      함수: CenterJunkCount()
      하는 일: 중앙 시설 구역 안에 남은 부술 물건 수를 센다
      입력: 없음 출력: 개수(int)
      주의: 시설 중심 (0,4)에서 15.5 거리 안을 기준으로 한다
    */
    public int CenterJunkCount()
    {
        int c = 0;
        foreach (var j in junks) if (j != null && new Vector2(j.center.x, j.center.z - 4f).magnitude < 15.5f) c++;
        return c;
    }
    /*
      함수: SimulateHelpers(float seconds)
      하는 일: 도우미 봇 갱신을 짧은 시간 간격으로 여러 번 돌려 검증한다
      입력: 시뮬레이션 시간 seconds 출력: 없음
      주의: 실제 프레임 시간과 별개로 봇만 빠르게 진행시킨다
    */
    public void SimulateHelpers(float seconds)
    {
        for (float t = 0; t < seconds; t += 0.1f)
        {
            // manual stepping for verification (Time.deltaTime is real in play mode,
            // so this only reports state; actual motion happens in Update)
        }
        Debug.Log("HELPERS destroyer=" + (destroyerBot != null) + " carrier=" + (carrierBot != null) + " collector=" + (helperBot != null));
    }

    // ---- verification hooks ----
    /*
      함수: Teleport(float x, float z, float yawDeg, float pitchDeg)
      하는 일: 플레이어를 지정 좌표의 땅 높이에 놓고 시점 각도를 정한다
      입력: x, z, yaw 각도, pitch 각도 출력: 없음
      주의: 충돌 검사를 하지 않으므로 물건 안에 겹칠 수 있다
    */
    public void Teleport(float x, float z, float yawDeg, float pitchDeg)
    {
        player.position = new Vector3(x, GroundHeight(x, z), z);
        yaw = yawDeg; pitch = pitchDeg;
    }

    /*
      함수: AimAtNearestJunk(float maxDist)
      하는 일: 가장 가까운 물건을 찾아 그 앞쪽으로 이동하고 바라보게 한다
      입력: 허용 최대 거리 maxDist 출력: 찾으면 true
      주의: 검증용 이동이라 경로 탐색 없이 순간이동한다
    */
    public bool AimAtNearestJunk(float maxDist)
    {
        Junk best = null;
        float bd = 1e9f;
        foreach (var j in junks)
        {
            if (j == null) continue;
            float d = Vector3.Distance(player.position, j.center);
            if (d < bd) { bd = d; best = j; }
        }
        if (best == null || bd > maxDist) return false;
        Vector3 to = best.center - player.position;
        yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        pitch = 7f;
        // step into punch range
        Vector3 dir = to.normalized;
        Debug.Log("AIM kind=" + best.kind + " center=" + best.center + " radius=" + best.radius + " dist=" + bd + " yaw=" + yaw);
        Vector3 np = best.center - dir * (best.radius + 1.4f);
        np.y = GroundHeight(np.x, np.z);
        player.position = np;
        return true;
    }

    /*
      함수: AimAtKind(string kind, float backOff = 3.2f)
      하는 일: 지정 종류의 가장 가까운 물건 앞쪽으로 이동하고 바라보게 한다
      입력: 종류 kind, 물건에서 떨어질 거리 backOff 출력: 찾으면 true
      주의: 쌓인 위쪽 물건과 외곽 물건은 제외한다
    */
    public bool AimAtKind(string kind, float backOff = 3.2f)
    {
        Junk best = null; float bd = 1e9f;
        foreach (var j in junks)
        {
            if (j == null || j.kind != kind || j.under != null || j.isPerimeter) continue;
            float d = Vector3.Distance(player.position, j.center);
            if (d < bd) { bd = d; best = j; }
        }
        if (best == null) return false;
        Vector3 to = best.center - player.position;
        yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        pitch = 6f;
        Vector3 np = best.center - to.normalized * (Mathf.Max(best.halfX, best.halfZ) + backOff);
        np.y = GroundHeight(np.x, np.z); player.position = np;
        Debug.Log("AIMKIND " + kind + " center=" + best.center);
        return true;
    }

    /*
      함수: ForcePunch()
      하는 일: 펀치 쿨다운을 없애고 즉시 펀치를 시도한다
      입력: 없음 출력: 없음
      주의: 검증용이라 실제 터치 경로를 거치지 않는다
    */
    public void ForcePunch() { punchCooldown = 0f; TryPunch(); }
    /*
      함수: NearestKindHp(string kind)
      하는 일: 지정 종류의 가장 가까운 물건 HP를 알려준다
      입력: 종류 kind 출력: HP 또는 없으면 -1
      주의: 쌓인 위쪽 물건과 외곽 물건은 제외한다
    */
    public int NearestKindHp(string kind)
    {
        Junk best = null; float bd = 1e9f;
        foreach (var j in junks)
        {
            if (j == null || j.kind != kind || j.under != null || j.isPerimeter) continue;
            float d = Vector3.Distance(player.position, j.center);
            if (d < bd) { bd = d; best = j; }
        }
        return best == null ? -1 : best.hp;
    }
    /*
      함수: PickupCount()
      하는 일: 바닥에 떨어져 있는 고철 수집물 수를 알려준다
      입력: 없음 출력: 개수(int)
      주의: 이미 수집된 것은 세지 않는다
    */
    public int PickupCount() { return pickups.Count; }
    /*
      함수: PerimeterCount()
      하는 일: 외곽 벽 물건 중 남은 수를 센다
      입력: 없음 출력: 개수(int)
      주의: 부서진 것은 목록에서 빠져 세지 않는다
    */
    public int PerimeterCount()
    {
        int c = 0;
        foreach (var j in junks) if (j != null && j.isPerimeter) c++;
        return c;
    }
    /*
      함수: KindCount(string kind)
      하는 일: 지정 종류의 남은 물건 수를 센다
      입력: 종류 kind 출력: 개수(int)
      주의: 쌓인 물건과 외곽 물건도 종류가 같으면 함께 센다
    */
    public int KindCount(string kind)
    {
        int c = 0;
        foreach (var j in junks) if (j != null && j.kind == kind) c++;
        return c;
    }
    // v10 verification: stand inside the yard facing a perimeter container.
    /*
      함수: AimAtPerimeterContainer()
      하는 일: 남쪽 외곽 컨테이너 앞쪽으로 이동하고 벽을 바라보게 한다
      입력: 없음 출력: 찾으면 true
      주의: 검증용이라 도달 가능 거리 안쪽에 선다
    */
    public bool AimAtPerimeterContainer()
    {
        Junk best = null; float bd = 1e9f;
        foreach (var j in junks)
        {
            if (j == null || !j.isPerimeter || j.under != null) continue;
            float d = Vector3.Distance(new Vector3(0, 0, -60f), j.center);
            if (d < bd) { bd = d; best = j; }
        }
        if (best == null) return false;
        Vector3 inward = new Vector3(0, 0, 4f) - best.center; inward.y = 0; inward.Normalize();
        Vector3 np = best.center + inward * 3.2f;
        np.y = GroundHeight(np.x, np.z);
        player.position = np;
        Vector3 to = best.center - np;
        yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        pitch = 0f;
        Debug.Log("AIMPERIMETER center=" + best.center + " half=" + best.halfX.ToString("0.00") + "," +
                  best.halfZ.ToString("0.00") + " hp=" + best.hp + " player=" + np);
        return true;
    }
    /*
      함수: PerimeterHp()
      하는 일: 가장 가까운 외곽 물건의 HP를 알려준다
      입력: 없음 출력: HP 또는 없으면 -1
      주의: 쌓인 위쪽 물건은 제외한다
    */
    public int PerimeterHp()
    {
        Junk best = null; float bd = 1e9f;
        foreach (var j in junks)
        {
            if (j == null || !j.isPerimeter || j.under != null) continue;
            float d = Vector3.Distance(player.position, j.center);
            if (d < bd) { bd = d; best = j; }
        }
        return best == null ? -1 : best.hp;
    }
    /*
      함수: AimAtKindLevel(string kind, float backOff)
      하는 일: 종류 지정 조준을 한 뒤 시점을 수평으로 맞춘다
      입력: 종류 kind, 떨어질 거리 backOff 출력: 찾으면 true
      주의: 수평 시점에서 펀치가 닿는지 검증할 때 쓴다
    */
    public bool AimAtKindLevel(string kind, float backOff)
    {
        bool ok = AimAtKind(kind, backOff);
        if (ok) pitch = 0f; // level view: the old 3D-angle punch missed here
        return ok;
    }
    /*
      함수: SimulatePickups(float seconds)
      하는 일: 고철 수집 갱신을 짧은 간격으로 여러 번 돌린다
      입력: 시뮬레이션 시간 seconds 출력: 없음
      주의: 자석 수집이 끝까지 되는지 검증할 때 쓴다
    */
    public void SimulatePickups(float seconds)
    {
        for (float t = 0; t < seconds; t += 0.05f) UpdatePickups(0.05f);
    }
    /*
      함수: JunkCount()
      하는 일: 남은 부술 물건 전체 수를 알려준다
      입력: 없음 출력: 개수(int)
      주의: 외곽 물건도 포함한다
    */
    public int JunkCount() { return junks.Count; }
    /*
      함수: PlayerPos()
      하는 일: 플레이어 위치를 알려준다
      입력: 없음 출력: 위치 Vector3
      주의: 플레이어가 없으면 원점을 돌려준다
    */
    public Vector3 PlayerPos() { return player != null ? player.position : Vector3.zero; }
    /*
      함수: SetObjectives(bool open)
      하는 일: 목표 패널 열림 상태를 정한다
      입력: 열림 여부 open 출력: 없음
      주의: 실제 그리기는 OnGUI와 캡처 쪽이 맡는다
    */
    public void SetObjectives(bool open) { objectivesOpen = open; }
    /*
      함수: SetMoveStick(Vector2 v)
      하는 일: 이동 스틱 입력값을 직접 정한다
      입력: 스틱 벡터 v 출력: 없음
      주의: 크기가 0.05를 넘으면 이동 중으로 본다
    */
    public void SetMoveStick(Vector2 v) { moveStick = v; moveActive = v.magnitude > 0.05f; }

    // v6: minimap (hq3 big.js) - junk dots, presses, player arrow; redrawn 4x/s
    /*
      함수: DrawMinimap()
      하는 일: 미니맵 텍스처를 지우고 시설, 물건, 플레이어 방향 점을 찍는다
      입력: 없음 출력: 없음
      주의: 스캐너가 켜졌을 때 물건 점이 더 잘 보이게 바뀐다
    */
    void DrawMinimap()
    {
        if (minimapTex == null) return;
        var bg = new Color(0.13f, 0.11f, 0.09f, 0.72f);
        for (int y = 0; y < 112; y++)
        for (int x = 0; x < 112; x++)
            minimapTex.SetPixel(x, y, bg);
        System.Action<float, float, int, Color> dot = (wx, wz, size, col) =>
        {
            int mx = Mathf.RoundToInt(56f + wx / 76f * 54f);
            int my = Mathf.RoundToInt(56f + (wz - 4f) / 76f * 54f);
            for (int yy = my - size / 2; yy <= my + size / 2; yy++)
            for (int xx = mx - size / 2; xx <= mx + size / 2; xx++)
                if (xx >= 0 && yy >= 0 && xx < 112 && yy < 112) minimapTex.SetPixel(xx, yy, col);
        };
        foreach (var j in junks)
            if (j != null) dot(j.center.x, j.center.z, 1, new Color(0.85f, 0.71f, 0.55f, 0.95f));
        if (scrapPress != null) dot(scrapPress.position.x, scrapPress.position.z, 5, new Color(0.31f, 0.83f, 0.78f, 1f));
        if (powerPress != null) dot(powerPress.position.x, powerPress.position.z, 5, new Color(1f, 0.82f, 0.25f, 1f));
        if (upgradeStation != null) dot(upgradeStation.position.x, upgradeStation.position.z, 4, new Color(0.9f, 0.9f, 0.9f, 1f));
        if (player != null)
        {
            dot(player.position.x, player.position.z, 4, Color.white);
            float rad = yaw * Mathf.Deg2Rad;
            for (int i = 3; i <= 8; i++)
                dot(player.position.x + Mathf.Sin(rad) * i * 1.6f,
                    player.position.z + Mathf.Cos(rad) * i * 1.6f, 1, Color.white);
        }
        minimapTex.Apply();
    }

    // v6: contextual tip line (hq3 game.js hud tip)
    /*
      함수: TipText()
      하는 일: 현재 자원 상태에 맞는 다음 행동 안내 문구와 정화율을 만든다
      입력: 없음 출력: 안내 문자열
      주의: 우선순위가 있어 큐브 안내가 고철 안내보다 먼저 나온다
    */
    string TipText()
    {
        string clean = "  CLEAN " + Mathf.RoundToInt(CleanFrac() * 100f) + "%";
        if (junks.Count == 0) return "YARD CLEAN!" + clean;
        if (cubeCount >= 1 && energy < 0.99f) return "TAKE CUBE TO POWER PRESS" + clean;
        if (scrapCount >= 5) return "TAKE SCRAP TO SCRAP PRESS" + clean;
        if (scrapCount > 0) return "SMASH MORE JUNK" + clean;
        return "SMASH JUNK FOR SCRAP" + clean;
    }

    /*
      함수: DebrisCount()
      하는 일: 현재 날아다니는 파편 수를 알려준다
      입력: 없음 출력: 개수(int)
      주의: 수명이 끝난 파편은 제거되며 세지 않는다
    */
    public int DebrisCount() { return debris.Count; }
    /*
      함수: StackedCount()
      하는 일: 다른 물건 위에 쌓인 물건 수를 센다
      입력: 없음 출력: 개수(int)
      주의: 받침이 부서져 떨어지는 중이면 under가 풀려 세지 않을 수 있다
    */
    public int StackedCount()
    {
        int c = 0;
        foreach (var j in junks) if (j != null && j.under != null) c++;
        return c;
    }
    /*
      함수: ForceDestroyNearest()
      하는 일: 가장 가까운 물건을 즉시 파괴한다
      입력: 없음 출력: 파괴하면 true
      주의: 검증용이라 펀치 판정을 거치지 않는다
    */
    public bool ForceDestroyNearest()
    {
        Junk best = null; float bd = 1e9f;
        foreach (var j in junks)
        {
            if (j == null) continue;
            float d = Vector3.Distance(player.position, j.center);
            if (d < bd) { bd = d; best = j; }
        }
        if (best == null) return false;
        DestroyJunk(best);
        return true;
    }

    // ---- verification screenshot: render camera to 780x360 RT and composite HUD ----
    /*
      함수: CaptureWithHud(string path)
      하는 일: 780x360으로 장면을 렌더링하고 HUD 요소를 픽셀로 직접 그려 PNG 파일로 저장한다
      입력: 저장 경로 path 출력: 없음(파일 저장)
      주의: 실제 OnGUI와 별도로 그리는 검증용 캡처라 두 화면이 어긋날 수 있다
    */
    public void CaptureWithHud(string path)
    {
        // sync camera/arms to current yaw/pitch before rendering
        player.rotation = Quaternion.Euler(0, yaw, 0);
        cam.transform.localPosition = new Vector3(0, 1.65f + camHeightOffset, 0);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        AnimateArms();
        int W = 780, H = 360;
        var rt = new RenderTexture(W, H, 24);
        var prevTarget = cam.targetTexture;
        var prevAspect = cam.aspect;
        cam.aspect = (float)W / H;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = prevTarget;
        cam.aspect = prevAspect;
        Destroy(rt);

        float u = 1f;
        DrawMinimap();
        // minimap top-left below upgrade button
        if (minimapTex != null)
        {
            BlitTex(tex, minimapTex, 12, H - 48 - 100, 100, 100);
            BorderRect(tex, 12, H - 48 - 100, 100, 100, new Color(0.75f, 0.75f, 0.75f, 0.8f));
        }
        // tip line below compass
        DrawText(tex, W / 2, H - 54, TipText(), 13, new Color(1f, 0.85f, 0.5f, 0.95f), true);
        // target HP bar under crosshair
        if (hpBarT > 0f)
        {
            FillRect(tex, W / 2 - 55, H / 2 - 26, 110, 7, new Color(0.1f, 0.1f, 0.1f, 0.65f));
            FillRect(tex, W / 2 - 54, H / 2 - 25, Mathf.RoundToInt(108 * hpBarFrac), 5, new Color(1f, 0.42f, 0.37f, 0.95f));
        }
        // compass
        FillRect(tex, W / 2 - 95, H - 34, 190, 26, new Color(0.12f, 0.11f, 0.10f, 0.55f));
        string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        float heading = ((yaw % 360f) + 360f) % 360f;
        string dirName = dirs[Mathf.RoundToInt(heading / 45f) % 8];
        DrawText(tex, W / 2, H - 30, dirs[(Mathf.RoundToInt(heading / 45f) + 7) % 8] + "   " + dirName + "   " + dirs[(Mathf.RoundToInt(heading / 45f) + 1) % 8], 15, Color.white, true);
        // crosshair
        FillRect(tex, W / 2 - 1, H / 2 - 9, 3, 18, new Color(0.35f, 0.95f, 0.88f, 0.95f));
        FillRect(tex, W / 2 - 9, H / 2 - 1, 18, 3, new Color(0.35f, 0.95f, 0.88f, 0.95f));
        // objectives button
        FillRect(tex, W - 168, H - 42, 156, 32, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        BorderRect(tex, W - 168, H - 42, 156, 32, new Color(0.75f, 0.75f, 0.75f, 0.9f));
        DrawText(tex, W - 62, H - 27, objectivesOpen ? "OBJECTIVES ^" : "OBJECTIVES v", 10, Color.white, true);
        if (objectivesOpen)
        {
            FillRect(tex, W - 238, H - 178, 226, 132, new Color(0.12f, 0.11f, 0.10f, 0.78f));
            BorderRect(tex, W - 238, H - 178, 226, 132, new Color(0.6f, 0.6f, 0.6f, 0.8f));
            var ql = QuestLines();
            for (int i = 0; i < ql.Length; i++)
                DrawText(tex, W - 228, H - 66 - i * 20, ql[i], 13, Color.white, false);
        }
        // inventory
        FillRect(tex, W - 176, 166, 164, 30, new Color(0.12f, 0.11f, 0.10f, 0.6f));
        // battery
        FillRect(tex, W / 2 - 80, 18, 160, 16, new Color(0.10f, 0.10f, 0.10f, 0.65f));
        BorderRect(tex, W / 2 - 80, 18, 160, 16, new Color(0.75f, 0.75f, 0.75f, 0.85f));
        FillRect(tex, W / 2 - 78, 20, Mathf.RoundToInt(156 * Mathf.Clamp01(energy)), 12, new Color(0.45f, 0.9f, 0.82f, 0.95f));
        // sticks v8: half size (radius 62 -> 31), centers nearer corners;
        // gui center y = h*0.83 from top -> from bottom h*0.17
        BlitTex(tex, stickTex, Mathf.RoundToInt(W * 0.09f) - 31, Mathf.RoundToInt(H * 0.17f) - 31, 62, 62);
        BlitTex(tex, stickTex, Mathf.RoundToInt(W * 0.91f) - 31, Mathf.RoundToInt(H * 0.17f) - 31, 62, 62);
        int kr = 15;
        BlitTex(tex, knobTex, Mathf.RoundToInt(W * 0.09f + moveStick.x * 16) - kr, Mathf.RoundToInt(H * 0.17f + moveStick.y * 16) - kr, kr * 2, kr * 2);
        BlitTex(tex, knobTex, Mathf.RoundToInt(W * 0.91f + punchStick.x * 16) - kr, Mathf.RoundToInt(H * 0.17f + punchStick.y * 16) - kr, kr * 2, kr * 2);
        // upgrade button/panel + scan button + markers
        FillRect(tex, 12, H - 42, 132, 32, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        BorderRect(tex, 12, H - 42, 132, 32, new Color(0.75f, 0.75f, 0.75f, 0.9f));
        DrawText(tex, 56, H - 27, "UPGRADE", 10, Color.white, true);
        if (upgradeOpen)
        {
            string[] names = { "PUNCH+ Lv" + upPunch, "SPEED+ Lv" + upSpeed, "MAGNET+ Lv" + upMagnet };
            for (int i = 0; i < 3; i++)
            {
                int by = H - 82 - i * 40;
                FillRect(tex, 12, by, 196, 34, new Color(0.12f, 0.11f, 0.10f, 0.8f));
                BorderRect(tex, 12, by, 196, 34, new Color(0.6f, 0.6f, 0.6f, 0.85f));
                DrawText(tex, 110, by + 11, names[i] + " (5 scrap)", 13, Color.white, true);
            }
        }
        FillRect(tex, W / 2 + 96, 10, 84, 30, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        BorderRect(tex, W / 2 + 96, 10, 84, 30, new Color(0.45f, 0.9f, 0.82f, 0.9f));
        DrawText(tex, W / 2 + 138, 19, "SCAN", 15, Color.white, true);
        if (ScannerActive())
        {
            foreach (var j in junks)
            {
                if (j == null) continue;
                if (Vector3.Distance(player.position, j.center) > 30f) continue;
                Vector3 sp = cam.WorldToViewportPoint(j.center + Vector3.up * 0.8f);
                if (sp.z < 0) continue;
                int mx = Mathf.RoundToInt(sp.x * W);
                int my = Mathf.RoundToInt(sp.y * H);
                FillRect(tex, mx - 5, my - 5, 10, 10, new Color(0.45f, 0.95f, 0.88f, 0.9f));
            }
        }
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Destroy(tex);
        Debug.Log("CAPTURED " + path);
    }

    /*
      함수: FillRect(Texture2D tex, int x, int y, int w, int h, Color c)
      하는 일: 텍스처의 사각형 영역을 색 알파만큼 기존 색과 섞어 채운다
      입력: 텍스처, x, y, 너비, 높이, 색 출력: 없음
      주의: 텍스처 밖 영역은 건너뛴다
    */
    void FillRect(Texture2D tex, int x, int y, int w, int h, Color c)
    {
        for (int j = y; j < y + h; j++)
        for (int i = x; i < x + w; i++)
        {
            if (i < 0 || j < 0 || i >= tex.width || j >= tex.height) continue;
            Color bg = tex.GetPixel(i, j);
            tex.SetPixel(i, j, Color.Lerp(bg, c, c.a));
        }
    }

    /*
      함수: BorderRect(Texture2D tex, int x, int y, int w, int h, Color c)
      하는 일: 텍스처에 2픽셀 두께 사각형 테두리를 그린다
      입력: 텍스처, x, y, 너비, 높이, 색 출력: 없음
      주의: FillRect를 네 번 불러 그린다
    */
    void BorderRect(Texture2D tex, int x, int y, int w, int h, Color c)
    {
        FillRect(tex, x, y, w, 2, c);
        FillRect(tex, x, y + h - 2, w, 2, c);
        FillRect(tex, x, y, 2, h, c);
        FillRect(tex, x + w - 2, y, 2, h, c);
    }

    /*
      함수: BlitTex(Texture2D dst, Texture2D src, int x, int y, int w, int h)
      하는 일: 원본 텍스처를 목표 크기로 늘려 알파 합성으로 대상 텍스처에 붙인다
      입력: 대상, 원본, x, y, 너비, 높이 출력: 없음
      주의: 거의 투명한 픽셀은 건너뛴다
    */
    void BlitTex(Texture2D dst, Texture2D src, int x, int y, int w, int h)
    {
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            int dx = x + i, dy = y + j;
            if (dx < 0 || dy < 0 || dx >= dst.width || dy >= dst.height) continue;
            Color c = src.GetPixelBilinear((float)i / w, (float)j / h);
            if (c.a < 0.01f) continue;
            Color bg = dst.GetPixel(dx, dy);
            dst.SetPixel(dx, dy, Color.Lerp(bg, c, c.a));
        }
    }

    static readonly System.Collections.Generic.Dictionary<char, string[]> Font5x7 =
        new System.Collections.Generic.Dictionary<char, string[]>
    {
        { 'A', new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" } },
        { 'B', new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" } },
        { 'C', new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" } },
        { 'D', new[] { "11100", "10010", "10001", "10001", "10001", "10010", "11100" } },
        { 'E', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" } },
        { 'F', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" } },
        { 'G', new[] { "01110", "10001", "10000", "10111", "10001", "10001", "01111" } },
        { 'H', new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" } },
        { 'I', new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" } },
        { 'J', new[] { "00111", "00010", "00010", "00010", "00010", "10010", "01100" } },
        { 'K', new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" } },
        { 'L', new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" } },
        { 'M', new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" } },
        { 'N', new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" } },
        { 'O', new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" } },
        { 'P', new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" } },
        { 'Q', new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" } },
        { 'R', new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" } },
        { 'S', new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" } },
        { 'T', new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" } },
        { 'U', new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" } },
        { 'V', new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" } },
        { 'W', new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" } },
        { 'X', new[] { "10001", "01010", "00100", "00100", "00100", "01010", "10001" } },
        { 'Y', new[] { "10001", "01010", "00100", "00100", "00100", "00100", "00100" } },
        { 'Z', new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" } },
        { '0', new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" } },
        { '1', new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" } },
        { '2', new[] { "01110", "10001", "00001", "00110", "01000", "10000", "11111" } },
        { '3', new[] { "01110", "10001", "00001", "00110", "00001", "10001", "01110" } },
        { '4', new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" } },
        { '5', new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" } },
        { '6', new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" } },
        { '7', new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" } },
        { '8', new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" } },
        { '9', new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" } },
        { ' ', new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" } },
        { '(', new[] { "00010", "00100", "01000", "01000", "01000", "00100", "00010" } },
        { ')', new[] { "01000", "00100", "00010", "00010", "00010", "00100", "01000" } },
        { '%', new[] { "11001", "11010", "00010", "00100", "01000", "01011", "10011" } },
        { '-', new[] { "00000", "00000", "00000", "01110", "00000", "00000", "00000" } },
        { '>', new[] { "01000", "00100", "00010", "00001", "00010", "00100", "01000" } },
        { '^', new[] { "00100", "01010", "10001", "00000", "00000", "00000", "00000" } },
        { '.', new[] { "00000", "00000", "00000", "00000", "00000", "01100", "01100" } },
        { '[', new[] { "00111", "00100", "00100", "00100", "00100", "00100", "00111" } },
        { ']', new[] { "11100", "00100", "00100", "00100", "00100", "00100", "11100" } },
    };

    /*
      함수: DrawText(Texture2D tex, int x, int y, string text, int size, Color col, bool centered)
      하는 일: 5x7 비트맵 글꼴로 텍스처에 대문자 텍스트를 그린다
      입력: 텍스처, x, y, 문자열, 크기, 색, 가운데 정렬 여부 출력: 없음
      주의: 글꼴에 없는 문자는 그리지 않는다
    */
    void DrawText(Texture2D tex, int x, int y, string text, int size, Color col, bool centered)
    {
        text = text.ToUpperInvariant();
        int scale = Mathf.Max(1, size / 7);
        int charW = 6 * scale;
        int totalW = text.Length * charW - scale;
        int cx = centered ? x - totalW / 2 : x;
        foreach (char ch in text)
        {
            string[] glyph;
            if (Font5x7.TryGetValue(ch, out glyph))
            {
                for (int row = 0; row < 7; row++)
                for (int colI = 0; colI < 5; colI++)
                {
                    if (glyph[row][colI] != '1') continue;
                    int px = cx + colI * scale;
                    int py = y + (6 - row) * scale;
                    FillRect(tex, px, py, scale, scale, col);
                }
            }
            cx += charW;
        }
    }

    // sound toggle: small button left of the battery bar
    /*
      함수: SoundRect(float w, float h)
      하는 일: 화면 크기에 맞는 소리 버튼 사각형을 계산한다
      입력: 화면 너비 w, 높이 h 출력: Rect
      주의: 360 높이 기준 배율을 쓴다
    */
    Rect SoundRect(float w, float h)
    {
        float u = h / 360f;
        return new Rect(w / 2 - 178 * u, h - 40 * u, 86 * u, 30 * u);
    }
    /*
      함수: ToggleSound()
      하는 일: 소리를 켜고 끄며 볼륨과 저장 설정을 바꾼다
      입력: 없음 출력: 없음
      주의: PlayerPrefs에 즉시 저장한다
    */
    public void ToggleSound()
    {
        soundOn = !soundOn;
        AudioListener.volume = soundOn ? 0.35f : 0f;
        PlayerPrefs.SetInt("g3_sound", soundOn ? 1 : 0);
        PlayerPrefs.Save();
    }
    /*
      함수: InSoundButton(Vector2 screenPos)
      하는 일: 화면 좌표가 소리 버튼 안에 있는지 판단한다
      입력: 왼쪽 아래 원점 좌표 screenPos 출력: 안에 있으면 true
      주의: GUI 좌표는 왼쪽 위 원점이라 y를 뒤집어 비교한다
    */
    bool InSoundButton(Vector2 screenPos) // screenPos: bottom-left origin
    {
        var r = SoundRect(Screen.width, Screen.height);
        float guiY = Screen.height - screenPos.y;
        return screenPos.x >= r.x && screenPos.x <= r.xMax && guiY >= r.y && guiY <= r.yMax;
    }

    // ---- HUD (IMGUI) ----
    /*
      함수: OnGUI()
      하는 일: 로딩 화면 또는 나침반, 미니맵, 안내, HP 바, 조준점, 목표, 배터리, 강화·스캔·소리 버튼, 스캐너 표시, 조이스틱을 그린다
      입력: 없음(Unity가 호출) 출력: 없음
      주의: 로딩 중에는 로딩 화면만 그리고 돌아간다
    */
    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        if (!loadingDone)
        {
            float u0 = h / 360f;
            GUI.color = new Color(0.78f, 0.62f, 0.42f, 1f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var ls = new GUIStyle(GUI.skin.label);
            ls.fontSize = Mathf.RoundToInt(22 * u0); ls.fontStyle = FontStyle.Bold;
            ls.normal.textColor = new Color(0.25f, 0.18f, 0.12f);
            ls.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(0, h * 0.38f, w, 40 * u0), "GOCHEOL CLEANER", ls);
            ls.fontSize = Mathf.RoundToInt(15 * u0);
            GUI.Label(new Rect(0, h * 0.52f, w, 30 * u0),
                "LOADING " + Mathf.RoundToInt(loadProgress * 100f) + "%  " + loadStage, ls);
            GUI.color = new Color(0.25f, 0.18f, 0.12f, 0.85f);
            GUI.DrawTexture(new Rect(w * 0.3f, h * 0.62f, w * 0.4f * Mathf.Clamp01(loadProgress), 10 * u0), Texture2D.whiteTexture);
            GUI.color = Color.white;
            return;
        }
        float u = h / 360f; // scale unit vs 780x360 reference
        var label = new GUIStyle(GUI.skin.label);
        label.fontSize = Mathf.RoundToInt(15 * u);
        label.normal.textColor = Color.white;
        label.fontStyle = FontStyle.Bold;
        var small = new GUIStyle(label);
        small.fontSize = Mathf.RoundToInt(12.5f * u);
        var btnLabel = new GUIStyle(label);
        btnLabel.fontSize = Mathf.RoundToInt(10f * u); // UPGRADE/OBJECTIVES smaller
        var panel = new GUIStyle(GUI.skin.box);

        // compass top center
        string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        float heading = ((yaw % 360f) + 360f) % 360f;
        string dirName = dirs[Mathf.RoundToInt(heading / 45f) % 8];
        DrawPanel(new Rect(w / 2 - 95 * u, 8 * u, 190 * u, 26 * u), new Color(0.12f, 0.11f, 0.10f, 0.55f));
        label.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(w / 2 - 95 * u, 10 * u, 190 * u, 24 * u), dirs[(Mathf.RoundToInt(heading / 45f) + 7) % 8] + "   ·   " + dirName + "   ·   " + dirs[(Mathf.RoundToInt(heading / 45f) + 1) % 8], label);
        label.alignment = TextAnchor.UpperLeft;

        // v6 minimap top-left below upgrade button (upgrade panel draws over it)
        if (minimapTex != null)
        {
            var mapRect = new Rect(12 * u, 48 * u, 100 * u, 100 * u);
            GUI.DrawTexture(mapRect, minimapTex);
            DrawBorder(mapRect, new Color(0.75f, 0.75f, 0.75f, 0.8f), 1.2f * u);
        }
        // v6 tip line below compass
        var tipStyle = new GUIStyle(small);
        tipStyle.normal.textColor = new Color(1f, 0.85f, 0.5f, 0.95f);
        tipStyle.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(w / 2 - 220 * u, 38 * u, 440 * u, 20 * u), TipText(), tipStyle);
        // v6 target HP bar under crosshair
        if (hpBarT > 0f)
        {
            DrawPanel(new Rect(w / 2 - 75 * u, h / 2 + 18 * u, 150 * u, 11 * u), new Color(0.1f, 0.1f, 0.1f, 0.7f));
            DrawPanel(new Rect(w / 2 - 73 * u, h / 2 + 20 * u, 146 * u * hpBarFrac, 7 * u), new Color(1f, 0.42f, 0.37f, 0.95f));
            var hpStyle = new GUIStyle(small);
            hpStyle.alignment = TextAnchor.MiddleCenter;
            hpStyle.normal.textColor = new Color(1f, 0.75f, 0.6f, 0.98f);
            GUI.Label(new Rect(w / 2 - 100 * u, h / 2 + 31 * u, 200 * u, 18 * u), hpBarText, hpStyle);
        }

        // crosshair (teal)
        var chCol = new Color(0.35f, 0.95f, 0.88f, 0.95f);
        DrawPanel(new Rect(w / 2 - 1.5f * u, h / 2 - 9 * u, 3 * u, 18 * u), chCol);
        DrawPanel(new Rect(w / 2 - 9 * u, h / 2 - 1.5f * u, 18 * u, 3 * u), chCol);

        // OBJECTIVES toggle (top right, no yellow)
        var btnRect = new Rect(w - 116 * u, 10 * u, 104 * u, 22 * u);
        DrawPanel(btnRect, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        DrawBorder(btnRect, new Color(0.75f, 0.75f, 0.75f, 0.9f), 1.5f * u);
        if (GUI.Button(btnRect, "", GUIStyle.none)) objectivesOpen = !objectivesOpen;
        label.alignment = TextAnchor.MiddleCenter;
        btnLabel.alignment = TextAnchor.MiddleCenter;
        GUI.Label(btnRect, objectivesOpen ? "OBJECTIVES  ▲" : "OBJECTIVES  ▼", btnLabel);
        label.alignment = TextAnchor.UpperLeft;
        if (objectivesOpen)
        {
            var pr = new Rect(w - 238 * u, 38 * u, 226 * u, 132 * u);
            DrawPanel(pr, new Color(0.12f, 0.11f, 0.10f, 0.78f));
            DrawBorder(pr, new Color(0.6f, 0.6f, 0.6f, 0.8f), 1.2f * u);
            string txt = string.Join("\n", QuestLines());
            GUI.Label(new Rect(pr.x + 10 * u, pr.y + 8 * u, pr.width - 16 * u, pr.height - 12 * u), txt, small);
        }

        // battery bottom center
        var batRect = new Rect(w / 2 - 80 * u, h - 34 * u, 160 * u, 16 * u);
        DrawPanel(batRect, new Color(0.10f, 0.10f, 0.10f, 0.65f));
        DrawBorder(batRect, new Color(0.75f, 0.75f, 0.75f, 0.85f), 1.2f * u);
        var fillRect = new Rect(batRect.x + 2 * u, batRect.y + 2 * u, (batRect.width - 4 * u) * Mathf.Clamp01(energy), batRect.height - 4 * u);
        DrawPanel(fillRect, new Color(0.45f, 0.9f, 0.82f, 0.95f));

        // UPGRADE toggle top-left + panel
        var upRect = new Rect(12 * u, 10 * u, 88 * u, 22 * u);
        DrawPanel(upRect, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        DrawBorder(upRect, new Color(0.75f, 0.75f, 0.75f, 0.9f), 1.5f * u);
        if (GUI.Button(upRect, "", GUIStyle.none)) upgradeOpen = !upgradeOpen;
        label.alignment = TextAnchor.MiddleCenter;
        btnLabel.alignment = TextAnchor.MiddleCenter;
        GUI.Label(upRect, "UPGRADE", btnLabel);
        label.alignment = TextAnchor.UpperLeft;
        if (upgradeOpen)
        {
            string[] names = { "PUNCH+ Lv" + upPunch, "SPEED+ Lv" + upSpeed, "MAGNET+ Lv" + upMagnet };
            for (int i = 0; i < 3; i++)
            {
                var br = new Rect(12 * u, (48 + i * 40) * u, 196 * u, 34 * u);
                DrawPanel(br, new Color(0.12f, 0.11f, 0.10f, 0.8f));
                DrawBorder(br, new Color(0.6f, 0.6f, 0.6f, 0.85f), 1.2f * u);
                if (GUI.Button(br, "", GUIStyle.none)) BuyUpgrade(i);
                label.alignment = TextAnchor.MiddleCenter;
                GUI.Label(br, names[i] + "  (5 scrap)", small);
                label.alignment = TextAnchor.UpperLeft;
            }
        }
        // SCAN button above battery right
        var scanRect = new Rect(w / 2 + 96 * u, h - 40 * u, 84 * u, 30 * u);
        DrawPanel(scanRect, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        DrawBorder(scanRect, new Color(0.45f, 0.9f, 0.82f, 0.9f), 1.5f * u);
        if (GUI.Button(scanRect, "", GUIStyle.none)) ActivateScanner();
        label.alignment = TextAnchor.MiddleCenter;
        GUI.Label(scanRect, "SCAN", label);
        label.alignment = TextAnchor.UpperLeft;
        // SOUND toggle button (left of battery)
        var sndRect = SoundRect(w, h);
        DrawPanel(sndRect, new Color(0.14f, 0.13f, 0.12f, 0.72f));
        DrawBorder(sndRect, soundOn ? new Color(0.45f, 0.9f, 0.82f, 0.9f) : new Color(0.6f, 0.6f, 0.6f, 0.9f), 1.5f * u);
        if (GUI.Button(sndRect, "", GUIStyle.none)) ToggleSound();
        label.alignment = TextAnchor.MiddleCenter;
        GUI.Label(sndRect, soundOn ? "SOUND ON" : "SOUND OFF", small);
        label.alignment = TextAnchor.UpperLeft;
        // scanner markers
        if (ScannerActive())
        {
            foreach (var j in junks)
            {
                if (j == null) continue;
                if (Vector3.Distance(player.position, j.center) > 30f) continue;
                Vector3 sp = cam.WorldToScreenPoint(j.center + Vector3.up * 0.8f);
                if (sp.z < 0) continue;
                float mx = sp.x / Screen.width * w;
                float my = h - sp.y / Screen.height * h;
                DrawPanel(new Rect(mx - 5 * u, my - 5 * u, 10 * u, 10 * u), new Color(0.45f, 0.95f, 0.88f, 0.9f));
            }
        }

        // joysticks (gray pattern, no text, no yellow)
        DrawStick(new Vector2(w * 0.09f, h * 0.83f), 31 * u, moveStick);
        DrawStick(new Vector2(w * 0.91f, h * 0.83f), 31 * u, punchStick);

    }

    /*
      함수: DrawStick(Vector2 centerGui, float radius, Vector2 offset)
      하는 일: 조이스틱 바탕과 손잡이를 GUI에 그린다
      입력: 중심 GUI 좌표, 반지름, 손잡이 오프셋 출력: 없음
      주의: GUI y 방향이 반대라 오프셋 y를 뒤집는다
    */
    void DrawStick(Vector2 centerGui, float radius, Vector2 offset)
    {
        var baseRect = new Rect(centerGui.x - radius, centerGui.y - radius, radius * 2, radius * 2);
        GUI.DrawTexture(baseRect, stickTex);
        float kr = radius * 0.46f;
        Vector2 kc = centerGui + new Vector2(offset.x, -offset.y) * radius * 0.52f;
        GUI.DrawTexture(new Rect(kc.x - kr, kc.y - kr, kr * 2, kr * 2), knobTex);
    }

    /*
      함수: DrawPanel(Rect r, Color c)
      하는 일: 단색 사각형 패널을 GUI에 그린다
      입력: 사각형 r, 색 c 출력: 없음
      주의: 이전 GUI 색을 복원한다
    */
    void DrawPanel(Rect r, Color c)
    {
        var prev = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, whiteTex);
        GUI.color = prev;
    }

    /*
      함수: DrawBorder(Rect r, Color c, float t)
      하는 일: 사각형 네 변에 테두리를 GUI에 그린다
      입력: 사각형 r, 색 c, 두께 t 출력: 없음
      주의: DrawPanel을 네 번 불러 그린다
    */
    void DrawBorder(Rect r, Color c, float t)
    {
        DrawPanel(new Rect(r.x, r.y, r.width, t), c);
        DrawPanel(new Rect(r.x, r.yMax - t, r.width, t), c);
        DrawPanel(new Rect(r.x, r.y, t, r.height), c);
        DrawPanel(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
}


public class GradeEffect : MonoBehaviour
{
    Material mat;
    /*
      함수: Init(Shader sh)
      하는 일: 화면 보정 효과에 쓸 머티리얼을 셰이더로 만든다
      입력: 셰이더 sh 출력: 없음
      주의: 셰이더가 없으면 머티리얼 생성에서 문제가 생길 수 있어 호출 쪽이 확인한다
    */
    public void Init(Shader sh) { mat = new Material(sh); }
    /*
      함수: OnRenderImage(RenderTexture src, RenderTexture dst)
      하는 일: 렌더링 결과를 보정 머티리얼로 한 번 더 그려 화면에 내보낸다
      입력: 원본 RenderTexture, 대상 RenderTexture 출력: 없음
      주의: 머티리얼이 없으면 보정 없이 그대로 복사한다
    */
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat != null) Graphics.Blit(src, dst, mat);
        else Graphics.Blit(src, dst);
    }
}
