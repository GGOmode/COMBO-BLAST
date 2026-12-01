using UnityEngine;

// 必殺技 COMBO BLAST の衝撃波。パドルから光る輪が広がって消える。
public class ComboBlastWave : MonoBehaviour
{
    float t;
    const float Duration = 0.6f;
    Transform ring, core, circle;

    public static void Spawn(GameManager gm, Vector3 at)
    {
        GameObject go = new GameObject("ComboBlastWave");
        go.transform.position = new Vector3(at.x, Arena.Center.y, at.z);
        ComboBlastWave w = go.AddComponent<ComboBlastWave>();
        w.ring = GameManager.MakeDeco(go.transform, go.transform.position, new Vector3(1f, 0.04f, 1f), gm.Mat(new Color(3.2f, 2.6f, 0.8f)), PrimitiveType.Cylinder).transform;
        MagicCircle mc = MagicCircle.Create(go.transform, go.transform.position + Vector3.up * 0.05f, 1f, gm.Mat(new Color(3.2f, 2.6f, 0.8f)), gm.Mat(new Color(3f, 1f, 2.6f)));
        if (mc != null) { mc.ringSpeed = 200f; mc.starSpeed = -300f; w.circle = mc.transform; }
        w.core = GameManager.MakeDeco(go.transform, go.transform.position + Vector3.up * 0.02f, new Vector3(1f, 0.05f, 1f), gm.Mat(new Color(3f, 1f, 2.6f)), PrimitiveType.Cylinder).transform;
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / Duration);
        float r = Mathf.Lerp(1f, Arena.FloorRadius * 2.2f, 1f - (1f - k) * (1f - k));
        float h = Mathf.Lerp(0.3f, 0.01f, k);
        ring.localScale = new Vector3(r, h, r);
        core.localScale = new Vector3(r * 0.5f, h * 1.2f, r * 0.5f);
        if (circle != null) circle.localScale = Vector3.one * Mathf.Lerp(1f, 5f, k);
        if (k >= 1f) Destroy(gameObject);
    }
}
