using System.IO;
using UnityEditor;
using UnityEngine;

namespace SlimeVania.EditorTools
{
    /// <summary>
    /// iOS(iPhone/iPad)で遊ぶための設定と、Xcodeプロジェクトの書き出し。
    /// 画面の下30%がコントロールパネル(SlimeTouchPad)。縦持ちでも横持ちでも遊べる。
    /// </summary>
    public static class IosSetup
    {
        [MenuItem("Titan/iOS/設定を整える")]
        public static void Apply()
        {
            // 縦持ちと横持ちの両方(さかさまの縦持ちだけ外す)。画面は自動で回る。
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.statusBarHidden = true;
            // 下端・左右の端から指を滑らせても、すぐにはホームへ戻らない(十字キーやABXYは端に近い)
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            PlayerSettings.iOS.hideHomeButton = true;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            AssetDatabase.SaveAssets();
            Debug.Log("iOS設定を整えました(縦横どちらも / 端のスワイプを遅らせる / ステータスバーなし)");
        }

        /// <summary>Xcodeプロジェクトを ../iOS_Build に書き出す。Xcodeで開いて実機かシミュレータへ。</summary>
        [MenuItem("Titan/iOS/Xcodeプロジェクトを書き出す")]
        public static void Build()
        {
            Apply();
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../iOS_Build"));
            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            var options = new BuildPlayerOptions { scenes = scenes.ToArray(), locationPathName = output, target = BuildTarget.iOS, options = BuildOptions.None };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("iOSビルド: " + report.summary.result + " → " + output + " (" + report.summary.totalSize / 1048576 + " MB, エラー " + report.summary.totalErrors + ")");
        }

        /// <summary>Xcodeのシミュレータ用に書き出す(../iOS_Sim)。実機用とは SDK が違う。</summary>
        [MenuItem("Titan/iOS/シミュレータ用に書き出す")]
        public static void BuildSimulator()
        {
            Apply();
            var before = PlayerSettings.iOS.sdkVersion;
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
            try
            {
                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../iOS_Sim"));
                var scenes = new System.Collections.Generic.List<string>();
                foreach (var sc in EditorBuildSettings.scenes) if (sc.enabled) scenes.Add(sc.path);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes.ToArray(), locationPathName = output, target = BuildTarget.iOS, options = BuildOptions.None });
                Debug.Log("iOSシミュレータ用ビルド: " + report.summary.result + " → " + output + " (エラー " + report.summary.totalErrors + ")");
            }
            finally { PlayerSettings.iOS.sdkVersion = before; }
        }
    }
}
