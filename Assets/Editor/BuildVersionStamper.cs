using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

// 명세 01 §3.6ab: 빌드하는 동안만 Player Settings의 Version에 커밋 해시와 빌드 시각을 붙인다.
public class BuildVersionStamper : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    // MotionProfileCollector가 고친 프리셋까지 -dirty로 잡는다
    public int callbackOrder => 100;

    public void OnPreprocessBuild(BuildReport report)
    {
        string hash = RunGit("rev-parse --short=7 HEAD");
        string changes = RunGit("--no-optional-locks status --porcelain -- Assets Packages ProjectSettings");
        if (string.IsNullOrEmpty(hash) || changes == null)
            Debug.LogWarning("[Build] git 정보를 읽지 못해 버전에 unknown을 넣습니다. git 설치와 PATH를 확인하세요.");

        string commit = string.IsNullOrEmpty(hash) ? "unknown" : hash;
        string dirty = string.IsNullOrEmpty(changes) ? "" : "-dirty";
        PlayerSettings.bundleVersion = $"{BaseVersion()}+{commit}{dirty} ({DateTime.Now:yyyy-MM-dd HH:mm})";
        Debug.Log($"[Build] 버전 {PlayerSettings.bundleVersion}");

        // 실패한 빌드에서는 OnPostprocessBuild가 불리지 않는다
        EditorApplication.delayCall += RestoreAfterBuild;
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        Restore();
    }

    private static void RestoreAfterBuild()
    {
        if (BuildPipeline.isBuildingPlayer)
            EditorApplication.delayCall += RestoreAfterBuild;
        else
            Restore();
    }

    // 빌드가 바뀐 버전을 ProjectSettings.asset에 저장하므로 되돌린 값도 저장한다
    private static void Restore()
    {
        PlayerSettings.bundleVersion = BaseVersion();
        AssetDatabase.SaveAssets();
    }

    private static string BaseVersion() => PlayerSettings.bundleVersion.Split('+')[0];

    // 실패하면 null
    private static string RunGit(string arguments)
    {
        try
        {
            using Process process = Process.Start(new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = Path.GetDirectoryName(Application.dataPath),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            });
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Build] git 실행 실패: {e.Message}");
            return null;
        }
    }
}
