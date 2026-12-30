// 개발자 안내: Unity 에디터 진단 도구. 문제 원인을 확인할 때 쓴다.
// 동작은 바꾸지 않고 주석만 추가했다.

using UnityEditor;
using UnityEngine;

// v12 diagnosis: prove the device-only punch bug mechanism.
// "Particles/Standard Unlit" is only referenced from code (Shader.Find),
// no .mat/prefab/scene references it, so it is stripped from the Android
// build -> Shader.Find returns null on device -> new Material(null) throws
// inside Burst(), which HitJunk called BEFORE the HP bar update and BEFORE
// the hp<=0 DestroyJunk check. Editor always has builtin shaders, so
// server playtests destroyed junk fine.
public static class Diag
{
    /*
      함수: Run()
      하는 일: 셰이더가 에디터에 있는지와 GUID, null 셰이더 머티리얼 생성 시 예외 여부, GraphicsSettings 존재를 로그로 진단하고 에디터를 종료한다
      입력: 없음 출력: 없음(로그 출력 후 종료)
      주의: 에디터에는 내장 셰이더가 항상 있어 실기기 스트리핑 문제를 그대로 재현하지는 못한다
    */
    public static void Run()
    {
        foreach (var name in new[] { "Particles/Standard Unlit", "Sprites/Default", "Standard" })
        {
            var sh = Shader.Find(name);
            string guid = "-"; long fileId = -1;
            bool ok = sh != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sh, out guid, out fileId);
            Debug.Log("DIAG shader '" + name + "' foundInEditor=" + (sh != null) +
                      " path=" + (sh != null ? AssetDatabase.GetAssetPath(sh) : "-") +
                      " guid=" + (ok ? guid : "-") + " fileId=" + (ok ? fileId.ToString() : "-"));
        }
        try
        {
            var m = new Material((Shader)null);
            Debug.Log("DIAG Material(null) did NOT throw, shader=" + (m.shader != null ? m.shader.name : "null"));
        }
        catch (System.Exception e)
        {
            Debug.Log("DIAG Material(null) THROWS " + e.GetType().Name + ": " + e.Message);
        }
        // GraphicsSettings always-included list (what survives stripping)
        var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        Debug.Log("DIAG graphicsSettings=" + (gs != null));
        EditorApplication.Exit(0);
    }
}
