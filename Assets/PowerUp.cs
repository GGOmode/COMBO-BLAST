using UnityEngine;
using TMPro;

public enum PowerType { Multi, Wide, Pierce, Slow, Life }

// ブロックから落ちてくるアイテム。パドルで取ると効果が出る。
public class PowerUp : MonoBehaviour
{
    public PowerType type;
    public float fallSpeed = 3.5f;

    GameManager gm;
    Transform spin;
    Transform label;
    Camera cam;

    public static void Describe(PowerType t, out Color color, out string letter)
    {
        switch (t)
        {
            case PowerType.Multi: color = new Color(0.2f, 1.8f, 2.6f); letter = "3"; break;
            case PowerType.Wide: color = new Color(0.3f, 2.6f, 0.8f); letter = "W"; break;
            case PowerType.Pierce: color = new Color(2.6f, 0.4f, 2.2f); letter = "P"; break;
            case PowerType.Slow: color = new Color(2.6f, 2.2f, 0.4f); letter = "S"; break;
            default: color = new Color(2.8f, 0.5f, 1.0f); letter = "+1"; break;
        }
    }

    public static string LongName(PowerType t)
    {
        switch (t)
        {
            case PowerType.Multi: return "TRIPLE SHOT!";
            case PowerType.Wide: return "WIDE PADDLE!";
            case PowerType.Pierce: return "PIERCE!";
            case PowerType.Slow: return "SLOW ENEMY";
            default: return "1UP!";
        }
    }

    public void Setup(GameManager manager, PowerType t, Transform spinTarget, string letter, Color color, Camera camera)
    {
        gm = manager;
        type = t;
        spin = spinTarget;
        cam = camera;

        GameObject go = new GameObject("Label");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = letter;
        tmp.fontSize = 6f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.Lerp(color, Color.white, 0.5f);
        tmp.rectTransform.sizeDelta = new Vector2(3f, 1.5f);
        label = go.transform;
    }

    void Update()
    {
        if (gm == null) { Destroy(gameObject); return; }
        if (gm.State != GameState.Playing) return;

        // 中央から外へ向かって流れていく
        transform.position += Arena.Outward(transform.position) * fallSpeed * Time.deltaTime;
        if (spin != null) spin.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);

        if (gm.Paddle != null && Arena.TouchesPaddle(gm.Paddle.transform, transform.position, 0.4f))
        {
            gm.CollectPowerUp(this);
            Destroy(gameObject);
            return;
        }
        if (Arena.IsOutside(transform.position, 0.3f))
        {
            gm.ForgetPowerUp(this);
            Destroy(gameObject);
        }
    }

    void LateUpdate()
    {
        if (label != null && cam != null) label.rotation = cam.transform.rotation;
    }
}
