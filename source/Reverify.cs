// 개발자 안내: Unity 에디터 재검증 도구. 수정 뒤 동작을 다시 확인하는 데 쓴다.
// 동작은 바꾸지 않고 주석만 추가했다.

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Independent re-verification harness (2026-12-29, user: "다시 검증해").
// Deliberately separate from Tools.Shoot schedule; all punches go through
// Bootstrap.QueueTouch -> HandleInput (real touch path).
public static class Reverify
{
    static int frame = 0, lastPlayerFrame = -1, loadFrames = 0;
    static bool loadLogged = false;
    static int p0, h0, d0;               // counter snapshot at stage start
    static Vector3 speedStart; static float speedT0;
    static int lastCarHp = -99; static string carHpSeq = "";
    static string outDir;

    /*
      함수: PunchPos()
      하는 일: 펀치 스틱 중심의 화면 좌표를 계산한다
      입력: 없음 출력: Vector2 좌표
      주의: 화면 너비·높이 비율 기준이라 해상도가 바뀌어도 같은 위치를 가리킨다
    */
    static Vector2 PunchPos() { return new Vector2(Screen.width * 0.91f, Screen.height * 0.17f); }
    /*
      함수: MoveCenter()
      하는 일: 이동 스틱 중심의 화면 좌표를 계산한다
      입력: 없음 출력: Vector2 좌표
      주의: 화면 너비·높이 비율 기준이라 해상도가 바뀌어도 같은 위치를 가리킨다
    */
    static Vector2 MoveCenter() { return new Vector2(Screen.width * 0.09f, Screen.height * 0.17f); }

