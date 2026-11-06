using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RailwayAnimals.Editor
{
    public static class AndroidApkBuild
    {
        // Personal-playtest APKs only. Run explicitly with
        // -executeMethod RailwayAnimals.Editor.AndroidApkBuild.Build.
        public static void Build()
        {
            var adConfig = AssetDatabase.LoadAssetAtPath<AdMobConfig>("Assets/RailwayAnimals/Resources/AdMobConfig.asset");
            if (adConfig == null || !adConfig.useTestAds)
                throw new BuildFailedException("개인 플레이테스트 APK는 Use Test Ads가 켜져 있어야 합니다. 실제 광고 요청을 막기 위해 빌드를 중단합니다.");
            Debug.Log("APK_AD_MODE: GOOGLE_TEST_AD_UNITS (banner, interstitial, rewarded)");
            string output = Environment.GetEnvironmentVariable("RAILWAY_APK_OUTPUT");
            if (string.IsNullOrWhiteSpace(output))
                output = Path.GetFullPath("Builds/Android/RailwayAnimals.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            PlayerSettings.productName = "기찻길 동물들";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.railwayanimals.game");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("No enabled scenes for the Android APK.");
            AssetDatabase.SaveAssets();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Android APK build failed: {report.summary.result}, {report.summary.totalErrors} errors.");
            Debug.Log($"APK_BUILD_SUCCEEDED: {output} ({report.summary.totalSize} bytes)");
        }
    }
}
