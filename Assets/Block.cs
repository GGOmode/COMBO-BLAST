using System.Collections;
using UnityEngine;

public enum BlockType { Normal, Explosive, Metal }

// ブロック1個。耐久(hp)があり、色で残り耐久がわかる。
// 爆弾ブロックは周りを巻き込み、鉄ブロックは壊れない。
public class Block : MonoBehaviour
{
    public GameManager gameManager; // GameManager スクリプトへの参照
    public BlockType type = BlockType.Normal;
    public int hp = 1;
    public bool dropsItem;

    public int maxHp { get; private set; }
    public bool Breakable { get { return type != BlockType.Metal; } }

    Renderer rend;
    Vector3 baseScale;
    bool dead;
    Coroutine punchCo;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        baseScale = transform.localScale;
        maxHp = hp;
    }

    public void Setup(GameManager gm, BlockType t, int startHp, bool item, float dropDelay)
    {
        gameManager = gm;
        type = t;
        hp = (t == BlockType.Normal) ? Mathf.Max(1, startHp) : 1;
        maxHp = hp;
        dropsItem = item;
        Refresh();
        StartCoroutine(DropIn(dropDelay));
    }

    void OnCollisionEnter(Collision collision)
    {
        BallLauncher ball = collision.collider.GetComponent<BallLauncher>();
        if (ball == null) return;
        if (gameManager == null) gameManager = GameManager.Instance;
        if (gameManager == null) { Destroy(gameObject); return; }

        if (type == BlockType.Metal)
        {
            gameManager.OnMetalHit(this);
            Punch();
            return;
        }
        Hit(ball.IsPiercing ? 99 : 1);
    }

    public void Hit(int damage)
    {
        if (dead || !Breakable) return;
        hp -= damage;
        if (hp <= 0)
        {
            dead = true;
            if (gameManager != null) gameManager.OnBlockBroken(this);
            Destroy(gameObject);
        }
        else
        {
            if (gameManager != null) gameManager.OnBlockDamaged(this);
            Refresh();
            Punch();
        }
    }

    void Refresh()
    {
        if (rend != null && gameManager != null) rend.sharedMaterial = gameManager.MaterialFor(this);
    }

    void Punch()
    {
        if (!gameObject.activeInHierarchy) return;
        if (punchCo != null) StopCoroutine(punchCo);
        punchCo = StartCoroutine(PunchRoutine());
    }

    // 当たった瞬間に白く光って少し膨らむ
    IEnumerator PunchRoutine()
    {
        if (rend != null && gameManager != null) rend.sharedMaterial = gameManager.Mat(new Color(3f, 3f, 3f));
        float t = 0f;
        while (t < 0.12f)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - t / 0.12f;
            transform.localScale = baseScale * (1f + 0.18f * k);
            if (t > 0.05f) Refresh();
            yield return null;
        }
        transform.localScale = baseScale;
        Refresh();
    }

    // ステージ開始時に上から降ってくる
    IEnumerator DropIn(float delay)
    {
        Vector3 target = transform.position;
        Vector3 start = target + Vector3.up * 8f;
        transform.position = start;
        yield return new WaitForSeconds(delay);
        float t = 0f;
        const float dur = 0.35f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            transform.position = Vector3.LerpUnclamped(start, target, ease);
            yield return null;
        }
        transform.position = target;
    }
}