    /*
      함수: Run()
      하는 일: 재검증을 시작한다. 빌드 타깃을 Standalone으로 바꾸고 Setup 뒤 플레이 모드를 켠다
      입력: 없음 출력: 없음
      주의: Tools.Shoot와 별도 스케줄이라 서로 섞어 돌리지 않는다
    */
    public static void Run()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64);
        Tools.Setup();
        outDir = Path.GetFullPath("verify");
        Directory.CreateDirectory(outDir);
        SessionState.SetBool("gocheolReverify", true);
        SessionState.SetInt("gocheolReverifyFrame", 0);
        frame = 0; lastPlayerFrame = -1; loadFrames = 0; loadLogged = false;
        Debug.Log("RV RUN armed");
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying = true;
    }

    /*
      함수: Reverify()
      하는 일: 정적 생성자. 에디터 업데이트에 Tick을 연결해 재검증 스케줄이 돌게 한다
      입력: 없음 출력: 없음
      주의: 클래스가 처음 쓰일 때 한 번만 실행된다
    */
    static Reverify() { EditorApplication.update += Tick; }

    /*
      함수: Snap(Bootstrap b)
      하는 일: 단계 시작 시점의 펀치·명중·파괴 카운터를 저장한다
      입력: Bootstrap b 출력: 없음
      주의: Report의 증가분 계산 기준이 된다
    */
    static void Snap(Bootstrap b) { p0 = b.punchCount; h0 = b.hitCount; d0 = b.destroyed; }
    /*
      함수: Report(string name, Bootstrap b)
      하는 일: 단계 동안 늘어난 펀치·명중·파괴 수와 남은 물건, 마지막 이벤트를 로그로 남긴다
      입력: 단계 이름 name, Bootstrap b 출력: 없음(로그 출력)
      주의: Snap을 먼저 부르지 않으면 증가분이 어긋난다
    */
    static void Report(string name, Bootstrap b)
    {
        Debug.Log("RV " + name + " punch=+" + (b.punchCount - p0) + " hit=+" + (b.hitCount - h0) +
                  " destroyed=+" + (b.destroyed - d0) + " junkLeft=" + b.JunkCount() + " last=" + b.lastEvent);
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
        Debug.Log("RV CAPTURE " + path);
    }

    static int tickCount = 0;
    /*
      함수: Tick()
      하는 일: 프레임 스케줄에 따라 실제 터치 경로로 속도, 단타, 길게 누르기, 멀티터치, 시점 드래그 후 펀치, 자동차 파괴를 검증한다
      입력: 없음(에디터 업데이트가 호출) 출력: 없음
      주의: 로딩이 끝나고 플레이어 프레임이 바뀔 때만 진행하며, 예외 시 종료 코드 3으로 끝낸다
    */
    static void Tick()
    {
        if (!SessionState.GetBool("gocheolReverify", false)) return;
        if (!EditorApplication.isPlaying) return;
        if (++tickCount % 200 == 0)
            Debug.Log("RV TICK " + tickCount + " frame=" + frame + " inst=" + (Bootstrap.Instance != null) +
                      " loadingDone=" + (Bootstrap.Instance != null && Bootstrap.Instance.loadingDone) +
                      " playerFrame=" + (Bootstrap.Instance != null ? Bootstrap.Instance.playerFrame : -1));
        if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("verify");
        var b = Bootstrap.Instance;
        if (b == null) return;
        if (!b.loadingDone)
        {
            loadFrames++;
            if (!loadLogged) { loadLogged = true; Debug.Log("RV LOADING firstSeen progress=" + b.loadProgress + " stage=" + b.loadStage); }
            return;
        }
        if (b.playerFrame == lastPlayerFrame) return;
        lastPlayerFrame = b.playerFrame;
        frame++;
        try
        {
            if (frame == 5)
            {
                b.ResetProgress();
                b.SetDayPhase(0.10f);
                b.helpersFrozen = true;
                b.touchInjectionActive = true;
                Debug.Log("RV INIT loadFramesBeforeDone=" + loadFrames + " junk=" + b.JunkCount() +
                          " junkTarget=" + Bootstrap.JunkTarget + " centerJunk=" + b.CenterJunkCount() +
                          " mapRadius=" + Bootstrap.MapRadius + " dmg=" + b.punchDamage +
                          " moveSpeed=" + b.moveSpeed + " baseSpeed=" + Bootstrap.BaseMoveSpeed +
                          " screen=" + Screen.width + "x" + Screen.height + " sounds=" + b.SoundsReady());
                b.Teleport(0, -7, 0, 3);
            }
            else if (frame == 15) Capture("unity-v9-reverify-start-780x360.png");
            // --- speed: full-forward move stick in empty center, 60 player frames ---
            else if (frame == 25)
            {
                b.Teleport(0, -10, 0, 0);
                speedStart = b.PlayerPos(); speedT0 = Time.time;
                b.QueueTouch(3, MoveCenter(), TouchPhase.Began);
            }
            else if (frame > 25 && frame < 85)
                b.QueueTouch(3, MoveCenter() + new Vector2(0, Screen.height * 0.11f), TouchPhase.Stationary);
            else if (frame == 85)
            {
                b.QueueTouch(3, MoveCenter(), TouchPhase.Ended);
                float dt = Time.time - speedT0;
                float dist = Vector3.Distance(b.PlayerPos(), speedStart);
                Debug.Log("RV SPEED dist=" + dist.ToString("0.00") + " dt=" + dt.ToString("0.00") +
                          " measured=" + (dist / dt).ToString("0.00") + " expected=" + b.moveSpeed);
            }
            // --- A: single tap on punch circle vs barrel (hp2, dmg2 => 1 hit) ---
            else if (frame == 105)
            {
                bool ok = b.AimAtKindLevel("barrel", 0.6f); Snap(b);
                Debug.Log("RV A-TAP aim=" + ok + " barrelHp=" + b.NearestKindHp("barrel"));
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame == 107) b.QueueTouch(7, PunchPos(), TouchPhase.Ended);
            else if (frame == 135) Report("A-TAP barrel", b);
            // --- B: hold vs fridge (hp4 => 2 hits) ---
            else if (frame == 155)
            {
                bool ok = b.AimAtKindLevel("fridge", 0.8f); Snap(b);
                Debug.Log("RV B-HOLD aim=" + ok + " fridgeHp=" + b.NearestKindHp("fridge"));
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame > 155 && frame < 245) b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
            else if (frame == 245) { b.QueueTouch(7, PunchPos(), TouchPhase.Ended); Report("B-HOLD fridge", b); }
            // --- C: multitouch move+punch vs washer (hp4 => 2 hits) ---
            else if (frame == 265)
            {
                bool ok = b.AimAtKindLevel("washer", 0.8f); Snap(b);
                Debug.Log("RV C-MULTI aim=" + ok + " washerHp=" + b.NearestKindHp("washer"));
                b.QueueTouch(3, MoveCenter() + new Vector2(0, Screen.height * 0.06f), TouchPhase.Began);
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame > 265 && frame < 355)
            {
                b.QueueTouch(3, MoveCenter() + new Vector2(0, Screen.height * 0.06f), TouchPhase.Stationary);
                b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
            }
            else if (frame == 355)
            {
                b.QueueTouch(3, MoveCenter(), TouchPhase.Ended);
                b.QueueTouch(7, PunchPos(), TouchPhase.Ended);
                Report("C-MULTI washer", b);
            }
            // --- D: look-drag then slide into punch zone vs tv (hp2 => 1 hit) ---
            else if (frame == 375)
            {
                bool ok = b.AimAtKindLevel("tv", 0.6f); Snap(b);
                Debug.Log("RV D-LOOKSLIDE aim=" + ok + " tvHp=" + b.NearestKindHp("tv"));
                b.QueueTouch(7, new Vector2(Screen.width * 0.65f, Screen.height * 0.85f), TouchPhase.Began);
            }
            else if (frame == 380) b.QueueTouch(7, new Vector2(Screen.width * 0.68f, Screen.height * 0.80f), TouchPhase.Moved);
            else if (frame == 385) b.QueueTouch(7, PunchPos(), TouchPhase.Moved);
            else if (frame > 385 && frame < 455) b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
            else if (frame == 455) { b.QueueTouch(7, PunchPos(), TouchPhase.Ended); Report("D-LOOKSLIDE tv", b); }
            // --- E: one car to death, HP sequence per hit ---
            else if (frame == 475)
            {
                bool ok = b.AimAtKindLevel("car", 1.0f); Snap(b);
                lastCarHp = b.NearestKindHp("car"); carHpSeq = "" + lastCarHp;
                Debug.Log("RV E-CAR aim=" + ok + " carHp=" + lastCarHp);
                b.QueueTouch(7, PunchPos(), TouchPhase.Began);
            }
            else if (frame > 475 && frame < 700)
            {
                b.QueueTouch(7, PunchPos(), TouchPhase.Stationary);
                int hp = b.NearestKindHp("car");
                if (hp != lastCarHp) { carHpSeq += "->" + hp; lastCarHp = hp; }
                if (frame == 540) Capture("unity-v9-reverify-car-punch-780x360.png");
            }
            else if (frame == 700)
            {
                b.QueueTouch(7, PunchPos(), TouchPhase.Ended);
                Debug.Log("RV E-CAR hpSeq=" + carHpSeq);
                Report("E-CAR hold", b);
                Capture("unity-v9-reverify-car-destroyed-780x360.png");
            }
            else if (frame == 720)
            {
                Debug.Log("RV FINAL junk=" + b.JunkCount() + " centerJunk=" + b.CenterJunkCount() +
                          " punch=" + b.punchCount + " hit=" + b.hitCount + " destroyed=" + b.destroyed);
                SessionState.SetBool("gocheolReverify", false);
                EditorApplication.isPlaying = false;
                EditorApplication.Exit(0);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("RV ERROR " + e);
            EditorApplication.Exit(3);
        }
    }
}
