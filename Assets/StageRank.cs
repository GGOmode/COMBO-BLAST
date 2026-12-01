using UnityEngine;

// 面ごとの評価(S / A / B / C)。タイム・被弾数・最大コンボで100点満点の点数を出す。
public static class StageRank
{
    public struct Result
    {
        public string rank;
        public int points, bonus;
        public float time;
        public int damage, combo;
    }

    // この面の目標タイム(秒)。後の面ほど長い
    public static float ParTime(int stage) { return 45f + stage * 15f; }

    public static Result Evaluate(int stage, float time, int damage, int combo)
    {
        Result r;
        r.time = time;
        r.damage = damage;
        r.combo = combo;
        float p = 100f;
        p -= damage * 15f;                                       // 被弾1回 -15
        p -= Mathf.Max(0f, time - ParTime(stage)) * 0.6f;        // 目標タイムを超えた分
        p += Mathf.Min(combo, 60) * 0.25f;                       // コンボで最大 +15
        r.points = Mathf.Clamp(Mathf.RoundToInt(p), 0, 100);
        if (r.points >= 90) { r.rank = "S"; r.bonus = 5000; }
        else if (r.points >= 70) { r.rank = "A"; r.bonus = 2500; }
        else if (r.points >= 50) { r.rank = "B"; r.bonus = 1000; }
        else { r.rank = "C"; r.bonus = 0; }
        return r;
    }

    public static string ColorOf(string rank)
    {
        switch (rank)
        {
            case "S": return "#FFE066";
            case "A": return "#FF77DD";
            case "B": return "#66E5FF";
            default: return "#AAA0C8";
        }
    }

    static int Value(string rank) { return rank == "S" ? 4 : rank == "A" ? 3 : rank == "B" ? 2 : rank == "C" ? 1 : 0; }

    static string Key(int stage) { return "BestRank_" + Difficulty.Level + "_" + stage; }

    // その面の自己ベスト評価(難易度ごと)。まだなければ ""
    public static string Best(int stage) { return PlayerPrefs.GetString(Key(stage), ""); }

    // 自己ベストを更新したら true
    public static bool Record(int stage, string rank)
    {
        if (GameManager.Demo || Value(rank) <= Value(Best(stage))) return false;
        PlayerPrefs.SetString(Key(stage), rank);
        PlayerPrefs.Save();
        return true;
    }

    public static string FormatTime(float t)
    {
        int s = Mathf.FloorToInt(t);
        return (s / 60) + ":" + (s % 60).ToString("D2");
    }
}
