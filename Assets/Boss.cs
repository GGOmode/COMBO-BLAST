using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// アリーナ中央にいるボス。ボールを当ててHPを0にするとステージクリア。
// ゆっくり回りながら、面ごとに違う攻撃を順番に繰り出す。
//   ねらい撃ち / 扇形 / 全方位弾(広範囲) / らせん弾 / ビーム(予告線のあとに太い光線)
// 面が進むほどHP・攻撃の速さ・弾数が増え、3面以降はHPが半分を切ると怒り状態になる。
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(BoxCollider))]
public class Boss : MonoBehaviour
{
    public enum Attack { Aim, Twin, Fan3, Fan5, Burst, Spiral, Beam, DoubleBeam, SweepBeam, Lightning, Tornado }

    // ---- ステージごとの強さ(0〜4面) ----
    public static readonly string[] Names = { "GUARDIAN", "TWIN EYE", "FORTRESS CORE", "BOMBER", "OMEGA" };
    static readonly int[] BaseHp = { 30, 50, 80, 110, 160 }; // 連射で削る前提のHP
    static readonly float[] FireIntervals = { 1.5f, 1.3f, 1.1f, 0.95f, 0.8f }; // 攻撃の間隔(秒)
    static readonly float[] BulletSpeeds = { 3.5f, 4.0f, 4.5f, 5.0f, 5.6f };
    static readonly int[] BurstCounts = { 8, 10, 12, 14, 18 };
    static readonly Attack[][] Patterns =
    {
        new Attack[] { Attack.Aim, Attack.Aim, Attack.Burst, Attack.Aim, Attack.Lightning },
        new Attack[] { Attack.Twin, Attack.Twin, Attack.Beam, Attack.Twin, Attack.Lightning, Attack.Burst },
        new Attack[] { Attack.Fan3, Attack.Burst, Attack.Tornado, Attack.Fan3, Attack.Beam, Attack.Lightning },
        new Attack[] { Attack.Fan3, Attack.Spiral, Attack.Lightning, Attack.Beam, Attack.Tornado, Attack.Burst },
        new Attack[] { Attack.Fan5, Attack.SweepBeam, Attack.Tornado, Attack.Spiral, Attack.Lightning, Attack.Burst, Attack.DoubleBeam },
    };
    public static readonly Color[] Colors =
    {
        new Color(2.4f, 0.3f, 2.2f),
        new Color(0.2f, 2.0f, 2.6f),
        new Color(2.6f, 1.2f, 0.2f),
        new Color(2.8f, 0.6f, 0.4f),
        new Color(2.2f, 2.2f, 2.8f),
    };
    public static readonly Vector3 Size = new Vector3(2.0f, 1.2f, 2.0f);
    static readonly Color BeamColor = new Color(3.2f, 0.5f, 1.6f);

    public int MaxHp { get; private set; }
    public int Hp { get; private set; }
    public string BossName { get; private set; }
    public bool Raging { get; private set; }
    public bool Ready { get; private set; }

    GameManager gm;
    Rigidbody rb;
    int stage, lap, attackIndex;
    float fireInterval, bulletSpeed, spinSpeed;
    float fireTimer, invuln, flash, t, yaw, orbit;
    bool busy; // ビームやらせん弾の最中
    Material bodyMat;
    Color baseColor;

    public void Setup(GameManager manager, int stageIndex)
    {
        gm = manager;
        stage = stageIndex % Names.Length;
        lap = stageIndex / Names.Length;

        BossName = Names[stage] + (lap > 0 ? " +" + lap : "");
        MaxHp = Mathf.Max(1, Mathf.RoundToInt(BaseHp[stage] * (1f + 0.6f * lap) * Difficulty.BossHp));
        Hp = MaxHp;
        fireInterval = FireIntervals[stage] * Mathf.Pow(0.85f, lap) * Difficulty.FireInterval;
        bulletSpeed = (BulletSpeeds[stage] + 0.5f * lap) * Difficulty.BulletSpeed;
        spinSpeed = 20f + stage * 10f;
        baseColor = Colors[stage];
        fireTimer = fireInterval + 1.0f;

        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        GetComponent<BoxCollider>().size = Size;

        BuildBody();
        StartCoroutine(Enter());
    }

