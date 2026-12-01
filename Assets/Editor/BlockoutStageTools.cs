using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Unityのメニューに「Blockout」を追加するエディタ拡張。
// プレイ時と同じ円形アリーナの見た目とステージを、シーンに実物として置ける。
// 置いたブロックは手で動かしたり、複製したり、Inspectorで種類や耐久を変えたりできる。
public static class BlockoutStageTools
{
    const string MatFolder = "Assets/NeonMaterials";
    const string BlockPrefabPath = "Assets/Block.prefab";

    [MenuItem("Blockout/ネオンの見た目をシーンに適用", false, 0)]
    static void ApplyLookMenu()
    {
        ApplyLook(1);
        Debug.Log("[Blockout] 円形アリーナの見た目をシーンに適用しました。Ctrl+S でシーンを保存してください。");
    }

    [MenuItem("Blockout/ステージをシーンに配置/1 CYBER GRID", false, 20)]
    static void Place1() { PlaceStage(1); }

    [MenuItem("Blockout/ステージをシーンに配置/2 SKY GARDEN", false, 21)]
    static void Place2() { PlaceStage(2); }

    [MenuItem("Blockout/ステージをシーンに配置/3 INFERNO", false, 22)]
    static void Place3() { PlaceStage(3); }

    [MenuItem("Blockout/ステージをシーンに配置/4 DEEP SPACE", false, 23)]
    static void Place4() { PlaceStage(4); }

    [MenuItem("Blockout/ステージをシーンに配置/5 THE CORE", false, 24)]
    static void Place5() { PlaceStage(5); }

    [MenuItem("Blockout/ブロックの色を種類と耐久に合わせる", false, 40)]
    static void RefreshColorsMenu()
    {
        int n = RefreshBlockColors();
        MarkDirty();
        Debug.Log("[Blockout] ブロック " + n + " 個の色を更新しました。");
    }

    [MenuItem("Blockout/シーンのステージを消す(全ステージ自動生成に戻す)", false, 60)]
    static void ClearStageMenu()
    {
        Undo.SetCurrentGroupName("Clear Blockout Stage");
        RemoveStage();
        MarkDirty();
        Debug.Log("[Blockout] シーンのステージを消しました。再生すると全ステージが自動生成されます。");
    }

    // ---------------------------------------------------------
    static void PlaceStage(int stageNumber)
    {
        Undo.SetCurrentGroupName("Place Blockout Stage " + stageNumber);
        int group = Undo.GetCurrentGroup();

        ApplyLook(stageNumber);
        RemoveStage();

        GameObject root = new GameObject("StageLayout (Stage " + stageNumber + ")");
        StageLayout layout = root.AddComponent<StageLayout>();
        layout.stageNumber = stageNumber;
        layout.startFromThisStage = true;
        layout.formatVersion = StageLayout.CurrentFormat;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BlockPrefabPath);
        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        string[] rings = Arena.Stages[stageNumber - 1];

