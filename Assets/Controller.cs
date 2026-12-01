using UnityEngine;

// パドルの操作。円形アリーナの外周をぐるっと回る。
// A/D か ←/→ で回転、マウスを動かすとマウスの方向へ回る。
[RequireComponent(typeof(Rigidbody))]
public class Controller : MonoBehaviour
{
    public float turnSpeed = 150f;       // キー操作の回転の速さ(度/秒)
    public float mouseTurnSpeed = 540f;  // マウスに追いつく速さ(度/秒)
    public bool useMouse = true;
    public float mouseSensitivity = 4f; // 後ろからの視点のとき、マウス左右1単位で回る角度
    [HideInInspector] public bool canMove = true;
    [HideInInspector] public bool followCameraMode = true;

    public float Angle { get { return angle; } }

    // PR動画の自動プレイ用: true のあいだ入力を無視して autoAngle に向かって回る
    [HideInInspector] public bool autopilot;
    [HideInInspector] public float autoAngle = -90f;

    Rigidbody rb;
    float angle = -90f;       // -90度 = 画面の手前
    float targetAngle = -90f;
    bool followMouse;
    Vector3 lastMouse;
    float keyInput;
    float mouseDelta;
    float stunTimer;

    // ボスの弾に当たると、しばらく動きが鈍くなる
    public bool Stunned { get { return stunTimer > 0f; } }
    public void Stun(float seconds) { stunTimer = Mathf.Max(stunTimer, seconds); }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.None;
        lastMouse = Input.mousePosition;
        Place(true);
    }

    void Update()
    {
        stunTimer -= Time.deltaTime;
        keyInput = canMove ? Input.GetAxisRaw("Horizontal") : 0f;

        if (keyInput != 0f) followMouse = false;
        if (followCameraMode)
        {
            // 後ろからの視点: マウスを左右に動かした分だけ回る(FPSのような操作)
            followMouse = false;
            if (canMove && useMouse) mouseDelta += Input.GetAxis("Mouse X") * mouseSensitivity;
        }
        else if (useMouse && canMove && (Input.mousePosition - lastMouse).sqrMagnitude > 4f)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Ray ray = cam.ScreenPointToRay(Input.mousePosition);
                Plane plane = new Plane(Vector3.up, Arena.Center);
                float dist;
                if (plane.Raycast(ray, out dist))
                {
                    Vector3 d = ray.GetPoint(dist) - Arena.Center;
                    if (d.sqrMagnitude > 0.5f)
                    {
                        targetAngle = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
                        followMouse = true;
                    }
                }
            }
        }
        lastMouse = Input.mousePosition;
    }

    void FixedUpdate()
    {
        float slow = Stunned ? 0.3f : 1f;
        if (autopilot) angle = Mathf.MoveTowardsAngle(angle, autoAngle, 220f * Time.fixedDeltaTime);
        else if (!canMove) { }
        else if (followMouse)
        {
            angle = Mathf.MoveTowardsAngle(angle, targetAngle, mouseTurnSpeed * slow * Time.fixedDeltaTime);
        }
        else
        {
            // 右キーで反時計回り(パドルから見て右へ動く)
            angle += keyInput * turnSpeed * slow * Time.fixedDeltaTime;
            angle += mouseDelta * slow;
        }
        mouseDelta = 0f;
        angle = Mathf.Repeat(angle + 180f, 360f) - 180f;
        Place(false);
    }

    void Place(bool immediate)
    {
        Vector3 pos;
        Quaternion rot;
        Arena.PaddlePose(angle, out pos, out rot);
        pos.y = Arena.Center.y;
        if (immediate || rb == null)
        {
            transform.SetPositionAndRotation(pos, rot);
            if (rb != null) { rb.position = pos; rb.rotation = rot; }
        }
        else
        {
            rb.MovePosition(pos);
            rb.MoveRotation(rot);
        }
    }

    // ゲーム開始・ミス時に手前へ戻す
    public void ResetAngle()
    {
        angle = targetAngle = -90f;
        followMouse = false;
        Place(true);
    }
}