    // ---------------------------------------------------------
    // 見た目。名前に合わせて1体ずつデザインしている(当たり判定は Size の箱だけ)
    //   GUARDIAN      : 盾を周りに浮かべた守護者。ぐるりと光るバイザー
    //   TWIN EYE      : 2つの大きな目玉が翼で浮かぶ。目はパドルを追いかける
    //   FORTRESS CORE : 四隅に塔がある小さな要塞。中心で溶岩のコアが脈打つ
    //   BOMBER        : 導火線に火がついた爆弾。小さな爆弾を周りに回している
    //   OMEGA         : 浮かぶ結晶と、3方向に回る光の輪
    class Spinner { public Transform t; public Vector3 axis; public float speed; }
    class Bobber { public Transform t; public Vector3 basePos; public float amp, speed, phase; }
    readonly List<Spinner> spinners = new List<Spinner>();
    readonly List<Bobber> bobbers = new List<Bobber>();
    readonly List<Transform> trackers = new List<Transform>(); // パドルを見る目
    readonly List<Transform> pulsers = new List<Transform>();  // 脈打つ部分
    readonly List<Vector3> pulseBase = new List<Vector3>();
    readonly List<Transform> flappers = new List<Transform>(); // 羽ばたく翼
    readonly List<Quaternion> flapBase = new List<Quaternion>();
    Transform model;

    GameObject Part(Transform parent, Vector3 localPos, Vector3 scale, Material m, PrimitiveType prim = PrimitiveType.Cube, Vector3 euler = default(Vector3))
    {
        GameObject g = GameManager.MakeDeco(parent, parent.position, scale, m, prim);
        g.transform.localPosition = localPos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        return g;
    }

    Transform Pivot(Transform parent, Vector3 localPos, string name = "Pivot")
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    void Spin(Transform t, Vector3 axis, float speed) { spinners.Add(new Spinner { t = t, axis = axis, speed = speed }); }
    void Bob(Transform t, float amp, float speed, float phase = 0f) { bobbers.Add(new Bobber { t = t, basePos = t.localPosition, amp = amp, speed = speed, phase = phase }); }
    void Pulse(Transform t) { pulsers.Add(t); pulseBase.Add(t.localScale); }

    // 小さな部品を円形に並べた輪
    Transform Ring(Transform parent, float radius, int count, Vector3 seg, Material m, Vector3 tilt)
    {
        Transform r = Pivot(parent, Vector3.zero, "Ring");
        r.localRotation = Quaternion.Euler(tilt);
        for (int i = 0; i < count; i++)
        {
            float a = i * 360f / count;
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Part(r, d * radius, seg, m, PrimitiveType.Cube, new Vector3(0f, a + 90f, 0f)); // 円周に沿う向き
        }
        return r;
    }

    void BuildBody()
    {
        bodyMat = new Material(gm.Mat(baseColor)); // 点滅させるので専用のマテリアル
        Material dark = gm.Mat(new Color(0.05f, 0.03f, 0.1f));
        Material eye = gm.Mat(new Color(3.2f, 3.2f, 3.2f));
        Material trim = gm.Mat(baseColor * 0.55f);
        model = Pivot(transform, Vector3.zero, "Model");

        switch (stage)
        {
            case 0: BuildGuardian(dark, eye, trim); break;
            case 1: BuildTwinEye(dark, eye, trim); break;
            case 2: BuildFortress(dark, eye, trim); break;
            case 3: BuildBomber(dark, eye, trim); break;
            default: BuildOmega(dark, eye, trim); break;
        }
    }

