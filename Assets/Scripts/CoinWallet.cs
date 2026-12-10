using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adds coins for every grass patch that gets mowed and shows the running total on the HUD.
/// A fully grown patch pays more than one that has only grown back halfway.
/// </summary>
public class CoinWallet : MonoBehaviour
{
    [Tooltip("Coins awarded for mowing a patch that was fully grown.")]
    [SerializeField] private int coinsWhenFull = 10;

    [Tooltip("Coins awarded for mowing a patch that had only grown back halfway.")]
    [SerializeField] private int coinsWhenHalf = 5;

    [Tooltip("HUD label that shows the running total.")]
    [SerializeField] private Text coinText;

    private int coins;

    public int Coins => coins;

    /// <summary>Raised whenever the total goes up or down, so the shop can re-check its prices.</summary>
    public event System.Action Changed;

    private void OnEnable()
    {
        GrassPatch.Mowed += OnPatchMowed;
        Refresh();
    }

    private void OnDisable()
    {
        GrassPatch.Mowed -= OnPatchMowed;
    }

    private void OnPatchMowed(GrassPatch patch, GrassGrowth cutStage)
    {
        coins += cutStage == GrassGrowth.Full ? coinsWhenFull : coinsWhenHalf;
        Refresh();
    }

    /// <summary>Takes coins if the player can afford them. Returns false and takes nothing otherwise.</summary>
    public bool TrySpend(int amount)
    {
        if (amount <= 0) return true;
        if (coins < amount) return false;

        coins -= amount;
        Refresh();
        return true;
    }

    /// <summary>Pays coins in, used for selling an ornament back and for cancelling a purchase.</summary>
    public void AddCoins(int amount)
    {
        if (amount <= 0) return;

        coins += amount;
        Refresh();
    }

    private void Refresh()
    {
        if (coinText != null) coinText.text = "Coins: " + coins;
        Changed?.Invoke();
    }
}
