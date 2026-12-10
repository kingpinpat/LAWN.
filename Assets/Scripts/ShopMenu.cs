using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The shop window: builds one row per catalogue entry, keeps the Buy buttons in step with the
/// wallet, and hands a bought ornament to the placer to be put down on the lawn.
/// Lives on an always-active root so the bottom-right Shop button can call into it.
/// </summary>
public class ShopMenu : MonoBehaviour
{
    [Tooltip("Full-screen overlay holding the shop window. Hidden means the shop is closed.")]
    [SerializeField] private GameObject window;

    [Tooltip("Container the item rows are laid out in. Needs a VerticalLayoutGroup.")]
    [SerializeField] private RectTransform rowParent;

    [Tooltip("Wallet the prices are paid from.")]
    [SerializeField] private CoinWallet wallet;

    [Tooltip("Puts a bought ornament on the lawn.")]
    [SerializeField] private DecorationManager placer;

    [Header("Catalogue")]
    [SerializeField] private List<ShopEntry> entries = new List<ShopEntry>();

    [Header("Row style")]
    [SerializeField] private Font rowFont;
    [SerializeField] private Sprite rowSprite;
    [SerializeField] private float rowHeight = 46f;
    [SerializeField] private int nameFontSize = 18;
    [SerializeField] private int priceFontSize = 16;
    [SerializeField] private int buyFontSize = 15;
    [SerializeField] private Color nameColor = Color.white;
    [SerializeField] private Color rowColor = new Color(1f, 1f, 1f, 0.06f);
    [SerializeField] private Color affordableColor = new Color(0.98f, 0.85f, 0.42f, 1f);
    [SerializeField] private Color tooCostlyColor = new Color(0.78f, 0.42f, 0.38f, 1f);
    [SerializeField] private Color buyColor = new Color(0.24f, 0.52f, 0.30f, 1f);

    private readonly List<Button> buyButtons = new List<Button>();
    private readonly List<Text> buyLabels = new List<Text>();
    private readonly List<Text> priceLabels = new List<Text>();
    private readonly List<int> rowPrices = new List<int>();
    private bool rowsBuilt;

    public bool IsOpen => window != null && window.activeSelf;

    private void Awake()
    {
        BuildRows();
    }

    private void OnEnable()
    {
        if (wallet != null) wallet.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (wallet != null) wallet.Changed -= Refresh;
    }

    /// <summary>Called by the Shop button in the bottom-right corner.</summary>
    public void Toggle()
    {
        SetOpen(!IsOpen);
    }

    public void Open()
    {
        SetOpen(true);
    }

    /// <summary>Called by the shop's X button and by clicking outside the shop window.</summary>
    public void Close()
    {
        SetOpen(false);
    }

    /// <summary>Buys the entry at this catalogue index and starts placing it.</summary>
    public void Buy(int index)
    {
        if (index < 0 || index >= entries.Count) return;

        ShopEntry entry = entries[index];
        if (entry == null || entry.prefab == null) return;
        if (wallet == null || placer == null) return;
        if (!wallet.TrySpend(entry.price)) return;

        Close();
        placer.BeginPlacement(entry.prefab, entry.price, entry.displayName);
    }

    private void SetOpen(bool open)
    {
        if (window == null) return;
        window.SetActive(open);
        if (open) Refresh();
    }

    // ------------------------------------------------------------------- rows

    private void BuildRows()
    {
        if (rowsBuilt || rowParent == null) return;
        rowsBuilt = true;

        for (int i = 0; i < entries.Count; i++)
        {
            ShopEntry entry = entries[i];
            if (entry == null || entry.prefab == null) continue;
            CreateRow(entry, i);
        }
    }

    private void CreateRow(ShopEntry entry, int index)
    {
        var rowObject = new GameObject("Item " + entry.displayName,
            typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        rowObject.layer = rowParent.gameObject.layer;

        var row = (RectTransform)rowObject.transform;
        row.SetParent(rowParent, false);

        LayoutElement layout = rowObject.GetComponent<LayoutElement>();
        layout.preferredHeight = rowHeight;
        layout.minHeight = rowHeight;
        layout.flexibleHeight = 0f;

        Image background = rowObject.GetComponent<Image>();
        background.sprite = rowSprite;
        background.type = Image.Type.Sliced;
        background.color = rowColor;
        background.raycastTarget = false;

        Text nameLabel = CreateText(row, "Name", entry.displayName, nameFontSize,
            TextAnchor.MiddleLeft, nameColor);
        RectTransform nameRect = nameLabel.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(0f, 1f);
        nameRect.offsetMin = new Vector2(14f, 0f);
        nameRect.offsetMax = new Vector2(250f, 0f);

        Text priceLabel = CreateText(row, "Price", entry.price.ToString("N0") + " coins",
            priceFontSize, TextAnchor.MiddleRight, affordableColor);
        RectTransform priceRect = priceLabel.rectTransform;
        priceRect.anchorMin = new Vector2(1f, 0f);
        priceRect.anchorMax = new Vector2(1f, 1f);
        priceRect.offsetMin = new Vector2(-250f, 0f);
        priceRect.offsetMax = new Vector2(-126f, 0f);

        Button buy = CreateButton(row, "Buy", "Buy", buyFontSize, new Vector2(110f, 34f));
        var buyRect = (RectTransform)buy.transform;
        buyRect.anchorMin = new Vector2(1f, 0.5f);
        buyRect.anchorMax = new Vector2(1f, 0.5f);
        buyRect.pivot = new Vector2(1f, 0.5f);
        buyRect.anchoredPosition = new Vector2(-8f, 0f);

        int catalogueIndex = index;
        buy.onClick.AddListener(() => Buy(catalogueIndex));

        buyButtons.Add(buy);
        buyLabels.Add(buy.GetComponentInChildren<Text>());
        priceLabels.Add(priceLabel);
        rowPrices.Add(entry.price);
    }

    private void Refresh()
    {
        int coins = wallet != null ? wallet.Coins : 0;

        for (int i = 0; i < buyButtons.Count; i++)
        {
            int price = rowPrices[i];
            bool affordable = coins >= price;

            buyButtons[i].interactable = affordable;
            priceLabels[i].color = affordable ? affordableColor : tooCostlyColor;

            buyLabels[i].text = affordable
                ? "Buy"
                : (price - coins).ToString("N0") + " left";
            buyLabels[i].fontSize = affordable ? buyFontSize : Mathf.Max(11, buyFontSize - 3);
        }
    }

    // ---------------------------------------------------------------- widgets

    private Text CreateText(Transform parent, string name, string content, int fontSize,
        TextAnchor anchor, Color color)
    {
        var textObject = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.layer = parent.gameObject.layer;

        var rect = (RectTransform)textObject.transform;
        rect.SetParent(parent, false);

        Text text = textObject.GetComponent<Text>();
        text.font = ResolveFont();
        text.fontSize = fontSize;
        text.alignment = anchor;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 size)
    {
        var buttonObject = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.layer = parent.gameObject.layer;

        var rect = (RectTransform)buttonObject.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = rowSprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.normalColor = buyColor;
        colors.highlightedColor = Color.Lerp(buyColor, Color.white, 0.18f);
        colors.pressedColor = Color.Lerp(buyColor, Color.black, 0.2f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.32f, 0.33f, 0.34f, 0.75f);
        button.colors = colors;

        Text text = CreateText(rect, "Label", label, fontSize, TextAnchor.MiddleCenter, Color.white);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        return button;
    }

    private Font ResolveFont()
    {
        if (rowFont == null) rowFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return rowFont;
    }
}
