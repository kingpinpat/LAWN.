using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The bar at the bottom of the screen that appears once a placed ornament is selected. It shows
/// what the ornament is and offers to sell it back for what it cost.
/// </summary>
public class DecorationPanel : MonoBehaviour
{
    [Tooltip("The bar that is shown and hidden. A child of this object so this script keeps running.")]
    [SerializeField] private GameObject root;

    [SerializeField] private Text nameText;
    [SerializeField] private Button sellButton;
    [SerializeField] private Text sellText;
    [SerializeField] private Button closeButton;

    /// <summary>Raised when the player presses Sell.</summary>
    public event System.Action SellClicked;

    /// <summary>Raised when the player dismisses the bar.</summary>
    public event System.Action CloseClicked;

    private void Awake()
    {
        if (sellButton != null) sellButton.onClick.AddListener(() => SellClicked?.Invoke());
        if (closeButton != null) closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
        Hide();
    }

    public void Show(string displayName, int sellValue)
    {
        if (root != null) root.SetActive(true);
        if (nameText != null) nameText.text = displayName;
        if (sellText != null) sellText.text = "Sell  " + sellValue.ToString("N0");
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
    }
}
