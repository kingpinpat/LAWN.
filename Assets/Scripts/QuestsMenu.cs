using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The window behind the Quests / Achievements button in the bottom-left corner. It has one tab
/// per list, and every row reads its progress live out of the garden: squares mowed, ornaments
/// bought, coins spent, coins in the wallet and what is standing on the lawn right now.
/// Lives on an always-active root so the button can reach it, and builds its own rows.
/// </summary>
public class QuestsMenu : MonoBehaviour
{
    /// <summary>Where a goal gets its progress from.</summary>
    private enum Track
    {
        Mowed,
        Placed,
        Spent,
        Coins,
        Types,
        OnLawn
    }

    private struct Goal
    {
        public readonly string Name;
        public readonly Track Track;
        public readonly int Target;

        public Goal(string name, Track track, int target)
        {
            Name = name;
            Track = track;
            Target = target;
        }
    }

    private static readonly Goal[] Quests =
    {
        new Goal("Mow 10 squares of grass", Track.Mowed, 10),
        new Goal("Mow 50 squares of grass", Track.Mowed, 50),
        new Goal("Buy your first ornament", Track.Placed, 1),
        new Goal("Place 3 ornaments on the lawn", Track.Placed, 3),
        new Goal("Save up 5,000 coins", Track.Coins, 5000)
    };

    private static readonly Goal[] Achievements =
    {
        new Goal("First cut", Track.Mowed, 1),
        new Goal("Lawn veteran", Track.Mowed, 100),
        new Goal("Collector - one of every ornament", Track.Types, 5),
        new Goal("Full garden - 5 ornaments at once", Track.OnLawn, 5),
        new Goal("Big spender", Track.Spent, 15000)
    };

    [Tooltip("Full-screen overlay holding the window. Hidden means the menu is closed.")]
    [SerializeField] private GameObject window;

    [Tooltip("Which list the menu opens on the first tab for.")]
    [SerializeField] private Button questsTabButton;

    [SerializeField] private Button achievementsTabButton;
    [SerializeField] private Image questsTabImage;
    [SerializeField] private Image achievementsTabImage;

    [Tooltip("Container the quest rows are laid out in. Needs a VerticalLayoutGroup.")]
    [SerializeField] private RectTransform questsList;

    [Tooltip("Container the achievement rows are laid out in. Needs a VerticalLayoutGroup.")]
    [SerializeField] private RectTransform achievementsList;

    [Tooltip("Wallet the coin goals are read from. Found automatically when left empty.")]
    [SerializeField] private CoinWallet wallet;

    [Header("Row style")]
    [SerializeField] private Font rowFont;
    [SerializeField] private Sprite rowSprite;
    [SerializeField] private float rowHeight = 40f;
    [SerializeField] private int nameFontSize = 17;
    [SerializeField] private int progressFontSize = 15;
    [SerializeField] private Color rowColor = new Color(1f, 1f, 1f, 0.06f);
    [SerializeField] private Color doneRowColor = new Color(0.45f, 0.9f, 0.55f, 0.18f);
    [SerializeField] private Color nameColor = Color.white;
    [SerializeField] private Color progressColor = new Color(0.98f, 0.85f, 0.42f, 1f);
    [SerializeField] private Color doneColor = new Color(0.45f, 0.9f, 0.55f, 1f);
    [SerializeField] private Color activeTabColor = new Color(0.24f, 0.52f, 0.30f, 1f);
    [SerializeField] private Color idleTabColor = new Color(0.19f, 0.21f, 0.24f, 1f);

    private class Row
    {
        public Text Name;
        public Text Value;
        public Image Background;
    }

    private readonly List<Row> questRows = new List<Row>();
    private readonly List<Row> achievementRows = new List<Row>();

    private int squaresMowed;
    private int ornamentsPlaced;
    private int coinsSpent;
    private int openTab;

    public bool IsOpen => window != null && window.activeSelf;

    private void Awake()
    {
        if (wallet == null) wallet = FindFirstObjectByType<CoinWallet>();

        BuildRows(questsList, Quests, questRows);
        BuildRows(achievementsList, Achievements, achievementRows);

        if (questsTabButton != null) questsTabButton.onClick.AddListener(ShowQuests);
        if (achievementsTabButton != null) achievementsTabButton.onClick.AddListener(ShowAchievements);

        if (window != null) window.SetActive(false);
        SetTab(0);
    }

    private void OnEnable()
    {
        // Counted from the start of the session, not just while the window is open.
        GrassPatch.Mowed += OnPatchMowed;
        DecorationManager.Placed += OnOrnamentPlaced;
    }

    private void OnDisable()
    {
        GrassPatch.Mowed -= OnPatchMowed;
        DecorationManager.Placed -= OnOrnamentPlaced;
    }

