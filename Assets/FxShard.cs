using UnityEngine;

// ブロックが壊れたときに飛び散る小さな破片
public class FxShard : MonoBehaviour
{
    public Vector3 velocity;
    float life;
    float duration;
    Vector3 startScale;
    Vector3 spinAxis;

    void Start()
    {
        duration = Random.Range(0.4f, 0.7f);
        startScale = transform.localScale;
        spinAxis = Random.onUnitSphere;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        life += dt;
        velocity += Vector3.down * 18f * dt;
        transform.position += velocity * dt;
        if (transform.position.y < 0.55f && velocity.y < 0f)
        {
            velocity.y = -velocity.y * 0.4f; // 床で軽く跳ねる
            transform.position = new Vector3(transform.position.x, 0.55f, transform.position.z);
        }
        transform.Rotate(spinAxis, 720f * dt, Space.World);
        transform.localScale = startScale * Mathf.Clamp01(1f - life / duration);
        if (life >= duration) Destroy(gameObject);
    }
}
