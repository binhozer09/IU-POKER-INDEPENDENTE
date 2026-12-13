using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IUPoker.Editor
{
    public static class IUPokerBuild
    {
        public static void BuildWebGL()
        {
            // Reuse the same gameplay, scene and rules checks as the Android build.
            PokerRulesSmokeTest.Run();
            IUPokerSceneBuilder.BuildTableScene();

            const string scenePath = "Assets/Scenes/PokerTable.unity";
            if (!File.Exists(scenePath))
                throw new FileNotFoundException("A cena da mesa não foi criada.", scenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            PlayerSettings.companyName = "IU";
            PlayerSettings.productName = "IU POKER";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.template = "APPLICATION:Default";

            const string outputPath = "site/public/game";
            if (Directory.Exists(outputPath)) Directory.Delete(outputPath, true);
            Directory.CreateDirectory(outputPath);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Build WebGL falhou: " + report.summary.result +
                    " | erros: " + report.summary.totalErrors);

            if (!File.Exists(Path.Combine(outputPath, "index.html")))
                throw new FileNotFoundException("O Unity não gerou o index.html do WebGL.");

            Debug.Log("IU POKER WebGL gerado em: " + outputPath);
        }

        public static void BuildAndroid()
        {
            // Fail the build if the deck, hand evaluator, six-seat flow or side-pot rules regress.
            PokerRulesSmokeTest.Run();
            IUPokerSceneBuilder.BuildTableScene();

            const string scenePath = "Assets/Scenes/PokerTable.unity";
            if (!File.Exists(scenePath))
                throw new FileNotFoundException("A cena da mesa não foi criada.", scenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            PlayerSettings.companyName = "IU";
            PlayerSettings.productName = "IU POKER";
            PlayerSettings.applicationIdentifier = "com.iu.poker";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;

            Directory.CreateDirectory("build");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = "build/IU-POKER-test.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Build Android falhou: " + report.summary.result +
                    " | erros: " + report.summary.totalErrors);

            Debug.Log("IU POKER APK gerado: " + options.locationPathName);
        }
    }
}
