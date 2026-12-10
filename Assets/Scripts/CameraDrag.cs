using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Pans the camera over the lawn while the right mouse button is held. The lawn follows the
/// cursor, so dragging right pulls the view left, dragging up pulls it back.
/// </summary>
public class CameraDrag : MonoBehaviour
{
    [Tooltip("Multiplier on the drag distance. 1 = the lawn stays glued to the cursor.")]
    [SerializeField] private float sensitivity = 1f;

    private Camera cam;
    private Vector2 lastPointer;
    private float screenHeightInWorldUnits = 1f;   // world units across the screen height, at lawn distance
    private Bounds panArea;
    private bool dragging;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        MeasureLawn();
    }

    private void MeasureLawn()
    {
        bool hasLawn = false;
        Bounds lawn = default;
        foreach (var patch in FindObjectsByType<GrassPatch>(FindObjectsSortMode.None))
        {
            foreach (var col in patch.GetComponentsInChildren<Collider>())
            {
                if (!hasLawn)
                {
                    lawn = col.bounds;
                    hasLawn = true;
                }
                else
                {
                    lawn.Encapsulate(col.bounds);
                }
            }
        }

        if (!hasLawn) lawn = new Bounds(transform.position + transform.forward * 100f, new Vector3(200f, 5f, 200f));

        // Room to pan: the lawn plus a lawn's worth of margin, and always the camera's own
        // starting position so a drag never snaps the view somewhere else.
        panArea = lawn;
        Vector3 lawnSize = lawn.size;
        panArea.Expand(new Vector3(lawnSize.x, 0f, lawnSize.z));
        panArea.Encapsulate(transform.position);

        // One screen pixel should cover the same distance as the lawn does at its own depth,
        // so a drag moves the view exactly with the cursor.
        float distance = Mathf.Max(1f, Vector3.Distance(transform.position, lawn.center));
        screenHeightInWorldUnits = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.rightButton.wasPressedThisFrame && !IsPointerOverUI())
        {
            dragging = true;
            lastPointer = mouse.position.ReadValue();
        }
        else if (mouse.rightButton.wasReleasedThisFrame)
        {
            dragging = false;
        }

        if (!dragging) return;

        Vector2 pointer = mouse.position.ReadValue();
        Vector2 delta = pointer - lastPointer;
        lastPointer = pointer;
        if (delta.sqrMagnitude <= 0f) return;

        Vector3 right = transform.right;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        forward.Normalize();

        float unitsPerPixel = screenHeightInWorldUnits / Mathf.Max(1, Screen.height) * sensitivity;
        Vector3 offset = (-right * delta.x - forward * delta.y) * unitsPerPixel;
        offset.y = 0f;

        Vector3 next = transform.position + offset;
        next.y = transform.position.y;
        next.x = Mathf.Clamp(next.x, panArea.min.x, panArea.max.x);
        next.z = Mathf.Clamp(next.z, panArea.min.z, panArea.max.z);
        transform.position = next;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