    void BuildGuardian(Material dark, Material eye, Material trim)
    {
        Part(model, new Vector3(0f, -0.1f, 0f), new Vector3(1.7f, 0.45f, 1.7f), bodyMat, PrimitiveType.Cylinder);   // 土台
        Part(model, new Vector3(0f, 0.3f, 0f), new Vector3(1.3f, 0.9f, 1.3f), dark, PrimitiveType.Sphere);           // 頭
        Part(model, new Vector3(0f, 0.38f, 0f), new Vector3(1.36f, 0.07f, 1.36f), eye, PrimitiveType.Cylinder);      // ぐるりと光るバイザー
        Part(model, new Vector3(0f, 0.95f, 0f), new Vector3(0.14f, 0.6f, 0.5f), bodyMat);                           // とさか
        Part(model, new Vector3(0f, -0.4f, 0f), new Vector3(1.9f, 0.08f, 1.9f), trim, PrimitiveType.Cylinder);
        // 周りを回る4枚の盾
        Transform shields = Pivot(model, Vector3.zero, "Shields");
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f;
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Transform sh = Pivot(shields, d * 1.45f, "Shield");
            sh.localRotation = Quaternion.Euler(-10f, a, 0f);
            Part(sh, Vector3.zero, new Vector3(0.85f, 1.1f, 0.12f), bodyMat);
            Part(sh, new Vector3(0f, 0f, 0.07f), new Vector3(0.5f, 0.7f, 0.04f), trim);
            Part(sh, new Vector3(0f, 0.1f, 0.1f), new Vector3(0.16f, 0.16f, 0.04f), eye);
            Bob(sh, 0.12f, 2.5f, i * 1.6f);
        }
        Spin(shields, Vector3.up, -70f);
    }

    void BuildTwinEye(Material dark, Material eye, Material trim)
    {
        Material iris = gm.Mat(new Color(0.2f, 2.6f, 3.2f));
        Part(model, new Vector3(0f, 0.1f, 0f), new Vector3(0.35f, 0.75f, 0.35f), dark, PrimitiveType.Cylinder, new Vector3(0f, 0f, 90f)); // つなぎの棒
        for (int i = -1; i <= 1; i += 2)
        {
            Transform e = Pivot(model, new Vector3(i * 0.78f, 0.15f, 0f), "Eye");
            Part(e, Vector3.zero, Vector3.one * 1.05f, bodyMat, PrimitiveType.Sphere);
            Transform look = Pivot(e, Vector3.zero, "Look");
            Part(look, new Vector3(0f, 0f, 0.42f), new Vector3(0.55f, 0.55f, 0.25f), iris, PrimitiveType.Sphere);
            Part(look, new Vector3(0f, 0f, 0.52f), new Vector3(0.25f, 0.25f, 0.1f), dark, PrimitiveType.Sphere);
            trackers.Add(look);
            Part(e, new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.12f, 0.9f), dark, PrimitiveType.Sphere); // まぶた
            Bob(e, 0.1f, 2f, i);
            // 翼
            Transform w = Pivot(model, new Vector3(i * 1.25f, 0.25f, 0f), "Wing");
            for (int k = 0; k < 3; k++)
                Part(w, new Vector3(i * (0.35f + k * 0.3f), 0.05f * k, -0.1f * k), new Vector3(0.6f, 0.05f, 0.9f - k * 0.2f), k == 1 ? trim : bodyMat, PrimitiveType.Cube, new Vector3(0f, i * k * 12f, 0f));
            flappers.Add(w);
            flapBase.Add(w.localRotation);
        }
    }

    void BuildFortress(Material dark, Material eye, Material trim)
    {
        Material stone = gm.Mat(new Color(0.18f, 0.08f, 0.05f));
        Material lava = gm.Mat(new Color(3.2f, 1.1f, 0.1f));
        Part(model, new Vector3(0f, -0.05f, 0f), new Vector3(1.5f, 0.9f, 1.5f), bodyMat);        // 本丸
        Part(model, new Vector3(0f, -0.45f, 0f), new Vector3(2.1f, 0.15f, 2.1f), stone);        // 土台
        // 胸壁(凸凹)
        for (int side = 0; side < 4; side++)
        {
            Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
            for (int k = -1; k <= 1; k++)
                Part(model, q * new Vector3(k * 0.5f, 0.52f, 0.68f), new Vector3(0.28f, 0.25f, 0.18f), stone, PrimitiveType.Cube, new Vector3(0f, side * 90f, 0f));
        }
        // 四隅の塔
        for (int c = 0; c < 4; c++)
        {
            Vector3 d = Quaternion.Euler(0f, 45f + c * 90f, 0f) * Vector3.forward * 1.15f;
            Part(model, d + Vector3.up * 0.1f, new Vector3(0.55f, 0.65f, 0.55f), stone, PrimitiveType.Cylinder);
            Part(model, d + Vector3.up * 0.85f, new Vector3(0.42f, 0.42f, 0.42f), trim, PrimitiveType.Cube, new Vector3(45f, 45f, 0f));
            Part(model, d + new Vector3(0f, 0.35f, 0f) + d.normalized * 0.26f, new Vector3(0.12f, 0.2f, 0.05f), lava, PrimitiveType.Cube, new Vector3(0f, 45f + c * 90f, 0f)); // 窓の明かり
        }
        // 中心の溶岩コア
        Transform core = Part(model, new Vector3(0f, 0.75f, 0f), Vector3.one * 0.75f, lava, PrimitiveType.Sphere).transform;
        Pulse(core);
        Transform ring = Ring(model, 0.6f, 10, new Vector3(0.12f, 0.08f, 0.3f), eye, Vector3.zero);
        ring.localPosition = new Vector3(0f, 0.75f, 0f);
        Spin(ring, Vector3.up, 140f);
    }

    void BuildBomber(Material dark, Material eye, Material trim)
    {
        Material spark = gm.Mat(new Color(3.5f, 2.2f, 0.4f));
        Material red = gm.Mat(new Color(3f, 0.3f, 0.2f));
        Part(model, Vector3.zero, Vector3.one * 1.7f, bodyMat, PrimitiveType.Sphere);
        Part(model, Vector3.zero, new Vector3(1.75f, 0.14f, 1.75f), dark, PrimitiveType.Cylinder);   // 帯
        Part(model, new Vector3(0f, 0.88f, 0f), new Vector3(0.5f, 0.15f, 0.5f), dark, PrimitiveType.Cylinder); // 口金
        Part(model, new Vector3(0f, 1.15f, 0f), new Vector3(0.09f, 0.25f, 0.09f), trim, PrimitiveType.Cylinder, new Vector3(0f, 0f, 15f)); // 導火線
        Transform sp = Part(model, new Vector3(0.08f, 1.45f, 0f), Vector3.one * 0.3f, spark, PrimitiveType.Sphere).transform;
        Pulse(sp);
        // 怒った目
        for (int i = -1; i <= 1; i += 2)
            Part(model, new Vector3(i * 0.3f, 0.3f, 0.72f), new Vector3(0.32f, 0.1f, 0.1f), eye, PrimitiveType.Cube, new Vector3(0f, 0f, -i * 20f));
        // 尾びれ
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 90f + 45f, 0f);
            Part(model, q * new Vector3(0f, -0.65f, 0.6f), new Vector3(0.08f, 0.55f, 0.55f), trim, PrimitiveType.Cube, new Vector3(0f, i * 90f + 45f, 0f));
        }
        // 周りを回る小さな爆弾
        Transform pods = Pivot(model, Vector3.zero, "Pods");
        for (int i = 0; i < 3; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 1.6f;
            Transform pod = Pivot(pods, d, "Pod");
            Part(pod, Vector3.zero, Vector3.one * 0.5f, dark, PrimitiveType.Sphere);
            Transform l = Part(pod, new Vector3(0f, 0.27f, 0f), Vector3.one * 0.15f, red, PrimitiveType.Sphere).transform;
            Pulse(l);
            Bob(pod, 0.15f, 3f, i * 2f);
        }
        Spin(pods, Vector3.up, 110f);
    }

    void BuildOmega(Material dark, Material eye, Material trim)
    {
        Material gold = gm.Mat(new Color(3f, 2.2f, 0.5f));
        Material mag = gm.Mat(new Color(2.8f, 0.3f, 2.4f));
        Transform crystal = Pivot(model, new Vector3(0f, 0.35f, 0f), "Crystal");
        Part(crystal, Vector3.zero, Vector3.one * 1.05f, bodyMat, PrimitiveType.Cube, new Vector3(-35.26f, 0f, 45f)); // 頂点が上を向いた結晶
        Transform inner = Pivot(crystal, Vector3.zero, "Inner");
        Part(inner, Vector3.zero, Vector3.one * 0.62f, eye, PrimitiveType.Cube, new Vector3(-35.26f, 0f, 45f));
        Spin(crystal, Vector3.up, 60f);
        Spin(inner, Vector3.up, -180f);
        Bob(crystal, 0.18f, 1.6f);
        // 3つの光の輪
        Transform r1 = Ring(model, 1.35f, 18, new Vector3(0.1f, 0.1f, 0.42f), gold, new Vector3(0f, 0f, 0f));
        Transform r2 = Ring(model, 1.6f, 22, new Vector3(0.08f, 0.08f, 0.4f), mag, new Vector3(55f, 0f, 0f));
        Transform r3 = Ring(model, 1.85f, 26, new Vector3(0.08f, 0.08f, 0.4f), eye, new Vector3(0f, 0f, -55f));
        foreach (Transform r in new Transform[] { r1, r2, r3 }) r.localPosition = new Vector3(0f, 0.35f, 0f);
        Spin(r1, Vector3.up, 50f);
        Spin(r2, Vector3.up, -80f);
        Spin(r3, Vector3.up, 110f);
        // 足元の台座
        Part(model, new Vector3(0f, -0.45f, 0f), new Vector3(1.4f, 0.12f, 1.4f), dark, PrimitiveType.Cylinder);
        Part(model, new Vector3(0f, -0.38f, 0f), new Vector3(1.0f, 0.06f, 1.0f), gold, PrimitiveType.Cylinder);
    }

    // 部品の動き(回転・上下・脈打ち・目線・羽ばたき)
    void AnimateBody()
    {
        float dt = Time.deltaTime;
        float rage = Raging ? 2f : 1f;
        foreach (Spinner sp in spinners) if (sp.t != null) sp.t.Rotate(sp.axis, sp.speed * rage * dt, Space.Self);
        foreach (Bobber b in bobbers) if (b.t != null) b.t.localPosition = b.basePos + Vector3.up * Mathf.Sin(t * b.speed + b.phase) * b.amp;
        float pulse = 1f + 0.15f * Mathf.Sin(t * (Raging ? 16f : 7f));
        for (int i = 0; i < pulsers.Count; i++) if (pulsers[i] != null) pulsers[i].localScale = pulseBase[i] * pulse;
        for (int i = 0; i < flappers.Count; i++)
        {
            float side = flappers[i].localPosition.x > 0f ? 1f : -1f;
            flappers[i].localRotation = flapBase[i] * Quaternion.Euler(0f, 0f, side * Mathf.Sin(t * 6f) * 25f);
        }
        if (gm != null && gm.Paddle != null)
        {
            foreach (Transform e in trackers)
            {
                Vector3 d = gm.Paddle.transform.position - e.position;
                if (d.sqrMagnitude > 0.01f) e.rotation = Quaternion.Slerp(e.rotation, Quaternion.LookRotation(d), dt * 8f);
            }
        }
    }

    IEnumerator Enter()
    {
        Vector3 target = transform.position;
        Vector3 start = target + Vector3.up * 10f;
        transform.position = start;
        rb.position = start;
        float k = 0f;
        while (k < 1f)
        {
            k += Time.deltaTime / 0.7f;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 3f);
            Vector3 p = Vector3.LerpUnclamped(start, target, e);
            transform.position = p;
            rb.position = p;
            yield return null;
        }
        transform.position = target;
        rb.position = target;
        Ready = true;
    }

    bool Active { get { return Ready && gm != null && gm.State == GameState.Playing; } }

    void FixedUpdate()
    {
        if (!Active) return;
        // ゆっくり回転。3面以降は中央付近を小さく周回する
        float rage = Raging ? 1.8f : 1f;
        yaw += spinSpeed * rage * (busy ? 0.35f : 1f) * Time.fixedDeltaTime;
        rb.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
        if (stage >= 2)
        {
            orbit += (0.6f + 0.2f * stage) * rage * Time.fixedDeltaTime;
            Vector3 p = Arena.Center + new Vector3(Mathf.Cos(orbit), 0f, Mathf.Sin(orbit)) * 0.6f;
            p.y = transform.position.y;
            rb.MovePosition(p);
        }
    }

    void Update()
    {
        t += Time.deltaTime;
        invuln -= Time.deltaTime;
        AnimateBody();

        // 色(被弾で白く、怒ると赤く点滅)
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 8f);
        Color c = Raging ? Color.Lerp(baseColor, new Color(3f, 0.2f, 0.1f), 0.5f + 0.5f * Mathf.Sin(t * 10f)) : baseColor;
        c = Color.Lerp(c, new Color(4f, 4f, 4f), flash);
        GameManager.SetMatColor(bodyMat, c);

        if (!Active || busy) return;

        fireTimer -= Time.deltaTime;
        if (fireTimer <= 0f)
        {
            fireTimer = fireInterval * (Raging ? 0.6f : 1f);
            Attack[] pattern = Patterns[stage];
            Attack a = pattern[attackIndex % pattern.Length];
            attackIndex++;
            DoAttack(a);
        }
    }

    // ---------------------------------------------------------
    Vector3 AimDir()
    {
        if (gm.Paddle == null) return Vector3.back;
        Vector3 d = gm.Paddle.transform.position - transform.position;
        d.y = 0f;
        return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.back;
    }

    Vector3 Origin(Vector3 dir)
    {
        Vector3 p = transform.position + dir * 1.4f;
        p.y = Arena.Center.y;
        return p;
    }

    void DoAttack(Attack a)
    {
        Vector3 aim = AimDir();
        int extra = Raging ? 2 : 0;
        switch (a)
        {
            case Attack.Aim:
                Shoot(aim, 0f);
                break;
            case Attack.Twin:
                Shoot(aim, -8f);
                Shoot(aim, 8f);
                break;
            case Attack.Fan3:
                Fan(aim, 3 + extra, 18f);
                break;
            case Attack.Fan5:
                Fan(aim, 5 + extra, 14f);
                break;
            case Attack.Burst: // 全方位の広範囲攻撃
                StartCoroutine(BurstRoutine(BurstCounts[stage] + extra * 2));
                break;
            case Attack.Spiral:
                StartCoroutine(SpiralRoutine());
                break;
            case Attack.Beam:
                StartCoroutine(BeamRoutine(new float[] { 0f }, 0f));
                break;
            case Attack.DoubleBeam:
                StartCoroutine(BeamRoutine(new float[] { -35f, 35f }, 0f));
                break;
            case Attack.SweepBeam:
                StartCoroutine(BeamRoutine(new float[] { 0f }, Raging ? 70f : 45f));
                break;
            case Attack.Lightning:
                CastLightning();
                break;
            case Attack.Tornado:
                Tornado.Spawn(gm, transform.position, 5.5f + stage * 0.5f, 28f + stage * 8f + (Raging ? 20f : 0f));
                if (Raging && stage >= 4) Tornado.Spawn(gm, transform.position, 5f, 30f);
                gm.OnBigMove(this, "TORNADO!");
                break;
        }
        gm.OnBossFire(this);
    }

    // 大技「落雷」: パドルの位置と、その周りに予告の円を出してから雷を落とす
    void CastLightning()
    {
        int count = Mathf.Max(1, 3 + stage + (Raging ? 2 : 0) + Difficulty.ExtraStrikes);
        float paddleAngle = -90f;
        if (gm.Paddle != null)
        {
            Vector3 pd = gm.Paddle.transform.position - Arena.Center;
            paddleAngle = Mathf.Atan2(pd.z, pd.x) * Mathf.Rad2Deg;
            LightningStrike.Spawn(gm, gm.Paddle.transform.position, 1.2f, 1.3f);
        }
        for (int i = 1; i < count; i++)
        {
            float a = (paddleAngle + Random.Range(-70f, 70f)) * Mathf.Deg2Rad;
            float r = Arena.PaddleRadius + Random.Range(-1.2f, 0.6f);
            Vector3 p = Arena.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            LightningStrike.Spawn(gm, p, 1.2f + i * 0.18f, 1.3f);
        }
        gm.OnBigMove(this, "THUNDER!");
    }

    void Fan(Vector3 dir, int count, float stepDeg)
    {
        for (int i = 0; i < count; i++)
            Shoot(dir, (i - (count - 1) * 0.5f) * stepDeg);
    }

    void Shoot(Vector3 dir, float angleDeg)
    {
        Vector3 d = Quaternion.AngleAxis(angleDeg, Vector3.up) * dir;
        gm.SpawnBullet(Origin(d), d * (bulletSpeed + (Raging ? 1f : 0f)));
    }

    // 予告で一瞬光ってから全方位に弾をばらまく
    IEnumerator BurstRoutine(int count)
    {
        busy = true;
        flash = 1f;
        yield return new WaitForSeconds(0.35f);
        if (Active)
        {
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
                Shoot(Quaternion.AngleAxis(start + i * 360f / count, Vector3.up) * Vector3.forward, 0f);
        }
        busy = false;
    }

    // 回転しながら弾を連射する
    IEnumerator SpiralRoutine()
    {
        busy = true;
        int shots = 16 + stage * 2 + (Raging ? 8 : 0);
        float a = Random.Range(0f, 360f);
        for (int i = 0; i < shots && Active; i++)
        {
            Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
            Shoot(d, 0f);
            Shoot(-d, 0f);
            a += 23f;
            yield return new WaitForSeconds(0.07f);
        }
        busy = false;
    }

    // ビーム: 細い予告線(0.9秒) → 太い光線(0.7秒)。sweepなら撃ちながら回る
    IEnumerator BeamRoutine(float[] offsets, float sweepDegPerSec)
    {
        busy = true;
        Vector3 aim = AimDir();
        float baseAngle = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
        float length = Arena.MissRadius + 1f;
        GameObject[] beams = new GameObject[offsets.Length];
        Material warn = gm.Mat(new Color(2.0f, 0.2f, 0.4f));
        Material hot = gm.Mat(BeamColor);
        for (int i = 0; i < beams.Length; i++) beams[i] = MakeBeam(warn);
        // ビームの出口に魔法陣を立てる。回転がだんだん速くなってから発射
        MagicCircle[] circles = new MagicCircle[offsets.Length];
        float circleR = 1.3f + stage * 0.08f;
        for (int i = 0; i < circles.Length; i++)
        {
            circles[i] = MagicCircle.Create(null, transform.position, circleR, gm.Mat(BeamColor), gm.Mat(new Color(3f, 3f, 3.4f)));
            if (circles[i] != null) liveBeams.Add(circles[i].gameObject);
        }

        gm.OnBeamCharge(this);
        float time = 0f;
        float sweep = 0f;
        // 予告: 魔法陣が広がりながら回転を速める
        const float charge = 1.2f;
        while (time < charge)
        {
            if (!Active) { Cleanup(beams); CleanupCircles(circles); busy = false; yield break; }
            time += Time.deltaTime;
            float k = time / charge;
            bool on = Mathf.Repeat(time * 10f, 1f) < 0.6f;
            for (int i = 0; i < beams.Length; i++)
            {
                PlaceBeam(beams[i], baseAngle + offsets[i], length, 0.15f);
                beams[i].SetActive(on);
                PlaceCircle(circles[i], baseAngle + offsets[i], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.5f)), Mathf.Lerp(40f, 900f, k * k));
            }
            yield return null;
        }
        // 発射
        gm.OnBeamFire(this);
        time = 0f;
        float width = 1.2f + stage * 0.1f;
        Material core = gm.Mat(new Color(4f, 4f, 4f));
        for (int i = 0; i < beams.Length; i++)
        {
            beams[i].SetActive(true);
            beams[i].transform.GetChild(0).GetComponent<Renderer>().sharedMaterial = hot;
            beams[i].transform.GetChild(1).GetComponent<Renderer>().sharedMaterial = core;
        }
        while (time < 0.7f)
        {
            if (!Active) break;
            time += Time.deltaTime;
            sweep += sweepDegPerSec * Time.deltaTime;
            float w = width * (1f + 0.06f * Mathf.Sin(time * 25f)); // ゆっくり脈打つ
            for (int i = 0; i < beams.Length; i++)
            {
                float ang = baseAngle + offsets[i] + sweep;
                PlaceBeam(beams[i], ang, length, w);
                PlaceCircle(circles[i], ang, 1f + 0.08f * Mathf.Sin(time * 30f), 900f);
                if (gm.Paddle != null && PaddleInBeam(ang, width)) gm.OnPaddleBeamed();
            }
            yield return null;
        }
        Cleanup(beams);
        CleanupCircles(circles);
        busy = false;
    }

    // 魔法陣をビームの出口(ボスの少し外)に、ビームの向きに向けて置く
    void PlaceCircle(MagicCircle mc, float angleDeg, float scale, float spin)
    {
        if (mc == null) return;
        Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * Vector3.forward;
        Vector3 p = transform.position + dir * 1.5f;
        p.y = Arena.Center.y;
        mc.transform.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, dir));
        mc.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        mc.ringSpeed = spin * 0.5f;
        mc.starSpeed = -spin;
        mc.runeSpeed = spin * 1.5f;
    }

    static void CleanupCircles(MagicCircle[] circles)
    {
        foreach (MagicCircle c in circles) if (c != null) Destroy(c.gameObject);
    }

    // ビームは横に寝かせた円柱(外側の色つき+中心の白い芯)。
    // ボスは回転・拡大しているので子にせず、ボスが消えたときは OnDestroy で一緒に消す
    readonly List<GameObject> liveBeams = new List<GameObject>();

    GameObject MakeBeam(Material m)
    {
        GameObject root = new GameObject("BossBeam");
        for (int k = 0; k < 2; k++)
        {
            GameObject c = GameManager.MakeDeco(root.transform, Vector3.zero, Vector3.one, m, PrimitiveType.Cylinder);
            c.transform.localPosition = Vector3.zero;
            c.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // 円柱の向きを前後に
            c.transform.localScale = k == 0 ? new Vector3(1f, 0.5f, 1f) : new Vector3(0.45f, 0.5f, 0.45f);
        }
        liveBeams.RemoveAll(b => b == null);
        liveBeams.Add(root);
        return root;
    }

    void OnDestroy()
    {
        foreach (GameObject b in liveBeams) if (b != null) Destroy(b);
    }

    void PlaceBeam(GameObject beam, float angleDeg, float length, float width)
    {
        Quaternion rot = Quaternion.Euler(0f, angleDeg, 0f);
        Vector3 dir = rot * Vector3.forward;
        Vector3 p = transform.position + dir * (length * 0.5f);
        p.y = Arena.Center.y;
        beam.transform.SetPositionAndRotation(p, rot);
        beam.transform.localScale = new Vector3(width, width, length);
    }

    bool PaddleInBeam(float angleDeg, float width)
    {
        Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * Vector3.forward;
        Vector3 d = gm.Paddle.transform.position - transform.position;
        d.y = 0f;
        float along = Vector3.Dot(d, dir);
        if (along < 0f) return false;
        float side = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, dir)));
        return side < width * 0.5f + gm.Paddle.transform.localScale.x * 0.35f;
    }

    static void Cleanup(GameObject[] beams)
    {
        foreach (GameObject b in beams) if (b != null) Destroy(b);
    }

    // ---------------------------------------------------------
    // 必殺技などで直接ダメージを与える
    public void TakeDamage(int dmg, Vector3 at)
    {
        if (!Ready || Hp <= 0) return;
        flash = 1f;
        Hp = Mathf.Max(0, Hp - dmg);
        if (!Raging && stage >= 2 && Hp > 0 && Hp <= MaxHp / 2)
        {
            Raging = true;
            gm.OnBossRage(this);
        }
        if (Hp <= 0) gm.OnBossDefeated(this);
        else gm.OnBossHit(this, at);
    }

    void OnCollisionEnter(Collision collision)
    {
        BallLauncher ball = collision.collider.GetComponent<BallLauncher>();
        if (ball == null || !Ready || Hp <= 0 || invuln > 0f) return;
        invuln = 0.03f;
        flash = 1f;
        int dmg = ball.IsPiercing ? 2 : 1;
        Hp = Mathf.Max(0, Hp - dmg);
        if (!Raging && stage >= 2 && Hp > 0 && Hp <= MaxHp / 2)
        {
            Raging = true;
            gm.OnBossRage(this);
        }
        if (Hp <= 0) gm.OnBossDefeated(this);
        else gm.OnBossHit(this, collision.GetContact(0).point);
    }
}
