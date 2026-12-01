using System.Collections;
using System.IO;
using UnityEngine;

// PR動画用の自動プレイと録画。起動オプション -prdemo <保存先フォルダ> のときだけ GameManager が付ける。
// タイトル → 5面それぞれのボス戦(連射・必殺技・撃破・評価) → エンディング → ランキング の順に自動で進み、
// 1コマずつ JPG で保存して、終わったらゲームを閉じる。録画中は無敵。本物のランキングや評価は書き換えない。
public class DemoDirector : MonoBehaviour
{
    public const int Fps = 30;
    GameManager gm;
    int frame;
    bool recording;

    void Start()
    {
        gm = GetComponent<GameManager>();
        Time.captureFramerate = Fps;
        Directory.CreateDirectory(GameManager.DemoDir);
        Cursor.visible = false;
        recording = true;
        StartCoroutine(Capture());
        StartCoroutine(Run());
    }

    IEnumerator Capture()
    {
        while (recording)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(GameManager.DemoDir, "frame_" + frame.ToString("D5") + ".jpg"), tex.EncodeToJPG(90));
            Destroy(tex);
            frame++;
        }
    }

    IEnumerator Wait(float seconds)
    {
        int n = Mathf.RoundToInt(seconds * Fps);
        for (int i = 0; i < n; i++) yield return null;
    }

    IEnumerator Run()
    {
        Controller pad = gm.Paddle;
        if (pad != null) pad.autopilot = true;

        // タイトル
        yield return Wait(3.5f);
        gm.DemoStart();

        float[] lengths = { 10f, 10f, 12f, 12f, 14f };
        for (int st = 0; st < 5; st++)
        {
            // 面ごとにカメラを切り替える(後ろから / 見下ろし)
            gm.followCamera = st % 2 == 0;
            while (gm.State != GameState.Ready) yield return null;
            yield return Wait(1.6f);
            gm.DemoLaunch();

            float t = 0f, len = lengths[st];
            float baseAngle = -90f;
            bool blasted = false, gaugeFilled = false;
            while (t < len && gm.State == GameState.Playing)
            {
                t += Time.deltaTime;
                // ゆっくり左右に回りながら連射
                if (pad != null) pad.autoAngle = baseAngle + Mathf.Sin(t * 0.55f) * 70f + t * 6f;
                gm.demoFire = true;
                if (!gaugeFilled && t > len - 5f) { gm.DemoFillGauge(); gaugeFilled = true; }
                if (!blasted && t > len - 3.2f) { gm.DemoBlast(); blasted = true; }
                yield return null;
            }
            gm.demoFire = false;
            // ボスにとどめ
            Boss b = gm.CurrentBoss;
            if (b != null && gm.State == GameState.Playing) b.TakeDamage(b.Hp, b.transform.position + Vector3.up);
            while (gm.State == GameState.Playing) yield return null;
        }

        // エンディング → 名前入力 → ランキング
        while (gm.State != GameState.GameOver) yield return null;
        yield return Wait(6.5f);
        recording = false;
        yield return null;
        Application.Quit();
    }
}
