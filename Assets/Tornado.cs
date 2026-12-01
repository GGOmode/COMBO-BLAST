using UnityEngine;

// ボスの大技「竜巻」。
// ボスから外周へ向かって進み、外周に着くとパドルを追いかけて回る。
// パドルが触れると被弾。近くを通ったボールは吸い込まれて消える。
public class Tornado : MonoBehaviour
{
    GameManager gm;
    float life, duration, chaseSpeed, angle, radius;
    Transform[] layers;
    Transform debrisRoot;
    const float HitRadius = 1.3f;

    public static void Spawn(GameManager manager, Vector3 from, float duration, float chaseSpeed)
    {
        GameObject go = new GameObject("Tornado");
        go.transform.position = new Vector3(from.x, Arena.Center.y, from.z);
        Tornado t = go.AddComponent<Tornado>();
        t.gm = manager;
        t.duration = duration;
        t.chaseSpeed = chaseSpeed;
        Vector3 d = manager.Paddle != null ? manager.Paddle.transform.position - Arena.Center : Vector3.back;
        t.angle = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg + Random.Range(-40f, 40f);
        t.radius = Arena.DistanceFromCenter(from);
        t.Build();
    }

    void Build()
    {
        // 下が細く上が太い、回転する円盤を重ねて竜巻にする
        Material a = gm.Mat(new Color(1.3f, 1.6f, 2.2f));
        Material b = gm.Mat(new Color(0.6f, 0.8f, 1.3f));
        int n = 8;
        layers = new Transform[n];
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            float w = Mathf.Lerp(0.8f, 3.2f, k);
            GameObject l = GameManager.MakeDeco(transform, transform.position + Vector3.up * (k * 6f - 0.3f),
                new Vector3(w, 0.18f, w * 0.85f), i % 2 == 0 ? a : b, PrimitiveType.Cylinder);
            layers[i] = l.transform;
        }
        debrisRoot = new GameObject("Debris").transform;
        debrisRoot.SetParent(transform, false);
        for (int i = 0; i < 10; i++)
        {
            float ang = i * Mathf.PI * 2f / 10f;
            float r = Random.Range(0.8f, 2.0f);
            GameManager.MakeDeco(debrisRoot, transform.position + new Vector3(Mathf.Cos(ang) * r, Random.Range(0.2f, 5f), Mathf.Sin(ang) * r),
                Vector3.one * Random.Range(0.15f, 0.35f), b);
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

        float dt = Time.deltaTime * gm.EnemyTimeScale;
        life += dt;

        // 外周まで進み、そのあとパドルを追いかける
        float targetR = Arena.PaddleRadius;
        radius = Mathf.MoveTowards(radius, targetR, 4f * dt);
        if (Mathf.Abs(radius - targetR) < 0.5f && gm.Paddle != null)
        {
            Vector3 pd = gm.Paddle.transform.position - Arena.Center;
            float pa = Mathf.Atan2(pd.z, pd.x) * Mathf.Rad2Deg;
            angle = Mathf.MoveTowardsAngle(angle, pa, chaseSpeed * dt);
        }
        float rad = angle * Mathf.Deg2Rad;
        Vector3 pos = Arena.Center + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * radius;
        pos.y = Arena.Center.y;
        transform.position = pos;

        // くるくる回る見た目。消える直前は縮む
        float shrink = Mathf.Clamp01((duration - life) / 0.6f) * Mathf.Clamp01(life / 0.4f);
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i].Rotate(0f, (600f + i * 80f) * dt, 0f, Space.World);
            Vector3 lp = layers[i].position;
            layers[i].position = new Vector3(pos.x + Mathf.Sin(life * 6f + i) * 0.15f * i, lp.y, pos.z + Mathf.Cos(life * 6f + i) * 0.15f * i);
        }
        debrisRoot.Rotate(0f, 420f * dt, 0f, Space.World);
        transform.localScale = Vector3.one * Mathf.Max(0.01f, shrink);

        gm.EatBalls(pos, 1.2f * shrink);
        if (gm.Paddle != null && shrink > 0.5f)
        {
            Vector3 d = gm.Paddle.transform.position - pos;
            d.y = 0f;
            if (d.magnitude < HitRadius + gm.Paddle.transform.localScale.x * 0.35f) gm.TakeHit("TORNADO!");
        }

        if (life >= duration) Destroy(gameObject);
    }
}
