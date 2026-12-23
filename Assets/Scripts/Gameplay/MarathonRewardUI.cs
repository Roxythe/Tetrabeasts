using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class MarathonRewardUI : MonoBehaviour
{
    public Button[] choices;
    public TMP_Text[] choiceLabels;
    public TMP_Text[] buffLabels, debuffLabels;
    public TMP_Text[] buffTitles, debuffTitles;
    public Image[] buffBackgrounds, debuffBackgrounds;
    public MarathonRewardCard[] cards;
    public MarathonRewardColors colors;
    public Image[] buffIcons, debuffIcons;
    public Outline[] selectionOutlines;
    [HideInInspector] public Color buffTextColor = new Color(0.3f, 0.6f, 1f);
    [HideInInspector] public Color debuffTextColor = new Color(1f, 0.22f, 0.25f);
    public Button confirmButton;
    public TMP_Text title;
    [Header("Stat previews (authored in the prefab)")]
    public RectTransform[] previewPanels;
    public TMP_Text[] previewLabels;
    public Color previewBuffColor = new Color(.15641688f, .4393744f, .8962264f);
    public Color previewDebuffColor = new Color(1f, .34f, .32f);
    public Toggle compareAllToggle;
    public RectTransform content;
    public Vector2 contentSize = new Vector2(1120f, 900f);
    [Header("Panel animation")]
    [Min(0f)] public float panelTravelSeconds = .7f;
    [Min(0f)] public float panelGrowSeconds = .35f;
    GameController previewGame;
    bool[] targeted;
    bool awaitingConfirmation;
    MarathonRewardEffect[] effects;
    public bool PlayingConfirmation => effects != null;
    bool deferClose;
    public struct Pair { public RunModifierSO buff, debuff; }
    Pair[] pairs;
    int selected = -1;
    Action<RunModifierSO, RunModifierSO> onConfirm;
    void Awake()
    {
        var transition = GetComponent<UIPanelTransition>() ?? gameObject.AddComponent<UIPanelTransition>();
        transition.SetDurations(panelTravelSeconds, panelGrowSeconds);
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            choices[i].onClick.AddListener(() => Select(index));
            choices[i].transition = Selectable.Transition.None;
            cards[i].previewOwner = this;
            cards[i].choiceIndex = i;
        }
        confirmButton.onClick.AddListener(Confirm);
        if (compareAllToggle) compareAllToggle.onValueChanged.AddListener(SetCompareAll);
    }
    public static Pair[] RollPairs(RunModifierSO[] buffs, RunModifierSO[] debuffs, float luck = 0, float misfortune = 0)
    {
        var available = new List<Pair>();
        var seen = new HashSet<(RunModifierSO, RunModifierSO)>();
        if (buffs != null && debuffs != null)
            foreach (var buff in buffs)
            foreach (var debuff in debuffs)
                if (buff && debuff && !Conflicts(buff, debuff))
                {
                    var pair = new Pair { buff = buff, debuff = debuff };
                    if (seen.Add((buff, debuff))) available.Add(pair);
                }
        var result = new List<Pair>();
        float[] weights = { 55f, 25f, 12f, 6f, 2f };
        // Preserve the original odds at zero. Each 100 points gives the next tier
        // 50% more relative weight. Match the standard reward stat cap of 200.
        float[] debuffWeights = new float[weights.Length];
        for (int tier = 0; tier < weights.Length; tier++)
        {
            weights[tier] *= Mathf.Pow(1.5f, tier * Mathf.Clamp(luck, 0, 200) / 100f);
            debuffWeights[tier] = Mathf.Pow(1.5f, tier * Mathf.Clamp(misfortune, 0, 200) / 100f);
        }
        for (int i = 0; i < 3 && available.Count > 0; i++)
        {
            var rarities = new List<RunModRarity>();
            foreach (var pair in available) if (!rarities.Contains(Rarity(pair.buff))) rarities.Add(Rarity(pair.buff));
            float total = 0f;
            foreach (var r in rarities) total += weights[(int)r];
            float roll = UnityEngine.Random.value * total;
            var rarity = rarities[rarities.Count - 1];
            foreach (var r in rarities) { roll -= weights[(int)r]; if (roll <= 0f) { rarity = r; break; } }
            var candidates = available.FindAll(p => Rarity(p.buff) == rarity);
            total = 0;
            foreach (var pair in candidates) total += debuffWeights[(int)Rarity(pair.debuff)];
            roll = UnityEngine.Random.value * total;
            var chosen = candidates[candidates.Count - 1];
            foreach (var pair in candidates)
            {
                roll -= debuffWeights[(int)Rarity(pair.debuff)];
                if (roll <= 0) { chosen = pair; break; }
            }
            result.Add(chosen); available.Remove(chosen);
        }
        return result.ToArray();
    }
    public static bool Conflicts(RunModifierSO buff, RunModifierSO debuff)
    {
        if (!(buff is RunModifier good) || !(debuff is RunModifier bad)) return false;
        if (good.stat == bad.stat) return true;
        // These affect the same outcome even though their serialized stat keys differ.
        bool SameFamily(RunModStat a, RunModStat b) =>
            (good.stat == a && bad.stat == b) || (good.stat == b && bad.stat == a);
        return SameFamily(RunModStat.ReserveUnitsRestoredOnWinAdd, RunModStat.DisableRoundWinReserveRestore) ||
            SameFamily(RunModStat.SpecialGaugeGainPerSecond, RunModStat.SpecialGaugeDrainPerSecond) ||
            SameFamily(RunModStat.LuckAdd, RunModStat.MisfortuneAdd) ||
            SameFamily(RunModStat.StoneBuffDropChanceAdd, RunModStat.StoneObstacleDropsDebuffsOnly);
    }
    public static RunModRarity Rarity(RunModifierSO modifier) => modifier is RunModifier rm ? rm.rarity : RunModRarity.Common;
    public static Color RarityColor(RunModRarity rarity)
    {
        switch (rarity)
        {
            case RunModRarity.Uncommon: return Color.green;
            case RunModRarity.Rare: return new Color(0.3f, 0.6f, 1f);
            case RunModRarity.Epic: return new Color(0.75f, 0.3f, 1f);
            case RunModRarity.Legendary: return new Color(1f, 0.75f, 0.2f);
            default: return Color.white;
        }
    }
    public void ConfigureCardArt(int index, Color upper, Color lower)
    {
        var card = (RectTransform)choices[index].transform;
        // Full-card rarity fills bleed through translucent art. Only draw the gaps.
        var section = buffBackgrounds[index].rectTransform;
        var header = (RectTransform)card.Find("Rarity Backing");
        var existing = card.Find("Buff Rarity Backing");
        var strip = existing ? existing.GetComponent<Image>() : null;
        if (!strip)
        {
            strip = new GameObject("Buff Rarity Backing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            strip.transform.SetParent(card, false);
        }
        var oldBacking = card.Find("Debuff Rarity Backing");
        if (oldBacking) oldBacking.gameObject.SetActive(false);
        float start = section.anchoredPosition.y + section.rect.yMax;
        float end = header.anchoredPosition.y + header.rect.yMin;
        strip.rectTransform.anchorMin = strip.rectTransform.anchorMax = Vector2.one * .5f;
        strip.rectTransform.anchoredPosition = new Vector2(0, (start + end) * .5f);
        strip.rectTransform.sizeDelta = new Vector2(section.rect.width, Mathf.Max(0, end - start));
        strip.color = upper;
        strip.raycastTarget = false;
        var dividerObject = card.Find("Blended Divider");
        var divider = dividerObject ? dividerObject.GetComponent<MarathonSelectionBorder>() : null;
        if (!divider)
        {
            divider = new GameObject("Blended Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(MarathonSelectionBorder)).GetComponent<MarathonSelectionBorder>();
            divider.transform.SetParent(card, false);
        }
        var bad = debuffBackgrounds[index].rectTransform;
        float gapBottom = bad.anchoredPosition.y + bad.rect.yMax;
        float gapTop = section.anchoredPosition.y + section.rect.yMin;
        divider.rectTransform.anchorMin = divider.rectTransform.anchorMax = Vector2.one * .5f;
        divider.rectTransform.anchoredPosition = new Vector2(0, (gapBottom + gapTop) * .5f);
        divider.rectTransform.sizeDelta = new Vector2(section.rect.width, Mathf.Max(0, gapTop - gapBottom));
        divider.fillRectangle = true; divider.gradientReference = card; divider.pixelsPerSecond = 0; divider.raycastTarget = false;
        divider.SetRarities(upper, lower, bad);
        cards[index].SetSurfaces(header.GetComponent<Image>(), strip, divider, buffBackgrounds[index], debuffBackgrounds[index]);
        RewardIconBackdrop.Attach(buffIcons[index], upper);
        RewardIconBackdrop.Attach(debuffIcons[index], lower).isDebuff = true;
        if (previewLabels != null && index < previewLabels.Length && previewLabels[index])
        {
            var label = previewLabels[index];
            label.rectTransform.offsetMin = new Vector2(26, 18); label.rectTransform.offsetMax = new Vector2(-26, -18);
            label.enableAutoSizing = true; label.fontSizeMin = 14; label.fontSizeMax = 24;
            var shadow = label.GetComponent<TMPLabelShadow>();
            if (shadow && shadow.shadow)
            {
                var rect = shadow.shadow.rectTransform;
                rect.anchorMin = label.rectTransform.anchorMin; rect.anchorMax = label.rectTransform.anchorMax;
                rect.pivot = label.rectTransform.pivot; rect.sizeDelta = label.rectTransform.sizeDelta;
                rect.anchoredPosition = label.rectTransform.anchoredPosition + new Vector2(2, -2);
                shadow.Sync();
            }
        }
    }

    public void Show(int level, Pair[] options, Action<RunModifierSO, RunModifierSO> callback,
        GameController previewSource = null, bool keepOpenAfterConfirm = false)
    {
        pairs = options; onConfirm = callback; selected = -1;
        previewGame = previewSource ? previewSource : FindFirstObjectByType<GameController>();
        deferClose = keepOpenAfterConfirm;
        awaitingConfirmation = true;
        targeted = new bool[choices.Length];
        if (compareAllToggle)
        {
            compareAllToggle.SetIsOnWithoutNotify(SettingsStore.LoadMarathonCompareRewards());
            compareAllToggle.interactable = true;
        }
        title.text = TetrabeastsLocalization.LocalizeFormat("Commander Level {0} - Choose Modifier", level);
        foreach (var label in confirmButton.GetComponentsInChildren<TMP_Text>(true))
            label.text = TetrabeastsLocalization.LocalizeText("Confirm");
        if (compareAllToggle)
            foreach (var label in compareAllToggle.GetComponentsInChildren<TMP_Text>(true))
                if (label.text != "X") label.text = TetrabeastsLocalization.LocalizeText("Compare Stat Changes");
        confirmButton.interactable = false;
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i].gameObject.SetActive(i < pairs.Length);
            choices[i].interactable = true;
            if (i >= pairs.Length) continue;
            var p = pairs[i];
            var color = colors ? colors.GetRarity(Rarity(p.buff)) : RarityColor(Rarity(p.buff));
            var badColor = colors ? colors.GetRarity(Rarity(p.debuff)) : RarityColor(Rarity(p.debuff));
            ConfigureCardArt(i, color, badColor);
            buffIcons[i].transform.parent.GetComponentInChildren<RewardIconBackdrop>(true).rarity = Rarity(p.buff);
            debuffIcons[i].transform.parent.GetComponentInChildren<RewardIconBackdrop>(true).rarity = Rarity(p.debuff);
            choiceLabels[i].text = Rarity(p.buff) == Rarity(p.debuff) ? TetrabeastsLocalization.LocalizeText(Rarity(p.buff).ToString()) :
                TetrabeastsLocalization.LocalizeFormat("<color=#{0}>Buff: {1}</color>\n<color=#{2}>Debuff: {3}</color>",
                    ColorUtility.ToHtmlStringRGB(color), TetrabeastsLocalization.LocalizeText(Rarity(p.buff).ToString()),
                    ColorUtility.ToHtmlStringRGB(badColor), TetrabeastsLocalization.LocalizeText(Rarity(p.debuff).ToString()));
            choiceLabels[i].color = Rarity(p.buff) == Rarity(p.debuff) ? color : Color.white;
            buffTitles[i].text = TetrabeastsLocalization.LocalizeText(p.buff.displayName);
            debuffTitles[i].text = TetrabeastsLocalization.LocalizeText(p.debuff.displayName);
            buffLabels[i].text = TetrabeastsLocalization.LocalizeText(p.buff.description);
            debuffLabels[i].text = TetrabeastsLocalization.LocalizeText(p.debuff.description);
            buffTitles[i].color = colors.buffTitle; debuffTitles[i].color = colors.debuffTitle;
            buffLabels[i].color = colors.buffDescription; debuffLabels[i].color = colors.debuffDescription;
            buffBackgrounds[i].color = colors.buffBackground; debuffBackgrounds[i].color = colors.debuffBackground;
            buffIcons[i].sprite = p.buff.icon; buffIcons[i].enabled = p.buff.icon;
            debuffIcons[i].sprite = p.debuff.icon; debuffIcons[i].enabled = p.debuff.icon;
            choices[i].GetComponent<Image>().color = Color.clear;
            if (cards[i].rarityBorder) cards[i].rarityBorder.SetRarities(color, badColor, debuffBackgrounds[i].rectTransform);
            var selectedBorder = cards[i].selectionAnimation ? cards[i].selectionAnimation.GetComponent<MarathonSelectionBorder>() : null;
            if (selectedBorder) selectedBorder.SetRarities(color, badColor, debuffBackgrounds[i].rectTransform);
            selectionOutlines[i].enabled = false;
            cards[i].ResetState();
            if (previewLabels != null && i < previewLabels.Length && previewLabels[i])
                previewLabels[i].text = Describe(p.buff, null) + "\n" +
                    OutlineDebuff(previewLabels[i], Describe(p.debuff, p.buff as RunModifier));
        }
        transform.SetAsLastSibling();
        UIPanelTransition.Show(gameObject);
        FitContent();
        RefreshPreviews();
        foreach (var shadow in GetComponentsInChildren<TMPLabelShadow>(true)) shadow.Sync();
        var navigator = GetComponent<ScopedMenuNavigator>() ?? gameObject.AddComponent<ScopedMenuNavigator>();
        navigator.SetNavigationRoot(gameObject);
        if (EventSystem.current && pairs.Length > 0) EventSystem.current.SetSelectedGameObject(choices[0].gameObject);
    }
    string OutlineDebuff(TMP_Text label, string value)
    {
        string tag = "<color=#" + ColorUtility.ToHtmlStringRGB(previewDebuffColor) + ">";
        int start = value.IndexOf(tag, StringComparison.Ordinal);
        if (start < 0) return value;
        int end = value.IndexOf("</color>", start, StringComparison.Ordinal);
        if (end < 0) return value;
        // TMP resolves inline material names by uppercase hash. Share one per font atlas.
        var source = label.fontSharedMaterial;
        if (!source || !source.HasProperty("_OutlineWidth")) return value;
        string key = "MARATHONRED" + source.GetInstanceID();
        int hash = TMP_TextUtilities.GetSimpleHashCode(key);
        if (!MaterialReferenceManager.TryGetMaterial(hash, out var material))
        {
            material = new Material(source) { name = key };
            material.SetColor("_OutlineColor", Color.black);
            material.SetFloat("_OutlineWidth", .22f);
            material.EnableKeyword("OUTLINE_ON");
            MaterialReferenceManager.AddFontMaterial(hash, material);
        }
        return value.Insert(end, "</material>").Insert(start + tag.Length, "<material=\"" + key + "\">");
    }

    void Select(int index)
    {
        if (!awaitingConfirmation) return;
        selected = index; confirmButton.interactable = true;
        for (int i = 0; i < choices.Length; i++)
            cards[i].SetSelected(i == selected);
    }
    void Confirm()
    {
        if (!awaitingConfirmation || selected < 0 || selected >= pairs.Length) return;
        awaitingConfirmation = false;
        confirmButton.interactable = false;
        foreach (var choice in choices) choice.interactable = false;
        if (compareAllToggle) compareAllToggle.interactable = false;
        RefreshPreviews();
        var pair = pairs[selected];
        if (Application.isPlaying) StartCoroutine(AnimateConfirmation());
        else if (!deferClose) Dismiss();
        onConfirm?.Invoke(pair.buff, pair.debuff);
    }

    System.Collections.IEnumerator AnimateConfirmation()
    {
        effects = new MarathonRewardEffect[pairs.Length];
        Color Tint(RunModifierSO mod) => colors ? colors.GetRarity(Rarity(mod)) : RarityColor(Rarity(mod));
        // Draw the winning card and its sparks above both burn fronts.
        for (int step = 1; step <= effects.Length; step++)
        {
            int i = (selected + step) % effects.Length;
            effects[i] = MarathonRewardEffect.Create((RectTransform)cards[i].transform, i == selected,
                Tint(pairs[i].buff), Tint(pairs[i].debuff),
                Mathf.Max((int)Rarity(pairs[i].buff), (int)Rarity(pairs[i].debuff)));
        }

        for (float t = 0; t < MarathonRewardEffect.Duration; t += Time.unscaledDeltaTime)
        {
            foreach (var effect in effects) effect.Sample(t);
            yield return null;
        }
        ReleaseEffects();
        if (!deferClose) Dismiss();
    }

    void OnDisable() => ReleaseEffects();

    void ReleaseEffects()
    {
        if (effects == null) return;
        foreach (var effect in effects) if (effect) effect.Release();
        effects = null;
    }

    public void Dismiss() => UIPanelTransition.Hide(gameObject);

    public System.Collections.IEnumerator WaitUntilShown()
    {
        while (gameObject.activeInHierarchy && !UIPanelTransition.IsFullyShown(gameObject)) yield return null;
    }

    public System.Collections.IEnumerator WaitUntilHidden()
    {
        while (gameObject.activeInHierarchy) yield return null;
    }

    string Describe(RunModifierSO mod, RunModifier pendingBuff) => previewGame && mod is RunModifier generic
        ? previewGame.RewardPreview(generic, pendingBuff, previewBuffColor, previewDebuffColor)
        : TetrabeastsLocalization.LocalizeText(mod.description);

    public void TargetReward(int index, bool isTargeted)
    {
        if (targeted == null || index < 0 || index >= targeted.Length || targeted[index] == isTargeted) return;
        targeted[index] = isTargeted;
        RefreshPreviews();
    }

    void SetCompareAll(bool enabled)
    {
        SettingsStore.SaveMarathonCompareRewards(enabled);
        RefreshPreviews();
    }

    void RefreshPreviews()
    {
        if (previewPanels == null) return;
        for (int i = 0; i < previewPanels.Length; i++)
        {
            if (!previewPanels[i]) continue;
            bool visible = awaitingConfirmation && pairs != null && i < pairs.Length &&
                ((compareAllToggle && compareAllToggle.isOn) || (targeted != null && i < targeted.Length && targeted[i]));
            if (previewPanels[i].gameObject.activeSelf != visible) previewPanels[i].gameObject.SetActive(visible);
        }
    }

    void LateUpdate() => FitContent();

    void FitContent()
    {
        if (!content || !(transform is RectTransform root)) return;
        var panel = content.parent as RectTransform;
        if (!panel) return;
        float scale = Mathf.Min((panel.rect.width - 48f) / contentSize.x, (panel.rect.height - 100f) / contentSize.y);
        content.localScale = Vector3.one * Mathf.Max(.1f, scale);
    }
}
