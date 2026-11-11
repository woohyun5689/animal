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
        enum Package { PersonalApk, PlayTesting, PlayProduction }

        public static void Build() => BuildAndroid(Package.PersonalApk);
        public static void BuildPlayBundle() => BuildAndroid(Package.PlayTesting);
        public static void BuildProductionPlayBundle() => BuildAndroid(Package.PlayProduction);

        static void BuildAndroid(Package package)
        {
            bool playBundle = package != Package.PersonalApk;
            bool productionAds = package == Package.PlayProduction;
            var adConfig = AssetDatabase.LoadAssetAtPath<AdMobConfig>("Assets/RailwayAnimals/Resources/AdMobConfig.asset");
            if (adConfig == null) throw new BuildFailedException("Missing AdMob configuration.");
            if (productionAds && adConfig.useTestAds)
                throw new BuildFailedException("정식 광고를 사용하는 출시용 번들은 광고 설정의 Use Test Ads를 꺼야 빌드할 수 있습니다.");
            string output = Environment.GetEnvironmentVariable(playBundle ? "RAILWAY_AAB_OUTPUT" : "RAILWAY_APK_OUTPUT");
            if (string.IsNullOrWhiteSpace(output))
                output = productionAds ? "Builds/Android/GichatgilFriends-production.aab"
                    : playBundle ? "Builds/Android/GichatgilFriends-play-testing.aab" : "Builds/Android/RailwayAnimals.apk";
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("No enabled scenes for Android.");
            var previousProduct = PlayerSettings.productName;
            var previousId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var previousBundle = EditorUserBuildSettings.buildAppBundle;
            var previousCustomKey = PlayerSettings.Android.useCustomKeystore;
            var previousKeystore = PlayerSettings.Android.keystoreName;
            var previousAlias = PlayerSettings.Android.keyaliasName;
            var previousStorePass = PlayerSettings.Android.keystorePass;
            var previousKeyPass = PlayerSettings.Android.keyaliasPass;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            try
            {
                PlayerSettings.productName = playBundle ? "기찻길 친구들" : "기찻길 동물들";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,
                    playBundle ? "com.gichatgil.animals" : "com.railwayanimals.game");
                EditorUserBuildSettings.buildAppBundle = playBundle;
                PlayerSettings.Android.useCustomKeystore = playBundle;
                if (playBundle)
                {
                    PlayerSettings.Android.keystoreName = RequiredSetting("RAILWAY_UPLOAD_KEYSTORE");
                    PlayerSettings.Android.keyaliasName = RequiredSetting("RAILWAY_UPLOAD_ALIAS");
                    PlayerSettings.Android.keystorePass = RequiredSetting("RAILWAY_UPLOAD_STORE_PASS");
                    PlayerSettings.Android.keyaliasPass = RequiredSetting("RAILWAY_UPLOAD_KEY_PASS");
                }

                Debug.Log("ANDROID_STAGE_ACCESS: SEQUENTIAL_PROGRESS");
                Debug.Log(productionAds ? "ANDROID_AD_MODE: ADMOB_RELEASE_UNITS" : "ANDROID_AD_MODE: GOOGLE_TEST_AD_UNITS");
                AssetDatabase.SaveAssets();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    extraScriptingDefines = productionAds ? new[] { "RAILWAY_PRODUCTION_ADS" } : Array.Empty<string>(),
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Android build failed: {report.summary.result}, {report.summary.totalErrors} errors.");
                Debug.Log($"ANDROID_BUILD_SUCCEEDED: {output} ({report.summary.totalSize} bytes)");
            }
            finally
            {
                PlayerSettings.Android.keystoreName = previousKeystore;
                PlayerSettings.Android.keyaliasName = previousAlias;
                PlayerSettings.Android.keystorePass = previousStorePass;
                PlayerSettings.Android.keyaliasPass = previousKeyPass;
                PlayerSettings.Android.useCustomKeystore = previousCustomKey;
                EditorUserBuildSettings.buildAppBundle = previousBundle;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId);
                PlayerSettings.productName = previousProduct;
            }
        }

        static string RequiredSetting(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value)) throw new BuildFailedException($"Set {name} to sign the Play bundle.");
            return value;
        }
    }
}
