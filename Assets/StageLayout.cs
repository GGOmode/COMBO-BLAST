using UnityEngine;

// エディタでシーンに置いたステージの目印。
// シーン内のブロックの配置が、指定したステージとしてプレイで使われる。
// メニュー「Blockout > ステージをシーンに配置」で自動的に作られる。
public class StageLayout : MonoBehaviour
{
    public const int CurrentFormat = 2; // 2 = 円形アリーナ

    [Tooltip("このシーンの配置を何面として使うか(1〜5)")]
    [Range(1, 5)] public int stageNumber = 1;

    [Tooltip("オンにすると、再生したときこのステージから始まる(テストプレイ用)")]
    public bool startFromThisStage = true;

    [HideInInspector] public int formatVersion = 0;
}
