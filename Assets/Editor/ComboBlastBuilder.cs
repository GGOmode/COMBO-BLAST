using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// リリースビルドと提出用zipの作成を一度に行う。
// メニュー「Blockout > リリースビルドしてzipを作る」、またはコマンドラインの -executeMethod ComboBlastBuilder.BuildAndZip で実行できる。
// 出力先: プロジェクトフォルダの隣の「COMBO BLAST_Build」と「COMBO BLAST.zip」
public static class ComboBlastBuilder
{
    const string GameName = "COMBO BLAST";

    [MenuItem("Blockout/リリースビルドしてzipを作る", false, 100)]
    public static void BuildAndZip()
    {
        PlayerSettings.productName = GameName;
        PlayerSettings.resizableWindow = true;

        string projectDir = Path.GetDirectoryName(Application.dataPath);
        string parent = Path.GetDirectoryName(projectDir);
        string outDir = Path.Combine(parent, GameName + "_Build");
        string zipPath = Path.Combine(parent, GameName + ".zip");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        string[] scenes = { "Assets/Scenes/SampleScene.unity" };
        BuildPlayerOptions opt = new BuildPlayerOptions();
        opt.scenes = scenes;
        opt.locationPathName = Path.Combine(outDir, GameName + ".exe");
        opt.target = BuildTarget.StandaloneWindows64;
        opt.options = BuildOptions.None; // 開発ビルドではないリリースビルド

        BuildReport report = BuildPipeline.BuildPlayer(opt);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[COMBO BLAST] ビルドに失敗しました: " + report.summary.result);
            return;
        }

        // 提出に不要なデバッグ用フォルダを消す
        foreach (string d in Directory.GetDirectories(outDir, "*DoNotShip*"))
            Directory.Delete(d, true);

        if (File.Exists(zipPath)) File.Delete(zipPath);
        ZipFile.CreateFromDirectory(outDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, false);
        Debug.Log("[COMBO BLAST] ビルド完了: " + outDir + "\nzip: " + zipPath);
        EditorUtility.RevealInFinder(zipPath);
    }
}
