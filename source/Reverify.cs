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

    static Vector2 PunchPos() { return new Vector2(Screen.width * 0.91f, Screen.height * 0.17f); }
    static Vector2 MoveCenter() { return new Vector2(Screen.width * 0.09f, Screen.height * 0.17f); }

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

    static Reverify() { EditorApplication.update += Tick; }

    static void Snap(Bootstrap b) { p0 = b.punchCount; h0 = b.hitCount; d0 = b.destroyed; }
    static void Report(string name, Bootstrap b)
    {
        Debug.Log("RV " + name + " punch=+" + (b.punchCount - p0) + " hit=+" + (b.hitCount - h0) +
                  " destroyed=+" + (b.destroyed - d0) + " junkLeft=" + b.JunkCount() + " last=" + b.lastEvent);
    }
    static void Capture(string name)
    {
        string path = Path.Combine(outDir, name);
        if (Bootstrap.Instance != null) Bootstrap.Instance.CaptureWithHud(path);
        Debug.Log("RV CAPTURE " + path);
    }

    static int tickCount = 0;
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
