// 개발자 안내: WebGL 빌드 도구. GitHub Pages에 올릴 웹 빌드를 만들 때 쓴다.
// 동작은 바꾸지 않고 주석만 추가했다.

using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// OneStore Web: WebGL build tuned for in-app webview (black-screen fix).
// - dataCaching OFF: IndexedDB can hang in webviews -> black screen.
// - initial memory 256MB: 32MB + growth can fail in webviews.
// - index.html: loading visible immediately, errors shown on screen
//   (no alert), rotate notice non-blocking, DPR 1.0, ONE store SDK
//   injected but game starts even if SDK fails.
public static class WebGLBuild
{
    public static void BuildWeb()
    {
        Tools.Setup();
        OptimizeAssetsForWeb();
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = false;
        PlayerSettings.WebGL.initialMemorySize = 256;
        PlayerSettings.WebGL.maximumMemorySize = 1024;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
        PlayerSettings.runInBackground = true;
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.High);
        Directory.CreateDirectory("Build/WebGL");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result == BuildResult.Succeeded) PatchIndexHtml();
        Debug.Log("WEBGL_BUILD_RESULT: " + report.summary.result +
                  " errors=" + report.summary.totalErrors +
                  " size=" + report.summary.totalSize);
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(2);
    }


    // Size first (user: game is heavy): cap textures for WebGL only
    // (diffuse 512, normal 256, crunch), compress meshes, drop unused
    // FBX import data. Android import settings stay as Tools.Setup set.
    static void OptimizeAssetsForWeb()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Textures" }))
        {
            string tp = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) continue;
            bool isNormal = tp.Contains("_nor.");
            var ps = ti.GetPlatformTextureSettings("WebGL");
            ps.overridden = true;
            ps.maxTextureSize = isNormal ? 256 : 512;
            ps.textureCompression = TextureImporterCompression.Compressed;
            ps.crunchedCompression = !isNormal;
            ps.compressionQuality = 50;
            ti.SetPlatformTextureSettings(ps);
            if (ti.anisoLevel != 1) ti.anisoLevel = 1;
            ti.SaveAndReimport();
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            mi.meshCompression = ModelImporterMeshCompression.High;
            mi.optimizeMeshVertices = true;
            mi.optimizeMeshPolygons = true;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.animationType = ModelImporterAnimationType.None; // no clips used
            mi.SaveAndReimport();
        }
        AssetDatabase.Refresh();
        Debug.Log("WEBGL_ASSETS_OPTIMIZED");
    }

    static void PatchIndexHtml()
    {
        string path = "Build/WebGL/index.html";
        string html = File.ReadAllText(path);
        html = html.Replace("<title>Unity Web Player | Gocheol Cleaner</title>",
            "<title>철거 시뮬레이션</title>");
        // DPR 1.0 for webview memory/perf
        html = html.Replace("// config.devicePixelRatio = 1;",
            "config.devicePixelRatio = 1;");
        // SDK + error overlay + visible loading, injected before </head>
        string head = @"<style>body{background:#201409}#unity-canvas{background:#201409}</style>
<script>
window.__showErr=function(m){var e=document.getElementById('err-box');if(!e){e=document.createElement('div');e.id='err-box';e.style.cssText='position:fixed;left:8px;right:8px;bottom:8px;z-index:999;background:#7a1a1a;color:#fff;font-family:sans-serif;font-size:14px;padding:10px;border-radius:8px;white-space:pre-wrap';document.body.appendChild(e);}e.textContent='오류: '+m;};
window.addEventListener('error',function(ev){window.__showErr(ev.message||'unknown');});
window.addEventListener('unhandledrejection',function(ev){window.__showErr(String(ev.reason));});
/* ONE store H5 Game SDK v1.2.0 - game runs even if this fails */
(function(){
  var resolveReady;
  var bridge={sdk:null,initialized:false,lastProgress:0,gameReady:new Promise(function(r){resolveReady=r}),markGameReady:function(){resolveReady()},reportProgress:function(p){bridge.lastProgress=p;if(bridge.sdk&&bridge.initialized){try{bridge.sdk.setLoadingProgress(Math.min(99,Math.round(p*100)));}catch(e){}}}};
  window.__onestoreBridge=bridge;
  setTimeout(function(){resolveReady()},8000);
  try{
    import('https://h5sdk.onestore.net/lib/v1.2.0/onestore-h5-sdk.min.js')
    .then(function(mod){
      var sdk=mod.createSDK(); bridge.sdk=sdk;
      sdk.on('pause',function(){}); sdk.on('resume',function(){}); sdk.on('exit',function(){});
      if(sdk.onBackPressed)sdk.onBackPressed(function(){return false});
      return sdk.initializeAsync().then(function(info){
        if(info&&info.err)return;
        bridge.initialized=true;
        try{sdk.setLoadingProgress(Math.max(10,Math.round(bridge.lastProgress*100)));}catch(e){}
        return bridge.gameReady.then(function(){
          try{sdk.setLoadingProgress(100);}catch(e){}
          return sdk.startGameAsync().catch(function(){});
        });
      });
    }).catch(function(){});
  }catch(e){}
})();
</script>
</head>";
        html = html.Replace("</head>", head);
        // loading text + non-blocking rotate banner
        html = html.Replace("<div id=\"unity-warning\"> </div>",
            "<div id=\"unity-warning\"> </div>\n      <div id=\"loading-text\" style=\"position:absolute;top:58%;width:100%;text-align:center;color:#fff;font-family:sans-serif;font-size:20px;z-index:10;\">철거 시뮬레이션 로딩 중... 0%</div>\n      <div id=\"rotate-notice\" style=\"display:none;position:fixed;top:0;left:0;right:0;z-index:99;background:rgba(26,18,11,.85);color:#fff;text-align:center;padding:10px;font-family:sans-serif;font-size:16px;pointer-events:none;\">폰을 가로로 돌리면 더 잘 보여요</div>");
        html = html.Replace("document.querySelector(\"#unity-progress-bar-full\").style.width = 100 * progress + \"%\";",
            "document.querySelector(\"#unity-progress-bar-full\").style.width = 100 * progress + \"%\"; var lt=document.querySelector('#loading-text'); if(lt) lt.textContent='철거 시뮬레이션 로딩 중... '+Math.round(100*progress)+'%'; if(window.__onestoreBridge)window.__onestoreBridge.reportProgress(progress);");
        html = html.Replace("document.querySelector(\"#unity-loading-bar\").style.display = \"none\";",
            "document.querySelector(\"#unity-loading-bar\").style.display = \"none\"; if(window.__onestoreBridge)window.__onestoreBridge.markGameReady(); var lt2=document.querySelector('#loading-text'); if(lt2) lt2.style.display='none';");
        // alert -> on-screen error
        html = html.Replace("alert(message);",
            "window.__showErr(message); var lt3=document.querySelector('#loading-text'); if(lt3) lt3.textContent='실행에 실패했어요. 아래 오류를 확인해주세요.';");
        html = html.Replace("</body>",
            "<script>function chkRot(){var n=document.querySelector('#rotate-notice');if(n)n.style.display=(window.innerHeight>window.innerWidth)?'block':'none';}window.addEventListener('resize',chkRot);chkRot();</script>\n  </body>");
        File.WriteAllText(path, html);
        Debug.Log("WEBGL_INDEX_PATCHED");
    }
}
