using System.Collections.Generic;
using UnityEngine;

// ハイスコアランキング(上位10件)。PlayerPrefs に保存するので、ゲームを閉じても残る。
public static class Ranking
{
    public const int Size = 10;
    public const int MaxNameLength = 8;

    public struct Entry
    {
        public string name;
        public int score, stage, combo, diff;
    }

    // PR動画の自動プレイ中は、本物のランキングを書き換えずにメモリ上だけで登録する
    static List<Entry> demoList;

    public static List<Entry> Load()
    {
        if (GameManager.Demo && demoList != null) return new List<Entry>(demoList);
        List<Entry> list = new List<Entry>();
        for (int i = 0; i < Size; i++)
        {
            if (!PlayerPrefs.HasKey("Rank" + i + "_Score")) break;
            Entry e;
            e.name = PlayerPrefs.GetString("Rank" + i + "_Name", "-----");
            e.score = PlayerPrefs.GetInt("Rank" + i + "_Score", 0);
            e.stage = PlayerPrefs.GetInt("Rank" + i + "_Stage", 1);
            e.combo = PlayerPrefs.GetInt("Rank" + i + "_Combo", 0);
            e.diff = PlayerPrefs.GetInt("Rank" + i + "_Diff", 1);
            list.Add(e);
        }
        // 前のバージョンのベストスコアだけ残っている場合は1位として引き継ぐ
        if (list.Count == 0 && PlayerPrefs.GetInt("HighScore", 0) > 0)
        {
            Entry old;
            old.name = "-----";
            old.score = PlayerPrefs.GetInt("HighScore", 0);
            old.stage = 1;
            old.combo = 0;
            old.diff = 1;
            list.Add(old);
            Save(list);
        }
        return list;
    }

    static void Save(List<Entry> list)
    {
        if (GameManager.Demo) { demoList = new List<Entry>(list); return; }
        for (int i = 0; i < Size; i++)
        {
            if (i < list.Count)
            {
                PlayerPrefs.SetString("Rank" + i + "_Name", list[i].name);
                PlayerPrefs.SetInt("Rank" + i + "_Score", list[i].score);
                PlayerPrefs.SetInt("Rank" + i + "_Stage", list[i].stage);
                PlayerPrefs.SetInt("Rank" + i + "_Combo", list[i].combo);
                PlayerPrefs.SetInt("Rank" + i + "_Diff", list[i].diff);
            }
            else
            {
                PlayerPrefs.DeleteKey("Rank" + i + "_Name");
                PlayerPrefs.DeleteKey("Rank" + i + "_Score");
                PlayerPrefs.DeleteKey("Rank" + i + "_Stage");
                PlayerPrefs.DeleteKey("Rank" + i + "_Combo");
                PlayerPrefs.DeleteKey("Rank" + i + "_Diff");
            }
        }
        if (list.Count > 0) PlayerPrefs.SetInt("HighScore", list[0].score);
        PlayerPrefs.Save();
    }

    public static int Best()
    {
        List<Entry> list = Load();
        return list.Count > 0 ? list[0].score : 0;
    }

    // このスコアが何位に入るか(0始まり)。ランク外なら -1
    public static int RankOf(int score)
    {
        if (score <= 0) return -1;
        List<Entry> list = Load();
        for (int i = 0; i < list.Count; i++)
        {
            if (score > list[i].score) return i;
        }
        return list.Count < Size ? list.Count : -1;
    }

    // 登録して、入った順位(0始まり)を返す
    public static int Add(string name, int score, int stage, int combo, int diff)
    {
        int rank = RankOf(score);
        if (rank < 0) return -1;
        List<Entry> list = Load();
        Entry e;
        e.name = string.IsNullOrEmpty(name) ? "PLAYER" : name;
        e.score = score;
        e.stage = stage;
        e.combo = combo;
        e.diff = diff;
        list.Insert(rank, e);
        while (list.Count > Size) list.RemoveAt(list.Count - 1);
        Save(list);
        return rank;
    }

    // 表示用の文字列。highlight の順位は黄色で光らせる
    public static string Format(int highlight)
    {
        List<Entry> list = Load();
        string s = "<color=#66E5FF><size=44>HIGH SCORE RANKING</size></color>\n";
        s += "<mspace=0.62em><color=#8877AA>RANK NAME      SCORE  STAGE  COMBO   LV</color></mspace>\n";
        for (int i = 0; i < Size; i++)
        {
            string line;
            if (i < list.Count)
            {
                Entry e = list[i];
                line = (i + 1).ToString().PadLeft(2) + "   " + e.name.PadRight(MaxNameLength) + "  " + e.score.ToString("D6") +
                    "   " + (e.stage > Arena.Stages.Length ? "ALL" : e.stage.ToString().PadLeft(3)) + "   " + e.combo.ToString().PadLeft(4) + "   " + Difficulty.Names[Mathf.Clamp(e.diff, 0, 2)].Substring(0, 1);
            }
            else
            {
                line = (i + 1).ToString().PadLeft(2) + "   " + "--------" + "  " + "------" + "   " + "  -" + "      -" + "   -";
            }
            string col = i == highlight ? "#FFE066" : (i == 0 ? "#FF99DD" : (i < 3 ? "#DDCCFF" : "#AAA0C8"));
            s += "<mspace=0.62em><color=" + col + ">" + line + "</color></mspace>\n";
        }
        return s;
    }
}
