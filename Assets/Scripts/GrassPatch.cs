using System.Collections;
using UnityEngine;

/// <summary>How tall a patch currently is. Reports what a cut was worth.</summary>
public enum GrassGrowth
{
    Cut,
    Half,
    Full
}

/// <summary>
/// Sits on the root of a grass patch and shortens its blades when the mower runs over it,
/// then grows them back in two stages on a randomised timer.
/// Because the patches are instances of Assets/Grass.prefab, every patch in the lawn gets this.
/// </summary>
public class GrassPatch : MonoBehaviour
{
    [Tooltip("Blade height in patch-local units once the patch has been mowed " +
             "(matches the height of the 'Grass (Just Cut)' prefab).")]
    [SerializeField] private float mowedHeight = 1.9f;

    [Tooltip("Blade height in patch-local units once a mowed patch has grown back halfway " +
             "(matches the height of the 'Grass (Midlength)' prefab).")]
    [SerializeField] private float halfHeight = 8.53f;

    [Header("Regrowth")]
    [Tooltip("Shortest wait, in seconds, before a patch grows back one stage.")]
    [SerializeField] private float regrowMinSeconds = 30f;

    [Tooltip("Longest wait, in seconds, before a patch grows back one stage.")]
    [SerializeField] private float regrowMaxSeconds = 60f;

    private GrassGrowth growth = GrassGrowth.Full;
    private float fullHeight = 14.85f;
    private Coroutine regrow;

    public GrassGrowth Growth => growth;

    public bool IsMowed => growth == GrassGrowth.Cut;

    /// <summary>Raised once per cut, carrying the growth stage the patch was cut at.</summary>
    public static event System.Action<GrassPatch, GrassGrowth> Mowed;

    private void Awake()
    {
        // The prefab is authored fully grown, so take its blade height as "full" and make sure
        // every blade starts there - that is the height a patch grows back to.
        foreach (Transform blade in transform)
        {
            fullHeight = blade.localScale.y;
            break;
        }

        SetHeight(fullHeight);
        growth = GrassGrowth.Full;
    }

    /// <summary>
    /// Cuts the patch down and starts it growing back. Safe to call every frame - a patch that is
    /// already cut is ignored, so a patch can only be paid for once per growth cycle.
    /// </summary>
    public void Mow()
    {
        if (growth == GrassGrowth.Cut) return;

        GrassGrowth cutStage = growth;

        growth = GrassGrowth.Cut;
        SetHeight(mowedHeight);

        if (regrow != null) StopCoroutine(regrow);
        regrow = StartCoroutine(RegrowRoutine());

        Mowed?.Invoke(this, cutStage);
    }

    /// <summary>Cut -> half grown after a random wait, then -> fully grown after another one.</summary>
    private IEnumerator RegrowRoutine()
    {
        yield return new WaitForSeconds(Random.Range(regrowMinSeconds, regrowMaxSeconds));
        growth = GrassGrowth.Half;
        SetHeight(halfHeight);

        yield return new WaitForSeconds(Random.Range(regrowMinSeconds, regrowMaxSeconds));
        growth = GrassGrowth.Full;
        SetHeight(fullHeight);

        regrow = null;
    }

    private void SetHeight(float height)
    {
        foreach (Transform blade in transform)
        {
            Vector3 scale = blade.localScale;
            Vector3 position = blade.localPosition;

            // Keep the base of each blade planted so the patch is cut, not lifted.
            float baseY = position.y - scale.y * 0.5f;
            scale.y = height;
            position.y = baseY + scale.y * 0.5f;

            blade.localScale = scale;
            blade.localPosition = position;
        }
    }
}
