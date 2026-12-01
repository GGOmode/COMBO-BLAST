using UnityEngine;

// ステージごとの背景テーマ。床・グリッド・外周の色と、背景の飾り(雲、溶岩、星、惑星など)を作る。
//   1 CYBER GRID  : 紫のネオン空間に浮かぶ立方体
//   2 SKY GARDEN  : 青空と流れる雲
//   3 INFERNO     : 赤黒い地獄、溶岩の柱と舞い上がる火の粉
//   4 DEEP SPACE  : 星空と惑星
//   5 THE CORE    : 金とマゼンタ、回転する巨大なリング
public static class StageTheme
{
    public struct Palette
    {
        public Color background, floor, grid, rim;
    }

    public static Palette Get(int stage)
    {
        Palette p = new Palette();
        switch (stage % 5)
        {
            case 1: // 天空
                p.background = new Color(0.30f, 0.50f, 0.85f);
                p.floor = new Color(0.12f, 0.20f, 0.42f);
                p.grid = new Color(1.4f, 1.6f, 2.0f);
                p.rim = new Color(2.2f, 1.9f, 1.0f);
                break;
            case 2: // 地獄
                p.background = new Color(0.10f, 0.0f, 0.0f);
                p.floor = new Color(0.10f, 0.02f, 0.01f);
                p.grid = new Color(2.6f, 0.6f, 0.05f);
                p.rim = new Color(2.4f, 0.3f, 0.1f);
                break;
            case 3: // 宇宙
                p.background = new Color(0.0f, 0.0f, 0.012f);
                p.floor = new Color(0.01f, 0.012f, 0.03f);
                p.grid = new Color(0.3f, 0.5f, 1.3f);
                p.rim = new Color(0.6f, 0.9f, 2.2f);
                break;
            case 4: // コア
                p.background = new Color(0.03f, 0.0f, 0.05f);
                p.floor = new Color(0.02f, 0.0f, 0.03f);
                p.grid = new Color(2.4f, 1.8f, 0.4f);
                p.rim = new Color(2.2f, 0.2f, 1.8f);
                break;
            default: // サイバー
                p.background = new Color(0.01f, 0.005f, 0.03f);
                p.floor = new Color(0.025f, 0.02f, 0.06f);
                p.grid = new Color(0.3f, 0.1f, 0.8f);
                p.rim = new Color(0.25f, 0.6f, 1.6f);
                break;
        }
        return p;
    }

    // 背景の飾りを root の下に作る
    public static void BuildDecor(GameManager gm, Transform root, int stage)
    {
        Random.State saved = Random.state;
        Random.InitState(1234 + stage);
        switch (stage % 5)
        {
            case 1: BuildSky(gm, root); break;
            case 2: BuildHell(gm, root); break;
            case 3: BuildSpace(gm, root); break;
            case 4: BuildCore(gm, root); break;
            default: BuildCyber(gm, root); break;
        }
        Random.state = saved;
    }

