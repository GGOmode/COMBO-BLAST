using UnityEngine;

// ボール。最初はパドルの内側に乗っていて、スペース(またはクリック)で中央へ向けて発射する。
// パドルのどこに当たったかで跳ね返る角度が変わる(端ほど斜め)。
// アリーナの外周より外へ出るとミス。
[RequireComponent(typeof(Rigidbody))]
public class BallLauncher : MonoBehaviour
{
    //GUIで数字を変更できるようにするため,publicを使う
    public float speed = 10.0f;
    public float lifetime = 7f; // 連射したボールはこの秒数で消える
    float age;
    public GameManager gameManager;

    public bool Launched { get; private set; }
    public bool IsPiercing { get { return gameManager != null && gameManager.PierceActive; } }
    public Vector3 Velocity { get { return rb != null ? rb.linearVelocity : Vector3.zero; } }

    Rigidbody rb;
    Transform holder;
    Vector3 lastVelocity;
    TrailRenderer trail;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        trail = GetComponent<TrailRenderer>();
    }

    // パドルの上に乗せる
    public void Hold(Transform paddle)
    {
        holder = paddle;
        Launched = false;
        rb.isKinematic = true;
        if (trail != null) trail.emitting = false;
        Follow();
    }

    public void Launch(Vector3 direction)
    {
        holder = null;
        Launched = true;
        rb.isKinematic = false;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
        rb.linearVelocity = direction.normalized * CurrentSpeed();
        lastVelocity = rb.linearVelocity;
        if (trail != null) { trail.Clear(); trail.emitting = true; }
    }

    // パドルが向いている方向(中央向き)を少しランダムにずらして発射
    public void LaunchFromHolder()
    {
        Vector3 dir = holder != null ? holder.forward : Vector3.forward;
        Launch(Quaternion.AngleAxis(Random.Range(-20f, 20f), Vector3.up) * dir);
    }

    float CurrentSpeed()
    {
        if (gameManager != null) speed = gameManager.CurrentBallSpeed;
        return speed;
    }

    void Follow()
    {
        if (holder == null) return;
        Vector3 p = holder.position + holder.forward * 0.85f;
        p.y = Arena.Center.y;
        rb.position = p;
        transform.position = p;
    }

    void Update()
    {
        if (!Launched) Follow();
    }

    void FixedUpdate()
    {
        if (!Launched) return;

        // 速さを一定に保つ
        Vector3 v = rb.linearVelocity;
        v.y = 0f;
        if (v.sqrMagnitude < 0.01f) v = lastVelocity.sqrMagnitude > 0.01f ? lastVelocity : -Arena.Outward(transform.position);
        rb.linearVelocity = v.normalized * CurrentSpeed();
        lastVelocity = rb.linearVelocity;

        age += Time.fixedDeltaTime;
        if (gameManager != null && (Arena.IsOutside(transform.position) || age > lifetime))
            gameManager.OnBallLost(this);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!Launched) return;

        Controller paddle = collision.collider.GetComponent<Controller>();
        if (paddle != null)
        {
            // 当たった位置で角度を決める(中央=中心へまっすぐ、端=最大55度)
            Transform pt = paddle.transform;
            float half = pt.localScale.x * 0.5f;
            float offset = Mathf.Clamp(Arena.ToPaddleLocal(pt, transform.position).x / half, -1f, 1f);
            Vector3 dir = Quaternion.AngleAxis(offset * 55f, Vector3.up) * pt.forward;
            rb.linearVelocity = dir * CurrentSpeed();
            lastVelocity = rb.linearVelocity;
            if (gameManager != null) gameManager.OnPaddleHit(this);
            return;
        }

        Block block = collision.collider.GetComponent<Block>();
        if (block != null)
        {
            // 貫通中は壊れるブロックをすり抜ける
            if (IsPiercing && block.Breakable) rb.linearVelocity = lastVelocity;
            return;
        }

        if (collision.collider.GetComponent<Boss>() != null) return; // ボスの音はGameManagerが鳴らす

        if (collision.collider.GetComponent<BallLauncher>() == null && gameManager != null)
            gameManager.OnWallHit(this);
    }
}
