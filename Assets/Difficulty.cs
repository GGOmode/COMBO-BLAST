using UnityEngine;

// 難易度(EASY / NORMAL / HARD)。タイトル画面の ← → で選び、PCに保存される。
public static class Difficulty
{
    public static readonly string[] Names = { "EASY", "NORMAL", "HARD" };
    public static readonly string[] Colors = { "#66FF99", "#66E5FF", "#FF5577" };

    static int level = -1;
    public static int Level
    {
        get
        {
            if (level < 0) level = Mathf.Clamp(PlayerPrefs.GetInt("Difficulty", 1), 0, 2);
            return level;
        }
        set
        {
            level = Mathf.Clamp(value, 0, 2);
            PlayerPrefs.SetInt("Difficulty", level);
            PlayerPrefs.Save();
        }
    }

    public static string Name { get { return Names[Level]; } }
    public static string Label { get { return "<color=" + Colors[Level] + ">" + Name + "</color>"; } }

    // 開始時のライフ
    public static int Lives { get { return new int[] { 5, 3, 3 }[Level]; } }
    // ボスのHPの倍率
    public static float BossHp { get { return new float[] { 0.7f, 1f, 1.3f }[Level]; } }
    // 攻撃の間隔の倍率(大きいほどゆっくり)
    public static float FireInterval { get { return new float[] { 1.7f, 1f, 0.8f }[Level]; } }
    // 弾の速さの倍率
    public static float BulletSpeed { get { return new float[] { 0.75f, 1f, 1.15f }[Level]; } }
    // 落雷の本数の増減
    public static int ExtraStrikes { get { return new int[] { -2, 0, 2 }[Level]; } }
    // 被弾後の無敵時間
    public static float Invuln { get { return new float[] { 2.2f, 1.6f, 1.3f }[Level]; } }
}
