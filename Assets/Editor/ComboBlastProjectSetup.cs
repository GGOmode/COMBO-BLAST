using UnityEditor;

// ゲーム名を「COMBO BLAST」に変えるための一回きりの設定。
// Unityでプロジェクトを開いたとき(またはスクリプトの再コンパイル時)に1度だけ実行される。
// プレイヤー設定のプロダクト名と「リサイズ可能なウィンドウ」を設定する。
[InitializeOnLoad]
static class ComboBlastProjectSetup
{
    const string Key = "ComboBlast.ProjectSetup.v1";

    static ComboBlastProjectSetup()
    {
        if (EditorPrefs.GetBool(Key, false)) return;
        EditorApplication.delayCall += Apply;
    }

    static void Apply()
    {
        PlayerSettings.productName = "COMBO BLAST";
        PlayerSettings.resizableWindow = true;
        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(Key, true);
        UnityEngine.Debug.Log("[COMBO BLAST] プロダクト名を COMBO BLAST にし、リサイズ可能なウィンドウをオンにしました。");
    }
}
