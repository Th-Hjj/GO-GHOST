#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using GoGhost.Duel;

[InitializeOnLoad]
public static partial class DuelBuild
{
    public const string ScenePath = "Assets/_Game/Levels/L01_Duel/Scenes/GO GHOST Duel.unity";
    public const string CombatPath = "Assets/_Game/Levels/L01_Duel/Prefabs/DuelCombatAttempt.prefab";

    static DuelBuild() { EditorApplication.delayCall += SetPlayEntry; }
    static void SetPlayEntry()
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        if (scene != null) EditorSceneManager.playModeStartScene = scene;
    }
    [MenuItem("GO GHOST/Combat/Open Arena")]
    public static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
    }

    [MenuItem("GO GHOST/Combat/Observe Bonus (Play Mode)")]
    public static void Observe()
    {
        if (!EditorApplication.isPlaying) throw new System.InvalidOperationException("Enter Play Mode first.");
        Object.FindAnyObjectByType<DuelGame>().ObserveThirdWave();
    }
    [MenuItem("GO GHOST/Combat/Build Windows x64")]
    public static void BuildWindows()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/GO-GHOST.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        Debug.Log($"Windows build: {report.summary.result}; errors={report.summary.totalErrors}; bytes={report.summary.totalSize}");
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build did not succeed");
    }

    // Invoked by Tools/release_players.py only in its isolated Unity project.
    public static void BuildRelease()
    {
        var target = System.Environment.GetEnvironmentVariable("GG_TARGET");
        var root = System.Environment.GetEnvironmentVariable("GG_OUTPUT");
        if (!Application.isBatchMode || string.IsNullOrEmpty(root) ||
            !string.Equals(System.IO.Path.GetFullPath(System.IO.Path.Combine(root, "Project", "Assets")),
                System.IO.Path.GetFullPath(Application.dataPath), System.StringComparison.OrdinalIgnoreCase))
            throw new System.InvalidOperationException("Release builds require a staged project.");
        var expected = target switch
        {
            "Windows" => BuildTarget.StandaloneWindows64,
            "macOS" => BuildTarget.StandaloneOSX,
            "Web" => BuildTarget.WebGL,
            _ => throw new System.ArgumentException("Unknown release target.")
        };
        var profile = AssetDatabase.LoadAssetAtPath<UnityEditor.Build.Profile.BuildProfile>(
            $"Assets/Settings/Build Profiles/{target}.asset");
        var scenes = EditorBuildSettings.scenes;
        if (EditorUserBuildSettings.activeBuildTarget != expected || EditorUtility.scriptCompilationFailed ||
            profile == null || scenes.Length != 1 || !scenes[0].enabled || scenes[0].path != ScenePath ||
            PlayerSettings.companyName != "Th Hong" || PlayerSettings.productName != "GO GHOST")
            throw new System.InvalidOperationException("Release profile, identity, compilation or scene mismatch.");
        if (expected == BuildTarget.WebGL && (PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Gzip ||
            !PlayerSettings.WebGL.decompressionFallback))
            throw new System.InvalidOperationException("Web hosting expects Gzip with decompression fallback.");
        string name = target == "Web" ? "go-ghost" : target + "/GO GHOST" + (target == "Windows" ? ".exe" : ".app");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {
            buildProfile = profile, locationPathName = System.IO.Path.Combine(root, name), options = BuildOptions.None
        });
        var summary = report.summary;
        foreach (var step in report.steps)
            foreach (var message in step.messages)
                if (message.type == LogType.Warning)
                    Debug.Log($"[Release check] {step.name}: {message.content}");
        var record = new ReleaseResult {
            result = summary.result.ToString(), platform = summary.platform.ToString(),
            options = summary.options.ToString(), version = PlayerSettings.bundleVersion,
            guid = summary.guid.ToString(), errors = summary.totalErrors, warnings = summary.totalWarnings,
            bytes = (long)summary.totalSize
        };
        System.IO.File.WriteAllText(System.IO.Path.Combine(root, target + ".json"), JsonUtility.ToJson(record, true));
        if (summary.result != BuildResult.Succeeded || summary.platform != expected || summary.totalErrors != 0 ||
            (summary.options & (BuildOptions.Development | BuildOptions.AllowDebugging | BuildOptions.ConnectWithProfiler)) != 0)
            throw new System.Exception("Release validation failed: " + JsonUtility.ToJson(record));
    }

    [System.Serializable]
    sealed class ReleaseResult
    {
        public string result, platform, options, version, guid;
        public int errors, warnings;
        public long bytes;
    }
}
#endif
