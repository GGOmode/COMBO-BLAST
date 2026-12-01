using UnityEngine;
using TMPro;

// 得点などをその場にふわっと浮かべて消す文字
public class FloatingText : MonoBehaviour
{
    TextMeshPro tmp;
    Camera cam;
    float life;
    const float Duration = 0.8f;

    public static void Spawn(string text, Vector3 pos, Color color, float size, Camera cam)
    {
        GameObject go = new GameObject("FloatingText");
        go.transform.position = pos;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = color;
        t.rectTransform.sizeDelta = new Vector2(6f, 2f);
        FloatingText f = go.AddComponent<FloatingText>();
        f.tmp = t;
        f.cam = cam;
        if (cam != null) go.transform.rotation = cam.transform.rotation;
    }

    void Update()
    {
        life += Time.unscaledDeltaTime;
        float k = life / Duration;
        transform.position += Vector3.up * 2.0f * Time.unscaledDeltaTime + Vector3.forward * 0.8f * Time.unscaledDeltaTime;
        if (tmp != null) tmp.alpha = 1f - k * k;
        transform.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : 1f);
        if (cam != null) transform.rotation = cam.transform.rotation;
        if (life >= Duration) Destroy(gameObject);
    }
}