        for (int ring = 0; ring < rings.Length; ring++)
        {
            for (int i = 0; i < rings[ring].Length; i++)
            {
                BlockType type;
                int hp;
                bool item;
                if (!GameManager.ParseCell(rings[ring][i], out type, out hp, out item)) continue;

                GameObject go;
                if (prefab != null)
                {
                    go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                }
                else
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.AddComponent<Block>();
                    go.transform.SetParent(root.transform, false);
                }
                Vector3 pos, scale;
                Quaternion rot;
                Arena.BlockPose(ring, i, rings[ring].Length, out pos, out rot, out scale);
                go.name = "Block_" + ring + "_" + i;
                go.transform.SetPositionAndRotation(pos, rot);
                go.transform.localScale = scale;

                Block b = go.GetComponent<Block>();
                b.type = type;
                b.hp = hp;
                b.dropsItem = item;
                b.gameManager = gm;
                Paint(go, NameFor(b), GameManager.ColorFor(b));
            }
        }

        // ボスの出る場所の目印(プレイ中とビルドでは消える)
        GameObject preview = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(preview.GetComponent<Collider>());
        preview.name = "BossPreview";
        preview.tag = "EditorOnly";
        preview.transform.SetParent(root.transform, false);
        preview.transform.position = new Vector3(Arena.Center.x, 1.1f, Arena.Center.z);
        preview.transform.localScale = Boss.Size;
        Paint(preview, "BossPreview", Boss.Colors[stageNumber - 1]);

        Undo.RegisterCreatedObjectUndo(root, "Place Blockout Stage");
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = root;
        MarkDirty();
        Debug.Log("[Blockout] ステージ " + stageNumber + " をシーンに配置しました。ブロックは自由に動かせます。Ctrl+S でシーンを保存してください。");
    }

    static void RemoveStage()
    {
        foreach (StageLayout l in Object.FindObjectsByType<StageLayout>(FindObjectsSortMode.None))
        {
            if (l != null) Undo.DestroyObjectImmediate(l.gameObject);
        }
        foreach (Block b in Object.FindObjectsByType<Block>(FindObjectsSortMode.None))
        {
            if (b != null) Undo.DestroyObjectImmediate(b.gameObject);
        }
        GameObject preview = GameObject.Find("BossPreview");
        if (preview != null) Undo.DestroyObjectImmediate(preview);
    }

    static int RefreshBlockColors()
    {
        int n = 0;
        foreach (Block b in Object.FindObjectsByType<Block>(FindObjectsSortMode.None))
        {
            Paint(b.gameObject, NameFor(b), GameManager.ColorFor(b));
            n++;
        }
        AssetDatabase.SaveAssets();
        return n;
    }

    // ---------------------------------------------------------
    // 円形アリーナの見た目(床・線・カメラ・パドル)をシーンに作る。色はそのステージのテーマ
    static void ApplyLook(int stageNumber)
    {
        StageTheme.Palette pal = StageTheme.Get(stageNumber - 1);

        // 四角い部屋の壁と古いグリッドは隠す(消さないので、元に戻すときはチェックを入れ直すだけ)
        foreach (string n in new string[] { "Wall1", "Wall2", "Wall3", "Wall4", "NeonGrid" })
        {
            GameObject go = GameObject.Find(n);
            if (go != null)
            {
                Undo.RecordObject(go, "Hide Wall");
                go.SetActive(false);
            }
        }
        GameObject floor = GameObject.Find("Floor");
        if (floor != null)
        {
            Renderer fr = floor.GetComponent<Renderer>();
            if (fr != null) { Undo.RecordObject(fr, "Hide Floor"); fr.enabled = false; }
        }

        // 床と線を作り直す
        GameObject old = GameObject.Find("ArenaDeco");
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject arena = new GameObject("ArenaDeco");
        GameManager.BuildArenaDecor(arena.transform,
            GetMat("ArenaFloor", pal.floor), GetMat("ArenaGrid", pal.grid), GetMat("ArenaRim", pal.rim), GetMat("DangerLine", GameManager.ColDanger));
        Undo.RegisterCreatedObjectUndo(arena, "Arena Deco");

        // パドルとボールを手前に置く
        GameObject paddle = GameObject.Find("Player");
        if (paddle != null)
        {
            Vector3 pos;
            Quaternion rot;
            Arena.PaddlePose(-90f, out pos, out rot);
            Undo.RecordObject(paddle.transform, "Place Paddle");
            paddle.transform.SetPositionAndRotation(pos, rot);
            paddle.transform.localScale = new Vector3(2.2f, 0.6f, 0.5f);
            Paint(paddle, "Paddle", GameManager.ColPaddle);
            GameObject ball = GameObject.Find("Ball");
            if (ball != null)
            {
                Undo.RecordObject(ball.transform, "Place Ball");
                ball.transform.position = pos + rot * Vector3.forward * 0.85f;
                Paint(ball, "Ball", GameManager.ColBall);
            }
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            Undo.RecordObject(cam, "Arena Camera");
            Undo.RecordObject(cam.transform, "Arena Camera");
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = pal.background;
            cam.transform.SetPositionAndRotation(Arena.CameraPos, Arena.CameraRot);
        }

        // Game ビューでも光って見えるように Bloom を強める
        Volume vol = Object.FindFirstObjectByType<Volume>();
        if (vol != null && vol.sharedProfile != null)
        {
            Bloom bloom;
            if (vol.sharedProfile.TryGet(out bloom))
            {
                Undo.RecordObject(bloom, "Neon Bloom");
                bloom.active = true;
                bloom.intensity.Override(1.6f);
                bloom.threshold.Override(0.9f);
                bloom.scatter.Override(0.7f);
                EditorUtility.SetDirty(bloom);
            }
            Vignette vig;
            if (vol.sharedProfile.TryGet(out vig))
            {
                Undo.RecordObject(vig, "Neon Vignette");
                vig.intensity.Override(0.38f);
                EditorUtility.SetDirty(vig);
            }
            EditorUtility.SetDirty(vol.sharedProfile);
        }

        AssetDatabase.SaveAssets();
        MarkDirty();
    }

    // ---------------------------------------------------------
    static string NameFor(Block b)
    {
        if (b.type == BlockType.Metal) return "Block_Metal";
        if (b.type == BlockType.Explosive) return "Block_Bomb";
        if (b.dropsItem) return "Block_Item";
        if (b.hp >= 3) return "Block_Hp3";
        if (b.hp == 2) return "Block_Hp2";
        return "Block_Hp1";
    }

    static void Paint(GameObject go, string matName, Color c)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;
        Undo.RecordObject(r, "Neon Material");
        r.sharedMaterial = GetMat(matName, c);
        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
    }

    // Assets/NeonMaterials に色ごとのマテリアルを作る(あれば色だけ更新)
    static Material GetMat(string name, Color c)
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets", "NeonMaterials");
        string path = MatFolder + "/Neon_" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        GameManager.SetMatColor(m, c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        m.globalIlluminationFlags = c.maxColorComponent > 1f ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MarkDirty()
    {
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
}
