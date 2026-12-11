using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    private Camera cam;

    private InputAction moveAction;
    private Vector2 moveValue;

    [SerializeField] private float moveSpeed;
    private float panMultiplier;

    private InputAction zoomAction;
    private Vector2 zoomValue;

    [SerializeField] private float zoomSpeed;
    [SerializeField] private float zoomModifier;
    public static CameraController instance { get; private set; }

    void Awake()
    {
        instance = this;
        cam = Camera.main;
    }
    private void Start()
    {
        panMultiplier = PlayerPreferences.Read().CameraSpeed;
        moveAction = InputSystem.actions.FindAction("Move");
        zoomAction = InputSystem.actions.FindAction("Zoom");

    }

    public void MoveByKB()
    {
        moveValue = moveAction.ReadValue<Vector2>();
        Vector3 dir = new Vector3(moveValue.x,moveValue.y , 0f);

        transform.position += dir * (moveSpeed * panMultiplier) * Time.deltaTime;

    }

    public void ZoomInOut()
    {
        zoomValue = zoomAction.ReadValue<Vector2>();
        zoomModifier = zoomValue.y * 0.05f;

        if (Keyboard.current?.zKey.isPressed == true) zoomModifier = -0.005f;
        if (Keyboard.current?.xKey.isPressed == true) zoomModifier = 0.005f;

        cam.orthographicSize += zoomModifier * zoomSpeed;
        cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, 4f, 10f);


    }

    private void Update()
    {
        if (GameManager.instance != null && GameManager.instance.MapInputBlocked) return;
        MoveByKB();
        ZoomInOut();
    }

    public void MoveCamera(Vector3 pos)
    {
        transform.position = new Vector3(pos.x, pos.y, -10f);
    }
}