    private void OnPatchMowed(GrassPatch patch, GrassGrowth cutStage)
    {
        squaresMowed++;
    }

    private void OnOrnamentPlaced(Decoration decoration)
    {
        ornamentsPlaced++;
        if (decoration != null) coinsSpent += decoration.Price;
    }

    // ------------------------------------------------------------------ window

    /// <summary>Called by the Quests / Achievements button in the bottom-left corner.</summary>
    public void Toggle()
    {
        SetOpen(!IsOpen);
    }

    public void Open()
    {
        SetOpen(true);
    }

    /// <summary>Called by the window's X and by clicking outside it.</summary>
    public void Close()
    {
        SetOpen(false);
    }

    public void ShowQuests()
    {
        SetTab(0);
    }

    public void ShowAchievements()
    {
        SetTab(1);
    }

    private void SetOpen(bool open)
    {
        if (window == null) return;

        window.SetActive(open);
        if (open) Refresh();
    }

    private void SetTab(int index)
    {
        openTab = index == 1 ? 1 : 0;

        if (questsList != null) questsList.gameObject.SetActive(openTab == 0);
        if (achievementsList != null) achievementsList.gameObject.SetActive(openTab == 1);
        if (questsTabImage != null) questsTabImage.color = openTab == 0 ? activeTabColor : idleTabColor;
        if (achievementsTabImage != null) achievementsTabImage.color = openTab == 1 ? activeTabColor : idleTabColor;

        Refresh();
    }

    // ------------------------------------------------------------------- rows

    private void BuildRows(RectTransform parent, Goal[] goals, List<Row> rows)
    {
        if (parent == null) return;

        rows.Clear();
        for (int i = 0; i < goals.Length; i++)
        {
            var rowObject = new GameObject("Goal " + goals[i].Name,
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rowObject.layer = parent.gameObject.layer;

            var rowRect = (RectTransform)rowObject.transform;
            rowRect.SetParent(parent, false);

            LayoutElement layout = rowObject.GetComponent<LayoutElement>();
            layout.preferredHeight = rowHeight;
            layout.minHeight = rowHeight;
            layout.flexibleHeight = 0f;

            Image background = rowObject.GetComponent<Image>();
            background.sprite = rowSprite;
            background.type = Image.Type.Sliced;
            background.color = rowColor;
            background.raycastTarget = false;

            Text name = CreateText(rowRect, "Name", goals[i].Name, nameFontSize,
                TextAnchor.MiddleLeft, nameColor);
            RectTransform nameRect = name.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.offsetMin = new Vector2(14f, 0f);
            nameRect.offsetMax = new Vector2(-170f, 0f);

            Text value = CreateText(rowRect, "Progress", "", progressFontSize,
                TextAnchor.MiddleRight, progressColor);
            RectTransform valueRect = value.rectTransform;
            valueRect.anchorMin = new Vector2(1f, 0f);
            valueRect.anchorMax = new Vector2(1f, 1f);
            valueRect.offsetMin = new Vector2(-160f, 0f);
            valueRect.offsetMax = new Vector2(-14f, 0f);

            rows.Add(new Row { Name = name, Value = value, Background = background });
        }
    }

    private void Refresh()
    {
        RefreshList(questRows, Quests);
        RefreshList(achievementRows, Achievements);
    }

    private void RefreshList(List<Row> rows, Goal[] goals)
    {
        for (int i = 0; i < rows.Count && i < goals.Length; i++)
        {
            Goal goal = goals[i];
            int value = ValueOf(goal.Track);
            bool done = value >= goal.Target;

            rows[i].Value.text = done
                ? "Done"
                : value.ToString("N0") + " / " + goal.Target.ToString("N0");
            rows[i].Value.color = done ? doneColor : progressColor;
            rows[i].Background.color = done ? doneRowColor : rowColor;
        }
    }

    private int ValueOf(Track track)
    {
        switch (track)
        {
            case Track.Mowed: return squaresMowed;
            case Track.Placed: return ornamentsPlaced;
            case Track.Spent: return coinsSpent;
            case Track.Coins: return wallet != null ? wallet.Coins : 0;
            case Track.Types: return DistinctOrnamentTypes();
            case Track.OnLawn: return OrnamentsOnLawn();
        }
        return 0;
    }

    private static int OrnamentsOnLawn()
    {
        int count = 0;
        foreach (Decoration decoration in Decoration.All)
        {
            if (decoration != null) count++;
        }
        return count;
    }

    private static int DistinctOrnamentTypes()
    {
        var names = new HashSet<string>();
        foreach (Decoration decoration in Decoration.All)
        {
            if (decoration != null) names.Add(decoration.DisplayName);
        }
        return names.Count;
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

    private Font ResolveFont()
    {
        if (rowFont == null) rowFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return rowFont;
    }
}
