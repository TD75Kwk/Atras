using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 欧州マップ用のカメラ操作。
// 左ドラッグ / WASD・矢印キー: パン (地図を掴んで動かす)
// ホイール: ズーム
// 右ドラッグ / Q・E: 回転 (ヨー)
// 中ドラッグ上下: 傾き (ピッチ) 25〜80度
// Main Camera に付けるだけで動く。初期位置は欧州全体が見える高さ。
public class MapCameraController : MonoBehaviour
{
    [Header("初期状態")]
    public Vector3 startTarget = new Vector3(0f, 0f, 0f);
    public float startDistance = 380f;
    public float startPitch = 55f;   // 度
    public float startYaw = 0f;      // 度 (0 = 南から北を見る)

    [Header("制限")]
    public float minDistance = 25f;
    public float maxDistance = 700f;
    public float minPitch = 25f;
    public float maxPitch = 80f;
    // マップ範囲 (x ±223.8, z -227.5〜209.3) に少し余裕を持たせた移動範囲
    public Vector2 targetMin = new Vector2(-260f, -260f);
    public Vector2 targetMax = new Vector2(260f, 250f);

    [Header("感度")]
    public float panSpeed = 1.0f;       // ドラッグ量に対する倍率
    public float keyPanSpeed = 0.6f;    // 距離に対する毎秒の移動割合
    public float zoomSpeed = 0.12f;     // ホイール1段あたりの距離変化率
    public float rotateSpeed = 0.25f;   // ドラッグ1pxあたりの角度
    public float smooth = 8f;           // 補間の速さ (大きいほど機敏)

    Vector3 target;
    float distance;
    float pitch;
    float yaw;

    Vector3 smoothTarget;
    float smoothDistance;
    float smoothPitch;
    float smoothYaw;

    void Start()
    {
        target = startTarget;
        distance = startDistance;
        pitch = startPitch;
        yaw = startYaw;
        smoothTarget = target;
        smoothDistance = distance;
        smoothPitch = pitch;
        smoothYaw = yaw;
        ApplyTransform(1f);
    }

    void Update()
    {
        HandleInput();

        float t = 1f - Mathf.Exp(-smooth * Time.deltaTime);
        smoothTarget = Vector3.Lerp(smoothTarget, target, t);
        smoothDistance = Mathf.Lerp(smoothDistance, distance, t);
        smoothPitch = Mathf.Lerp(smoothPitch, pitch, t);
        smoothYaw = Mathf.LerpAngle(smoothYaw, yaw, t);
        ApplyTransform(t);
    }

    void ApplyTransform(float _)
    {
        Quaternion rot = Quaternion.Euler(smoothPitch, smoothYaw, 0f);
        Vector3 offset = rot * new Vector3(0f, 0f, -smoothDistance);
        transform.position = smoothTarget + offset;
        transform.rotation = rot;
    }

    void HandleInput()
    {
        Vector2 dragDelta = Vector2.zero;
        bool leftHeld = false, rightHeld = false, middleHeld = false;
        float scroll = 0f;
        Vector2 keyMove = Vector2.zero;
        float keyRotate = 0f;

#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse != null)
        {
            leftHeld = mouse.leftButton.isPressed;
            rightHeld = mouse.rightButton.isPressed;
            middleHeld = mouse.middleButton.isPressed;
            dragDelta = mouse.delta.ReadValue();
            scroll = mouse.scroll.ReadValue().y;
        }
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keyMove.x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyMove.x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keyMove.y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keyMove.y += 1f;
            if (kb.qKey.isPressed) keyRotate -= 1f;
            if (kb.eKey.isPressed) keyRotate += 1f;
        }
#else
        leftHeld = Input.GetMouseButton(0);
        rightHeld = Input.GetMouseButton(1);
        middleHeld = Input.GetMouseButton(2);
        dragDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
        scroll = Input.mouseScrollDelta.y * 120f;
        keyMove = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (Input.GetKey(KeyCode.Q)) keyRotate -= 1f;
        if (Input.GetKey(KeyCode.E)) keyRotate += 1f;
#endif

        // ズーム (ホイール上 = 近づく)
        if (Mathf.Abs(scroll) > 0.01f)
        {
            float steps = Mathf.Sign(scroll);
            distance *= 1f - steps * zoomSpeed;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }

        // パン: 画面のドラッグ方向に地図が付いてくる向き
        if (leftHeld && dragDelta.sqrMagnitude > 0f)
        {
            float scale = distance * 0.0016f * panSpeed;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            target -= right * dragDelta.x * scale;
            target -= forward * dragDelta.y * scale;
        }

        // キーパン: カメラの向き基準で移動
        if (keyMove.sqrMagnitude > 0f)
        {
            float speed = distance * keyPanSpeed * Time.deltaTime;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            target += (right * keyMove.x + forward * keyMove.y) * speed;
        }

        // 回転と傾き
        if (rightHeld)
            yaw += dragDelta.x * rotateSpeed;
        if (middleHeld)
            pitch = Mathf.Clamp(pitch - dragDelta.y * rotateSpeed, minPitch, maxPitch);
        if (keyRotate != 0f)
            yaw += keyRotate * 60f * Time.deltaTime;

        target.x = Mathf.Clamp(target.x, targetMin.x, targetMax.x);
        target.z = Mathf.Clamp(target.z, targetMin.y, targetMax.y);
        target.y = 0f;
    }
}
