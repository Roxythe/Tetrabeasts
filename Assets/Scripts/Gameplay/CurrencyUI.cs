using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CurrencyUI : MonoBehaviour
{
    [Header("Wiring")]
    public Image icon;           // your coin image
    public TMP_Text amountText;  // the text next to it, e.g., "X 123"

    [SerializeField] Shader coinShine;

    const float SweepSeconds = .62f;
    const float GlintSeconds = .28f;
    static readonly int Shine = Shader.PropertyToID("_Shine");
    static readonly int BoundsUV = Shader.PropertyToID("_BoundsUV");
    // Cosmetic timing should never change the sequence of gameplay rolls.
    static readonly System.Random ShineTiming = new System.Random();
    Material foil;
    float sweepTime, glintTime;
    int displayed, start, target;
    float elapsed, duration;

    void OnEnable()
    {
        ShowCurrentBalance();
        if (!Application.isPlaying || !icon || !coinShine || !icon.sprite) return;
        if (!foil)
        {
            foil = new Material(coinShine) { hideFlags = HideFlags.HideAndDontSave };
            icon.material = foil;
        }
        foil.SetVector(BoundsUV, UnityEngine.Sprites.DataUtility.GetOuterUV(icon.sprite));
        foil.SetVector(Shine, Vector4.zero);
        sweepTime = 0f;
        glintTime = GlintSeconds;
    }

    void OnDestroy()
    {
        if (foil) Destroy(foil);
    }

    public void ShowCurrentBalance()
    {
        duration = 0f;
        target = CurrencyStore.Total;
        Show(target);
    }

    public void Refresh() => RollTo(CurrencyStore.Total, false);
    public void RefreshAfterGain() => RollTo(CurrencyStore.Total, true);

    void RollTo(int total, bool gameplayGain)
    {
        if (!isActiveAndEnabled || !Application.isPlaying)
        {
            ShowCurrentBalance();
            return;
        }
        if (total == target) return;
        if (gameplayGain && total > target) glintTime = 0f;

        // Retarget from the visible number even on rapid consecutive purchases.
        start = displayed;
        target = total;
        elapsed = 0f;
        int distance = Mathf.Abs(target - start);
        duration = distance < 2 ? 0f : Mathf.Min(.75f, .10f + .14f * Mathf.Log10(distance));
        if (duration == 0f) Show(target);
    }

    void Show(int value)
    {
        displayed = value;
        if (amountText) amountText.text = $"X {value}";
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (duration > 0f)
        {
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);
            // Round the change in double precision to keep large balances exact.
            int next = start + (int)System.Math.Round((target - start) * (double)t * (2.0 - t));
            if (next != displayed) Show(next);
            if (t >= 1f) duration = 0f;
        }

        if (!foil) return;
        sweepTime += dt;
        if (sweepTime < 0f && glintTime >= GlintSeconds) return;
        glintTime = Mathf.Min(GlintSeconds, glintTime + dt);
        if (sweepTime >= SweepSeconds)
            sweepTime = -(6f + 4f * (float)ShineTiming.NextDouble());
        float glint = glintTime / GlintSeconds;
        foil.SetVector(Shine, new Vector4(Mathf.Max(0f, sweepTime / SweepSeconds),
            4f * glint * (1f - glint), 0f, 0f));
    }
}
