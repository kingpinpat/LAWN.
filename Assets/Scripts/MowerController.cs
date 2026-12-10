using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Drives the mower with the mouse. While the left mouse button is held the mower is visible,
/// sits under the cursor and follows it across the lawn, mowing every grass patch its deck
/// overlaps. Releasing the button hides it again.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class MowerController : MonoBehaviour
{
    [Tooltip("Layers the mower deck mows. Use Everything unless grass lives on its own layer.")]
    [SerializeField] private LayerMask mowMask = ~0;

    private Camera cam;
    private BoxCollider deck;
    private Renderer[] mowerRenderers;
    private readonly Collider[] overlaps = new Collider[128];

    private float groundY;
    private float seatOffset;           // pivot height above the mower's own lowest point
    private Bounds lawnBounds;
    private bool dragging;

    // Starts true so the Awake() call that hides the mower actually disables its renderers
    // instead of being skipped as "already hidden".
    private bool mowerVisible = true;

    private void Awake()
    {
        cam = Camera.main;
        deck = GetComponent<BoxCollider>();
        mowerRenderers = GetComponentsInChildren<Renderer>(true);
        MeasureLawnAndSeat();

        // The mower only exists on screen while the player is holding the button.
        SetMowerVisible(false);
    }

    private void SetMowerVisible(bool visible)
    {
        if (mowerVisible == visible) return;
        mowerVisible = visible;

        foreach (Renderer mowerRenderer in mowerRenderers)
        {
            if (mowerRenderer != null) mowerRenderer.enabled = visible;
        }
    }

    private void MeasureLawnAndSeat()
    {
        // How far the pivot sits above the wheels, so the mower can be planted on the grass.
        seatOffset = 0f;
        bool hasWheels = false;
        foreach (var col in GetComponentsInChildren<Collider>())
        {
            if (col == deck) continue;
            float offset = transform.position.y - col.bounds.min.y;
            if (!hasWheels || offset > seatOffset)
            {
                seatOffset = offset;
                hasWheels = true;
            }
        }
        if (!hasWheels) seatOffset = transform.position.y - deck.bounds.min.y;

        // The lawn is the union of every patch, so the mower always has grass under it.
        bool hasLawn = false;
        foreach (var patch in FindObjectsByType<GrassPatch>(FindObjectsSortMode.None))
        {
            foreach (var col in patch.GetComponentsInChildren<Collider>())
            {
                if (!hasLawn)
                {
                    lawnBounds = col.bounds;
                    hasLawn = true;
                }
                else
                {
                    lawnBounds.Encapsulate(col.bounds);
                }
            }
        }

        groundY = hasLawn ? lawnBounds.min.y : transform.position.y - seatOffset;
        if (!hasLawn) lawnBounds = new Bounds(transform.position, new Vector3(100f, 1f, 100f));
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return;

        // The click belongs to the mower only when no ornament is being placed, dragged or
        // pointed at, otherwise the lawn would be mowed out from under an ornament.
        if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUI() && !DecorationManager.PointerOwnsClick)
        {
            dragging = true;
        }
        else if (!mouse.leftButton.isPressed)
        {
            // Also poll the button, so the mower still disappears if a release transition is
            // ever missed (a press and release landing in the same frame, input focus loss ...).
            dragging = false;
        }

        // The mower is only on screen while the button is held.
        SetMowerVisible(dragging);

        if (!dragging) return;

        transform.position = CursorOnLawn(mouse.position.ReadValue());
        MowOverlappingGrass();
    }

    private Vector3 CursorOnLawn(Vector2 screenPosition)
    {
        var lawnPlane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
        Ray ray = cam.ScreenPointToRay(screenPosition);
        Vector3 point = lawnPlane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : transform.position;

        point.x = Mathf.Clamp(point.x, lawnBounds.min.x, lawnBounds.max.x);
        point.z = Mathf.Clamp(point.z, lawnBounds.min.z, lawnBounds.max.z);
        point.y = groundY + seatOffset;
        return point;
    }

    private void MowOverlappingGrass()
    {
        Vector3 centre = transform.TransformPoint(deck.center);
        Vector3 halfExtents = Vector3.Scale(deck.size, transform.lossyScale) * 0.5f;
        int count = Physics.OverlapBoxNonAlloc(centre, halfExtents, overlaps, transform.rotation,
            mowMask, QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
        {
            GrassPatch patch = overlaps[i].GetComponentInParent<GrassPatch>();
            if (patch != null) patch.Mow();
        }
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
