using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Owns every garden ornament the player has bought: the translucent preview that follows the
/// cursor while one is being placed, dragging a placed ornament around the lawn, and selling it
/// back. Ornaments live on the same grid the grass does - each one covers a block of grass
/// squares, snaps to that block, and the grass under it is taken off the lawn until the ornament
/// is moved or sold. It also tells the mower when a click belongs to an ornament instead of grass.
/// </summary>
public class DecorationManager : MonoBehaviour
{
    [Tooltip("Camera the cursor is projected through. Falls back to the main camera.")]
    [SerializeField] private Camera cam;

    [Tooltip("Wallet that pays for ornaments and refunds them when sold or when a placement is cancelled.")]
    [SerializeField] private CoinWallet wallet;

    [Tooltip("Bottom bar that appears when a placed ornament is selected.")]
    [SerializeField] private DecorationPanel panel;

    [Tooltip("Label shown while an ornament is following the cursor.")]
    [SerializeField] private Text placementHint;

    [Tooltip("Layers an ornament can be picked from. Should be the Decoration layer.")]
    [SerializeField] private LayerMask pickMask = ~0;

    [Tooltip("Tint of the preview while it can be placed.")]
    [SerializeField] private Color validGhostColor = new Color(0.45f, 0.95f, 0.55f, 0.45f);

    [Tooltip("Tint of the preview while it cannot be placed.")]
    [SerializeField] private Color blockedGhostColor = new Color(0.95f, 0.32f, 0.28f, 0.45f);

    private static DecorationManager instance;

    /// <summary>Raised with every ornament that gets put on the lawn, so the quests can count them.</summary>
    public static event System.Action<Decoration> Placed;

    private readonly List<Renderer> ghostRenderers = new List<Renderer>();
    private Material ghostMaterial;
    private GameObject ghostPrefab;
    private GameObject ghost;
    private Vector2Int ghostCells = Vector2Int.one;
    private int placementPrice;

    private Decoration dragging;
    private Decoration selected;

    private Bounds lawnBounds;
    private float groundY;
    private bool hasLawn;

    // The grass grid. One cell per grass patch, so a cell is exactly one square of lawn.
    private bool hasGrid;
    private Vector2 gridOrigin;
    private Vector2 cellSize = Vector2.one;
    private int gridColumns;
    private int gridRows;

    private readonly Dictionary<Vector2Int, GrassPatch> patchAtCell = new Dictionary<Vector2Int, GrassPatch>();
    private readonly Dictionary<Vector2Int, Decoration> occupantAtCell = new Dictionary<Vector2Int, Decoration>();
    private readonly HashSet<Vector2Int> previewCells = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> releasedCells = new List<Vector2Int>();

    private bool previewActive;
    private Vector2Int previewAnchor;
    private Vector2Int previewSize;

    /// <summary>The placer in the open scene, so the shop can reach it without extra wiring.</summary>
    public static DecorationManager Instance => instance;

    /// <summary>True while an ornament is following the cursor.</summary>
    public bool IsPlacing => ghost != null;

    /// <summary>
    /// True when a left click belongs to an ornament rather than the lawn: one is being placed,
    /// one is being dragged, or the cursor is over a placed one. This is a query, not a state
    /// change, so it gives the same answer whatever order the scripts tick in.
    /// </summary>
    public static bool PointerOwnsClick
    {
        get
        {
            DecorationManager manager = instance;
            if (manager == null) return false;
            if (manager.ghost != null || manager.dragging != null) return true;

            Mouse mouse = Mouse.current;
            if (mouse == null || manager.cam == null) return false;
            if (IsPointerOverUI()) return false;
            return manager.Pick(mouse.position.ReadValue()) != null;
        }
    }

    private void Awake()
    {
        instance = this;
        if (cam == null) cam = Camera.main;

        MeasureLawn();
        MeasureGrassGrid();

        if (panel != null)
        {
            panel.SellClicked += SellSelected;
            panel.CloseClicked += ClearSelection;
            panel.Hide();
        }
        SetHintVisible(false);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (ghostMaterial != null) Destroy(ghostMaterial);
        if (ghost != null) Destroy(ghost);
        if (panel != null)
        {
            panel.SellClicked -= SellSelected;
            panel.CloseClicked -= ClearSelection;
        }
    }

    /// <summary>The lawn is the union of every grass patch, so the mower and the cursor stay on it.</summary>
    private void MeasureLawn()
    {
        hasLawn = false;
        foreach (GrassPatch patch in FindObjectsByType<GrassPatch>(FindObjectsSortMode.None))
        {
            foreach (Collider patchCollider in patch.GetComponentsInChildren<Collider>())
            {
                if (!hasLawn)
                {
                    lawnBounds = patchCollider.bounds;
                    hasLawn = true;
                }
                else
                {
                    lawnBounds.Encapsulate(patchCollider.bounds);
                }
            }
        }

        groundY = hasLawn ? lawnBounds.min.y : 0f;
    }

