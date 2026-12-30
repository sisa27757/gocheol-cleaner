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
