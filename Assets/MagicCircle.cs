using UnityEngine;

// soraがBlenderで作った魔法陣(Resources/Models/MagicCircle.fbx)を光らせて回す。
// 外側の輪はゆっくり、星は逆回り、小さな円(Rune)はそれぞれその場で回る。
public class MagicCircle : MonoBehaviour
{
    public float ringSpeed = 20f, starSpeed = -45f, runeSpeed = 120f;
    Transform ring, star;
    Transform[] runes = new Transform[0];

    static GameObject prefab;
    static bool loaded;

    // 床と平行な魔法陣を作る。radius はワールドでの半径。モデルが見つからなければ null
    public static MagicCircle Create(Transform parent, Vector3 pos, float radius, Material ringMat, Material starMat)
    {
        if (!loaded)
        {
            prefab = Resources.Load<GameObject>("Models/MagicCircle");
            loaded = true;
        }
        if (prefab == null) return null;

        GameObject root = new GameObject("MagicCircle");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.position = pos;
        MagicCircle mc = root.AddComponent<MagicCircle>();

        GameObject m = Instantiate(prefab, root.transform);
        m.name = "Model";
        m.transform.localPosition = Vector3.zero;
        m.transform.localRotation = Quaternion.identity;
        m.transform.localScale = Vector3.one;

        // 書き出し時の向きの違いに備えて、平たい向きになっていなければ寝かせる
        Bounds b = WorldBounds(m);
        if (b.size.y > b.size.z * 2f) m.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        b = WorldBounds(m);
        float r = Mathf.Max(b.extents.x, b.extents.z);
        if (r > 0.0001f) m.transform.localScale = Vector3.one * (radius / r);

        foreach (Transform t in m.GetComponentsInChildren<Transform>())
        {
            if (t.name.StartsWith("Ring")) mc.ring = t;
            else if (t.name.StartsWith("Star")) mc.star = t;
        }
        System.Collections.Generic.List<Transform> rs = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in m.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Rune")) rs.Add(t);
        mc.runes = rs.ToArray();

        foreach (Renderer rd in m.GetComponentsInChildren<Renderer>())
        {
            rd.sharedMaterial = rd.name.StartsWith("Ring") ? ringMat : starMat;
            rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rd.receiveShadows = false;
        }
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Destroy(c);
        return mc;
    }

    static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector3 up = transform.up; // 床の法線まわりに回す
        if (ring != null) ring.Rotate(up, ringSpeed * dt, Space.World);
        if (star != null) star.Rotate(up, starSpeed * dt, Space.World);
        for (int i = 0; i < runes.Length; i++)
            runes[i].Rotate(up, (i % 2 == 0 ? runeSpeed : -runeSpeed) * dt, Space.World);
    }
}
