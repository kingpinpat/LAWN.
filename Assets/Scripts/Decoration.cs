using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a garden ornament the player owns. It carries what the ornament is called, what it
/// cost and how many grass squares it covers, which is everything the shop, the placer and the
/// sell bar need to talk about.
/// Every live instance registers itself so spacing checks do not have to search the scene.
/// </summary>
[DisallowMultipleComponent]
public class Decoration : MonoBehaviour
{
    /// <summary>Every ornament currently in the scene. Destroyed entries are skipped by the readers.</summary>
    public static readonly List<Decoration> All = new List<Decoration>();

    [Tooltip("Name shown under the ornament when it is selected.")]
    [SerializeField] private string displayName = "Ornament";

    [Tooltip("Coins it costs in the shop. Selling it back refunds the same amount.")]
    [SerializeField] private int price;

    [Tooltip("How many grass squares the ornament covers, X by Z. The fountain takes 2 by 2.")]
    [SerializeField] private Vector2Int cells = Vector2Int.one;

    private Vector2Int gridAnchor;
    private Collider body;

    public string DisplayName => displayName;

    public int Price => price;

    public int SellValue => price;

    /// <summary>How many grass squares, X by Z, the ornament sits on once it is placed.</summary>
    public Vector2Int Cells => cells;

    /// <summary>The grass square the footprint's corner currently sits on.</summary>
    public Vector2Int GridAnchor => gridAnchor;

    /// <summary>World-space box the ornament occupies, used for picking it up again.</summary>
    public Bounds WorldBounds
    {
        get
        {
            Collider collider = Body;
            if (collider != null) return collider.bounds;

            bool hasBounds = false;
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            return bounds;
        }
    }

    private Collider Body
    {
        get
        {
            if (body == null) body = GetComponent<Collider>();
            if (body != null) return body;
            return GetComponentInChildren<Collider>();
        }
    }

    /// <summary>Fills in the name and the price. Called by the prefab builder.</summary>
    public void Configure(string newDisplayName, int newPrice)
    {
        displayName = newDisplayName;
        price = newPrice;
    }

    /// <summary>Sets how many grass squares, X by Z, the ornament covers.</summary>
    public void SetFootprint(Vector2Int size)
    {
        cells = new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
    }

    /// <summary>Records which grass square of the grid the footprint starts on.</summary>
    public void SetGridAnchor(Vector2Int anchor)
    {
        gridAnchor = anchor;
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);

        // Sold, moved off the lawn or destroyed: hand its grass squares back.
        DecorationManager manager = DecorationManager.Instance;
        if (manager != null) manager.ReleaseGrid(this);
    }
}
