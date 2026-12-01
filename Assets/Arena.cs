using UnityEngine;

// 円形アリーナの形とステージデータをまとめたクラス(プレイ中とエディタの両方で使う)。
// 中央にボス、その周りにブロックの輪が最大3重、外周をパドルが回る。
public static class Arena
{
    public static readonly Vector3 Center = new Vector3(0f, 1f, 0f);
    public const float PaddleRadius = 9.5f;   // パドルが回る円の半径(ボスとの距離)
    public const float MissRadius = 10.6f;    // ここより外に出たボールは消える
    public const float FloorRadius = 11.2f;
    public static readonly float[] RingRadii = { 2.8f, 3.8f, 4.8f };
    public const float BlockDepth = 0.55f;
    public const float BlockHeight = 0.8f;

    // ---- ステージ定義(内側の輪 → 外側の輪) ----
    // 1文字がブロック1個。文字数がその輪のブロック数になる
    // . 空き  1/2/3 耐久  X 爆弾  # 壊れない鉄  ? アイテム確定
    public static readonly string[] StageNames = { "CYBER GRID", "SKY GARDEN", "INFERNO", "DEEP SPACE", "THE CORE" };
    public static readonly string[][] Stages =
    {
        new string[] {
            "11111111",
            "111?11111?11",
        },
        new string[] {
            "21212121",
            "1212?1212121?212",
            "1.1.1.1.1.1.1.1.1.1.",
        },
        new string[] {
            "3#33#33#",
            "22X222X222X2",
            "1111?1111111?111111?",
        },
        new string[] {
            "X2X2X2X2",
            "2X12?2X12X12?2X1",
            "1.1X1.1?1.1X1.1?1.1X",
        },
        new string[] {
            "#3#3#3#3#3",
            "3X33X33?3X33X3",
            "2222?2222X2222?2222X2222",
        },
    };

    // 輪の何番目のブロックの位置・向き・大きさ
    public static void BlockPose(int ring, int index, int count, out Vector3 pos, out Quaternion rot, out Vector3 scale)
    {
        float r = RingRadii[Mathf.Clamp(ring, 0, RingRadii.Length - 1)];
        float offset = (ring % 2 == 1) ? 0.5f : 0f; // 輪ごとに少しずらして隙間をそろえない
        float a = (index + offset) / count * Mathf.PI * 2f + Mathf.PI * 0.5f;
        pos = Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
        rot = Quaternion.LookRotation(Center - pos, Vector3.up);
        float len = 2f * Mathf.PI * r / count * 0.86f;
        scale = new Vector3(len, BlockHeight, BlockDepth);
    }

    // パドルの角度(度)から位置と向き。向きは中央を向く
    public static void PaddlePose(float angleDeg, out Vector3 pos, out Quaternion rot)
    {
        float a = angleDeg * Mathf.Deg2Rad;
        pos = Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PaddleRadius;
        rot = Quaternion.LookRotation(Center - pos, Vector3.up);
    }

    public static float DistanceFromCenter(Vector3 p)
    {
        Vector3 d = p - Center;
        d.y = 0f;
        return d.magnitude;
    }

    public static bool IsOutside(Vector3 p, float extra = 0f)
    {
        return DistanceFromCenter(p) > MissRadius + extra;
    }

    // 外向きの方向(中央からpへ)
    public static Vector3 Outward(Vector3 p)
    {
        Vector3 d = p - Center;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.back;
    }

    // パドルから見た座標(x:パドルの横方向、z:中央方向)
    public static Vector3 ToPaddleLocal(Transform paddle, Vector3 p)
    {
        Vector3 d = p - paddle.position;
        d.y = 0f;
        return Quaternion.Inverse(paddle.rotation) * d;
    }

    // パドルに触れているか(アイテムや弾の当たり判定)
    public static bool TouchesPaddle(Transform paddle, Vector3 p, float margin)
    {
        Vector3 l = ToPaddleLocal(paddle, p);
        return Mathf.Abs(l.x) < paddle.localScale.x * 0.5f + margin && Mathf.Abs(l.z) < paddle.localScale.z * 0.5f + margin;
    }

    // カメラはアリーナ全体を斜め上から見下ろす
    public static readonly Vector3 CameraPos = new Vector3(0f, 25f, -11.5f);
    public static Quaternion CameraRot
    {
        get { return Quaternion.LookRotation(new Vector3(0f, 0f, 0.8f) - CameraPos, Vector3.up); }
    }
}