    // アリーナの外側(カメラから見える場所)のランダムな位置
    static Vector3 OutsidePoint(float minR, float maxR, float minY, float maxY)
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        float r = Random.Range(minR, maxR);
        Vector3 p = new Vector3(Mathf.Cos(a) * r, Random.Range(minY, maxY), Mathf.Sin(a) * r);
        return p;
    }

    static GameObject Deco(Transform root, Vector3 pos, Vector3 scale, Material m, PrimitiveType prim)
    {
        GameObject go = GameManager.MakeDeco(root, pos, scale, m, prim);
        go.name = "Decor";
        return go;
    }

    static void BuildCyber(GameManager gm, Transform root)
    {
        Material a = gm.Mat(new Color(0.6f, 0.2f, 1.6f));
        Material b = gm.Mat(new Color(0.2f, 1.0f, 1.8f));
        for (int i = 0; i < 28; i++)
        {
            GameObject c = Deco(root, OutsidePoint(19f, 38f, -8f, 6f), Vector3.one * Random.Range(0.6f, 2.2f), i % 2 == 0 ? a : b, PrimitiveType.Cube);
            c.transform.rotation = Random.rotation;
            Drift d = c.AddComponent<Drift>();
            d.spin = Random.onUnitSphere * Random.Range(10f, 40f);
            d.bob = Random.Range(0.2f, 0.6f);
        }
    }

    static void BuildSky(GameManager gm, Transform root)
    {
        Material cloud = gm.Mat(new Color(1.15f, 1.15f, 1.2f));
        Material sun = gm.Mat(new Color(3.5f, 3.0f, 1.8f));
        Deco(root, new Vector3(16f, 3f, 34f), Vector3.one * 7f, sun, PrimitiveType.Sphere);
        for (int i = 0; i < 16; i++)
        {
            Vector3 center = OutsidePoint(19f, 36f, -9f, -2f);
            GameObject group = new GameObject("Cloud");
            group.transform.SetParent(root, false);
            group.transform.position = center;
            int puffs = Random.Range(3, 6);
            for (int k = 0; k < puffs; k++)
            {
                Vector3 off = new Vector3(Random.Range(-2f, 2f), Random.Range(-0.4f, 0.6f), Random.Range(-1f, 1f));
                float s = Random.Range(1.5f, 3.2f);
                Deco(group.transform, center + off, new Vector3(s * 1.4f, s * 0.8f, s), cloud, PrimitiveType.Sphere);
            }
            Drift d = group.AddComponent<Drift>();
            d.velocity = new Vector3(Random.Range(0.4f, 1.0f), 0f, 0f);
            d.wrapX = 38f;
        }
    }

    static void BuildHell(GameManager gm, Transform root)
    {
        Material lava = gm.Mat(new Color(2.8f, 0.7f, 0.05f));
        Material rock = gm.Mat(new Color(0.12f, 0.03f, 0.02f));
        Material ember = gm.Mat(new Color(3.0f, 1.0f, 0.1f));
        for (int i = 0; i < 14; i++)
        {
            Vector3 p = OutsidePoint(19f, 34f, -6f, -6f);
            float h = Random.Range(4f, 12f);
            Deco(root, p + Vector3.up * (h * 0.5f - 6f), new Vector3(1.5f, h, 1.5f), rock, PrimitiveType.Cube);
            Deco(root, p + Vector3.up * (h - 6f), new Vector3(1.6f, 0.3f, 1.6f), lava, PrimitiveType.Cube);
        }
        Deco(root, new Vector3(0f, -9f, 0f), new Vector3(90f, 0.2f, 90f), lava, PrimitiveType.Cube); // 溶岩の海
        for (int i = 0; i < 60; i++)
        {
            GameObject e = Deco(root, OutsidePoint(17f, 32f, -8f, 6f), Vector3.one * Random.Range(0.08f, 0.2f), ember, PrimitiveType.Cube);
            Drift d = e.AddComponent<Drift>();
            d.velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.0f, 2.5f), 0f);
            d.spin = Random.onUnitSphere * 180f;
            d.wrapYMin = -8f;
            d.wrapYMax = 8f;
        }
    }

    static void BuildSpace(GameManager gm, Transform root)
    {
        Material star = gm.Mat(new Color(2.0f, 2.0f, 2.2f));
        Material starBlue = gm.Mat(new Color(1.2f, 1.6f, 2.8f));
        for (int i = 0; i < 220; i++)
        {
            Vector3 p = OutsidePoint(20f, 70f, -30f, 12f);
            Deco(root, p, Vector3.one * Random.Range(0.08f, 0.25f), i % 4 == 0 ? starBlue : star, PrimitiveType.Sphere);
        }
        Material planetA = gm.Mat(new Color(1.2f, 0.45f, 0.15f));
        Material planetB = gm.Mat(new Color(0.15f, 0.8f, 0.9f));
        Material ring = gm.Mat(new Color(1.6f, 1.3f, 0.8f));
        GameObject big = Deco(root, new Vector3(-22f, -4f, 32f), Vector3.one * 12f, planetA, PrimitiveType.Sphere);
        big.AddComponent<Drift>().spin = new Vector3(0f, 6f, 0f);
        GameObject rg = Deco(root, new Vector3(-22f, -4f, 32f), new Vector3(20f, 0.05f, 20f), ring, PrimitiveType.Cylinder);
        rg.transform.rotation = Quaternion.Euler(18f, 0f, 12f);
        Deco(root, new Vector3(24f, 3f, 40f), Vector3.one * 5f, planetB, PrimitiveType.Sphere);
    }

    static void BuildCore(GameManager gm, Transform root)
    {
        Material gold = gm.Mat(new Color(2.6f, 1.9f, 0.4f));
        Material mag = gm.Mat(new Color(2.4f, 0.2f, 2.0f));
        float[] radii = { 19f, 24f, 30f };
        for (int r = 0; r < radii.Length; r++)
        {
            GameObject ringRoot = new GameObject("CoreRing");
            ringRoot.transform.SetParent(root, false);
            ringRoot.transform.position = new Vector3(0f, -2f - r * 1.5f, 0f);
            int n = 28 + r * 10;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 p = ringRoot.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radii[r];
                GameObject seg = Deco(ringRoot.transform, p, new Vector3(0.5f, 0.3f, 1.4f), r % 2 == 0 ? gold : mag, PrimitiveType.Cube);
                seg.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
            }
            ringRoot.transform.rotation = Quaternion.Euler(r * 6f, 0f, -r * 4f);
            Drift d = ringRoot.AddComponent<Drift>();
            d.spin = new Vector3(0f, (r % 2 == 0 ? 1f : -1f) * (8f + r * 4f), 0f);
        }
    }
}