    /// <summary>
    /// Reads the square grid straight off the grass patches: the patch positions give the cell
    /// size and the grid's corner, so an ornament snaps to exactly the squares the player sees.
    /// </summary>
    private void MeasureGrassGrid()
    {
        hasGrid = false;
        patchAtCell.Clear();

        GrassPatch[] patches = FindObjectsByType<GrassPatch>(FindObjectsSortMode.None);
        if (patches.Length == 0) return;

        var columns = new List<float>();
        var rows = new List<float>();
        foreach (GrassPatch patch in patches)
        {
            AddDistinct(columns, patch.transform.position.x);
            AddDistinct(rows, patch.transform.position.z);
        }
        columns.Sort();
        rows.Sort();

        if (columns.Count < 2 || rows.Count < 2) return;

        gridOrigin = new Vector2(columns[0], rows[0]);
        cellSize = new Vector2(
            (columns[columns.Count - 1] - columns[0]) / (columns.Count - 1),
            (rows[rows.Count - 1] - rows[0]) / (rows.Count - 1));
        gridColumns = columns.Count;
        gridRows = rows.Count;
        hasGrid = cellSize.x > 0.01f && cellSize.y > 0.01f;
        if (!hasGrid) return;

        foreach (GrassPatch patch in patches)
        {
            Vector2Int cell = CellOf(patch.transform.position);
            if (!patchAtCell.ContainsKey(cell)) patchAtCell.Add(cell, patch);
        }
    }

    private static void AddDistinct(List<float> values, float value)
    {
        foreach (float existing in values)
        {
            if (Mathf.Abs(existing - value) < 0.05f) return;
        }
        values.Add(value);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return;

        if (ghost != null)
        {
            UpdatePlacement(mouse);
            return;
        }

        UpdateSelectionAndDrag(mouse);
    }

    // ---------------------------------------------------------------- placing

    /// <summary>
    /// Starts a placement. The price has already been taken by the shop; it is refunded if the
    /// player cancels, and it is remembered so a second purchase cannot stack two previews.
    /// </summary>
    public void BeginPlacement(GameObject prefab, int price, string displayName)
    {
        if (prefab == null) return;
        if (ghost != null) CancelPlacement();

        ghostPrefab = prefab;
        placementPrice = price;

        ghost = Instantiate(prefab, transform);
        ghost.name = "Placing " + displayName;

        // The preview must never be pickable or counted as an obstacle - including by its own
        // spacing check, which would otherwise always find the preview sitting on the spot.
        Decoration ghostDecoration = ghost.GetComponent<Decoration>();
        ghostCells = ghostDecoration != null ? ghostDecoration.Cells : Vector2Int.one;
        if (ghostDecoration != null) ghostDecoration.enabled = false;

        foreach (Collider ghostCollider in ghost.GetComponentsInChildren<Collider>(true))
        {
            ghostCollider.enabled = false;
        }

        ghostRenderers.Clear();
        ghost.GetComponentsInChildren(true, ghostRenderers);

        if (ghostMaterial == null) ghostMaterial = CreateGhostMaterial();
        foreach (Renderer ghostRenderer in ghostRenderers)
        {
            ghostRenderer.sharedMaterial = ghostMaterial;
        }

        Mouse mouse = Mouse.current;
        Vector2Int anchor = AnchorUnderCursor(
            CursorOnLawn(mouse != null ? mouse.position.ReadValue() : Vector2.zero), ghostCells);
        ghost.transform.position = CellCentre(anchor, ghostCells);
        SetPreview(anchor, ghostCells, true);
        SetHintVisible(true);
    }

