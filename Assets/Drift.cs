using UnityEngine;

// 背景の飾りをゆっくり動かす(移動・回転・上下にゆれる・画面外で反対側へ戻る)
public class Drift : MonoBehaviour
{
    public Vector3 velocity;
    public Vector3 spin;
    public float bob;
    public float wrapX;
    public float wrapYMin, wrapYMax;
    float t;
    Vector3 basePos;

    void Start()
    {
        basePos = transform.position;
        t = Random.Range(0f, 10f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        basePos += velocity * dt;
        if (wrapX > 0f && basePos.x > wrapX) basePos.x = -wrapX;
        if (wrapYMax > wrapYMin && basePos.y > wrapYMax) basePos.y = wrapYMin;
        transform.position = basePos + Vector3.up * Mathf.Sin(t) * bob;
        if (spin != Vector3.zero) transform.Rotate(spin * dt, Space.World);
    }
}
