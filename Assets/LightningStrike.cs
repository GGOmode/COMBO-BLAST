using UnityEngine;

// ボスの大技「落雷」1発分。
// 床に赤い予告の円が点滅し、時間が来ると空から雷が落ちる。円の中にパドルがいると被弾。
public class LightningStrike : MonoBehaviour
{
    GameManager gm;
    float delay, radius, timer;
    bool struck;
    GameObject marker;
    GameObject bolt;

    public static void Spawn(GameManager manager, Vector3 point, float delay, float radius)
    {
        GameObject go = new GameObject("LightningStrike");
        go.transform.position = new Vector3(point.x, Arena.Center.y, point.z);
        LightningStrike ls = go.AddComponent<LightningStrike>();
        ls.gm = manager;
        ls.delay = delay;
        ls.radius = radius;
        // 予告は赤い魔法陣(モデルがなければ赤い円盤)
        Material red = manager.Mat(new Color(2.6f, 0.25f, 0.3f));
        MagicCircle mc = MagicCircle.Create(go.transform, new Vector3(point.x, 0.56f, point.z), radius, red, manager.Mat(new Color(2.8f, 1.2f, 0.4f)));
        if (mc != null)
        {
            mc.ringSpeed = 90f;
            mc.starSpeed = -160f;
            ls.marker = mc.gameObject;
        }
        else
        {
            ls.marker = GameManager.MakeDeco(go.transform, new Vector3(point.x, 0.53f, point.z),
                new Vector3(radius * 2f, 0.01f, radius * 2f), red, PrimitiveType.Cylinder);
        }
    }

    void Update()
    {
        if (gm == null || gm.State == GameState.StageClear || gm.State == GameState.GameOver || gm.State == GameState.Ready)
        {
            Destroy(gameObject);
            return;
        }
        if (gm.State != GameState.Playing) return;

        timer += Time.deltaTime;
        if (!struck)
        {
            // 落ちる直前ほど速く点滅
            float speed = Mathf.Lerp(5f, 20f, timer / delay);
            if (marker != null) marker.SetActive(Mathf.Repeat(timer * speed, 1f) < 0.6f);
            if (timer >= delay) Strike();
        }
        else if (timer >= delay + 0.3f)
        {
            Destroy(gameObject);
        }
        else if (bolt != null)
        {
            bolt.SetActive(Mathf.Repeat(timer * 30f, 1f) < 0.7f); // 雷のちらつき
        }
    }

    void Strike()
    {
        struck = true;
        if (marker != null) marker.SetActive(false);

        // ジグザグの稲妻を細い箱を重ねて作る
        bolt = new GameObject("Bolt");
        bolt.transform.SetParent(transform, false);
        Material hot = gm.Mat(new Color(3.2f, 3.2f, 4.0f));
        Vector3 top = transform.position + Vector3.up * 16f + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
        Vector3 prev = top;
        int segs = 7;
        for (int i = 1; i <= segs; i++)
        {
            float k = i / (float)segs;
            Vector3 next = Vector3.Lerp(top, transform.position, k);
            if (i < segs) next += new Vector3(Random.Range(-0.7f, 0.7f), 0f, Random.Range(-0.7f, 0.7f));
            Vector3 mid = (prev + next) * 0.5f;
            Vector3 d = next - prev;
            GameObject seg = GameManager.MakeDeco(bolt.transform, mid, new Vector3(0.25f, 0.25f, d.magnitude), hot);
            seg.transform.rotation = Quaternion.LookRotation(d);
            prev = next;
        }
        // 着弾点の光
        GameManager.MakeDeco(bolt.transform, transform.position + Vector3.up * 0.05f, new Vector3(radius * 2.2f, 0.05f, radius * 2.2f), hot, PrimitiveType.Cylinder);

        gm.OnLightningStrike(transform.position);
        if (gm.Paddle != null)
        {
            Vector3 d = gm.Paddle.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude < radius + gm.Paddle.transform.localScale.x * 0.35f) gm.TakeHit("THUNDER!");
        }
    }
}