    private void UpdatePlacement(Mouse mouse)
    {
        Vector2Int anchor = AnchorUnderCursor(CursorOnLawn(mouse.position.ReadValue()), ghostCells);

        // Ornaments move square by square: the preview jumps to the block of grass under the cursor.
        ghost.transform.position = CellCentre(anchor, ghostCells);
        SetPreview(anchor, ghostCells, true);

        bool allowed = IsFree(anchor, ghostCells, null);
        if (ghostMaterial != null) ghostMaterial.color = allowed ? validGhostColor : blockedGhostColor;

        bool cancelled = mouse.rightButton.wasPressedThisFrame ||
                         (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
        if (cancelled)
        {
            CancelPlacement();
            return;
        }

        if (!mouse.leftButton.wasPressedThisFrame || IsPointerOverUI()) return;
        if (!allowed) return;

        Place(anchor);
    }

    private void Place(Vector2Int anchor)
    {
        Vector2Int cells = ghostCells;
        GameObject prefab = ghostPrefab;
        ghostPrefab = null;
        ghostCells = Vector2Int.one;
        placementPrice = 0;

        if (ghost != null) Destroy(ghost);
        ghost = null;
        ghostRenderers.Clear();
        SetHintVisible(false);
        SetPreview(Vector2Int.zero, Vector2Int.one, false);

        GameObject placed = Instantiate(prefab, CellCentre(anchor, cells), Quaternion.identity, transform);
        placed.name = prefab.name;

        Decoration decoration = placed.GetComponent<Decoration>();
        if (decoration == null) return;

        // The ornament takes its grass squares out of the lawn for as long as it stands there.
        Occupy(decoration, anchor);
        Placed?.Invoke(decoration);
        Select(decoration);
    }

    private void CancelPlacement()
    {
        int refund = placementPrice;
        placementPrice = 0;
        ghostPrefab = null;
        ghostCells = Vector2Int.one;

        if (ghost != null) Destroy(ghost);
        ghost = null;
        ghostRenderers.Clear();
        SetHintVisible(false);
        SetPreview(Vector2Int.zero, Vector2Int.one, false);

        if (wallet != null && refund > 0) wallet.AddCoins(refund);
    }

    // ------------------------------------------------------- selecting, dragging

    private void UpdateSelectionAndDrag(Mouse mouse)
    {
        if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUI())
        {
            Decoration hit = Pick(mouse.position.ReadValue());
            if (hit != null) dragging = hit;
            else ClearSelection();
        }

        if (dragging == null) return;

        if (!mouse.leftButton.isPressed)
        {
            Decoration finished = dragging;
            dragging = null;
            Select(finished);
            return;
        }

        // An ornament only moves to a square block it actually fits in, so two can never be
        // dragged on top of each other - it simply stops at the last legal block.
        Vector2Int anchor = AnchorUnderCursor(CursorOnLawn(mouse.position.ReadValue()), dragging.Cells);
        if (anchor == dragging.GridAnchor) return;
        if (!IsFree(anchor, dragging.Cells, dragging)) return;

        Occupy(dragging, anchor);
    }

    private void Select(Decoration decoration)
    {
        selected = decoration;
        if (panel == null) return;

        if (decoration == null) panel.Hide();
        else panel.Show(decoration.DisplayName, decoration.SellValue);
    }

    private void ClearSelection()
    {
        Select(null);
    }

    /// <summary>Sells the selected ornament back for exactly what it cost.</summary>
    public void SellSelected()
    {
        Decoration target = selected;
        if (target == null) return;

        int refund = target.SellValue;
        Select(null);
        if (wallet != null) wallet.AddCoins(refund);

        Decoration.All.Remove(target);
        ReleaseGrid(target);
        Destroy(target.gameObject);
    }

    // ---------------------------------------------------------------- grass grid

    /// <summary>Hands an ornament's grass squares back to the lawn. Safe to call more than once.</summary>
    public void ReleaseGrid(Decoration decoration)
    {
        if (decoration == null) return;

        ReleaseCells(decoration);
        RefreshGrass();
    }

    /// <summary>Puts an ornament on a block of grass squares, taking that grass off the lawn.</summary>
    private void Occupy(Decoration decoration, Vector2Int anchor)
    {
        ReleaseCells(decoration);

        decoration.SetGridAnchor(anchor);
        decoration.transform.position = CellCentre(anchor, decoration.Cells);

        Vector2Int cells = decoration.Cells;
        for (int x = anchor.x; x < anchor.x + cells.x; x++)
        {
            for (int z = anchor.y; z < anchor.y + cells.y; z++)
            {
                occupantAtCell[new Vector2Int(x, z)] = decoration;
            }
        }

        RefreshGrass();
    }

    private void ReleaseCells(Decoration decoration)
    {
        if (occupantAtCell.Count == 0) return;

        releasedCells.Clear();
        foreach (KeyValuePair<Vector2Int, Decoration> entry in occupantAtCell)
        {
            if (entry.Value == decoration) releasedCells.Add(entry.Key);
        }

        foreach (Vector2Int cell in releasedCells) occupantAtCell.Remove(cell);
        releasedCells.Clear();
    }

