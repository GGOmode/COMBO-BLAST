using UnityEngine;

// ボスの弾。パドルに当たるとパドルが一瞬鈍る。ボールで打ち消せる。
public class Bullet : MonoBehaviour
{
    public Vector3 velocity;
    GameManager gm;

    public void Setup(GameManager manager, Vector3 v)
    {
        gm = manager;
        velocity = v;
    }

    void Update()
    {
        if (gm == null) { Destroy(gameObject); return; }
        if (gm.State != GameState.Playing) return;

        transform.position += velocity * gm.EnemyTimeScale * Time.deltaTime;
        transform.Rotate(0f, 540f * Time.deltaTime, 0f, Space.World);
        Vector3 p = transform.position;

        // パドルに当たった
        if (gm.Paddle != null && Arena.TouchesPaddle(gm.Paddle.transform, p, 0.2f))
        {
            gm.OnPaddleShot(this);
            gm.RemoveBullet(this);
            return;
        }

        // ボールで打ち消す
        if (gm.BallTouches(p, 0.65f))
        {
            gm.OnBulletCanceled(this);
            gm.RemoveBullet(this);
            return;
        }

        if (Arena.IsOutside(p, 0.6f)) gm.RemoveBullet(this);
    }
}