    /// <summary>
    /// Shows the grass only where nothing covers it: every square under a placed ornament or
    /// under the preview is taken off the lawn, and comes back the moment it is free again.
    /// </summary>
    private void RefreshGrass()
    {
        foreach (KeyValuePair<Vector2Int, GrassPatch> entry in patchAtCell)
        {
            GrassPatch patch = entry.Value;
            if (patch == null) continue;

            bool hidden = occupantAtCell.ContainsKey(entry.Key) || previewCells.Contains(entry.Key);
            if (patch.gameObject.activeSelf == hidden) patch.gameObject.SetActive(!hidden);
        }
    }

    private void SetPreview(Vector2Int anchor, Vector2Int size, bool active)
    {
        if (previewActive == active && previewAnchor == anchor && previewSize == size) return;

        previewActive = active;
        previewAnchor = anchor;
        previewSize = size;

        previewCells.Clear();
        if (active)
        {
            for (int x = anchor.x; x < anchor.x + size.x; x++)
            {
                for (int z = anchor.y; z < anchor.y + size.y; z++)
                {
                    previewCells.Add(new Vector2Int(x, z));
                }
            }
        }

        RefreshGrass();
    }

    private bool IsFree(Vector2Int anchor, Vector2Int size, Decoration ignore)
    {
        if (!hasGrid) return true;
        if (anchor.x < 0 || anchor.y < 0) return false;
        if (anchor.x + size.x > gridColumns || anchor.y + size.y > gridRows) return false;

        for (int x = anchor.x; x < anchor.x + size.x; x++)
        {
            for (int z = anchor.y; z < anchor.y + size.y; z++)
            {
                if (!occupantAtCell.TryGetValue(new Vector2Int(x, z), out Decoration other)) continue;
                if (other != null && other != ignore) return false;
            }
        }
        return true;
    }

    private Vector2Int CellOf(Vector3 worldPosition)
    {
        if (!hasGrid) return Vector2Int.zero;

        return new Vector2Int(
            Mathf.RoundToInt((worldPosition.x - gridOrigin.x) / cellSize.x),
            Mathf.RoundToInt((worldPosition.z - gridOrigin.y) / cellSize.y));
    }

    /// <summary>
    /// The block of grass squares an ornament of this size would cover with the cursor where it
    /// is, kept inside the lawn so an ornament can never hang off the edge.
    /// </summary>
    private Vector2Int AnchorUnderCursor(Vector3 point, Vector2Int size)
    {
        if (!hasGrid) return Vector2Int.zero;

        float column = (point.x - gridOrigin.x) / cellSize.x - (size.x - 1) * 0.5f;
        float row = (point.z - gridOrigin.y) / cellSize.y - (size.y - 1) * 0.5f;

        return new Vector2Int(
            Mathf.Clamp(Mathf.RoundToInt(column), 0, Mathf.Max(0, gridColumns - size.x)),
            Mathf.Clamp(Mathf.RoundToInt(row), 0, Mathf.Max(0, gridRows - size.y)));
    }

    /// <summary>Middle of the block of squares, which is where the ornament sits.</summary>
    private Vector3 CellCentre(Vector2Int anchor, Vector2Int size)
    {
        if (!hasGrid) return new Vector3(0f, groundY, 0f);

        float x = gridOrigin.x + (anchor.x + (size.x - 1) * 0.5f) * cellSize.x;
        float z = gridOrigin.y + (anchor.y + (size.y - 1) * 0.5f) * cellSize.y;
        return new Vector3(x, groundY, z);
    }

    // ---------------------------------------------------------------- geometry

    private Vector3 CursorOnLawn(Vector2 screenPosition)
    {
        var lawnPlane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
        Ray ray = cam.ScreenPointToRay(screenPosition);
        Vector3 point = lawnPlane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : Vector3.zero;

        if (hasLawn)
        {
            point.x = Mathf.Clamp(point.x, lawnBounds.min.x, lawnBounds.max.x);
            point.z = Mathf.Clamp(point.z, lawnBounds.min.z, lawnBounds.max.z);
        }
        point.y = groundY;
        return point;
    }

    private Decoration Pick(Vector2 screenPosition)
    {
        if (cam == null) return null;

        Ray ray = cam.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 2000f, pickMask, QueryTriggerInteraction.Collide))
        {
            return null;
        }
        return hit.collider.GetComponentInParent<Decoration>();
    }

    private void SetHintVisible(bool visible)
    {
        if (placementHint != null) placementHint.gameObject.SetActive(visible);
    }

    /// <summary>A single translucent material so the preview clearly reads as "not placed yet".</summary>
    private static Material CreateGhostMaterial()
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");

        var material = new Material(shader) { name = "Ornament Ghost" };
        material.color = new Color(0.45f, 0.95f, 0.55f, 0.45f);

        if (material.HasProperty("_Mode"))
        {
            material.SetFloat("_Mode", 3f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
        }

        return material;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
