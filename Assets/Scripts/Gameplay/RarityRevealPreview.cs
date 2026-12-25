using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "Rarity reveals" page of the AnimationTestScene gallery, added at runtime by HallucinationPreview.
// Compares the per-rarity reveals with what the live panel plays for each option.
public sealed class RarityRevealPreview : MonoBehaviour
{
    RunModifier[] previewRewards;
    TMP_FontAsset font;
    Transform tab;
    Button styleButton, tierButton;
    MarathonRewardUI rewards;
    Coroutine rewardLoop;
    int deal;
    bool newReveals = true;
    int onlyTier = -1; // -1 deals every rarity
    int chosen = -1;
    bool revealDone;
    MarathonRewardUI.Pair[] dealt;
    RewardRarityReveal reveal;
    MarathonRewardEffect[] burning;

    public void Configure(RunModifier[] modifiers, TMP_FontAsset labelFont, Transform galleryTab)
    {
        previewRewards = modifiers;
        font = labelFont;
        tab = galleryTab;
        // Children of the tab, so they stay above the reward panel with it.
        var styleLabel = TabButton("Animation: New", 122, out styleButton);
        var tierLabel = TabButton("Rarity: Mixed", 61, out tierButton);
        styleButton.onClick.AddListener(() =>
        {
            newReveals = !newReveals;
            styleLabel.text = newReveals ? "Animation: New" : "Animation: Current";
        });
        tierButton.onClick.AddListener(() =>
        {
            onlyTier = onlyTier == 4 ? -1 : onlyTier + 1;
            tierLabel.text = "Rarity: " + (onlyTier < 0 ? "Mixed" : ((RunModRarity)onlyTier).ToString());
            Show(false);
            Show(true);
        });
        Show(false);
    }

    public void Show(bool visible)
    {
        styleButton.gameObject.SetActive(visible);
        tierButton.gameObject.SetActive(visible);
        if (rewardLoop != null)
        {
            StopCoroutine(rewardLoop);
            rewardLoop = null;
            // Hand the card back first; it cannot be reparented while the panel deactivates.
            EndReveal();
            rewards.gameObject.SetActive(false);
        }
        if (visible) rewardLoop = StartCoroutine(Deal(tab));
    }

    TMP_Text TabButton(string title, float y, out Button button)
    {
        var face = new GameObject(title, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        face.transform.SetParent(tab, false);
        face.rectTransform.anchoredPosition = new Vector2(0, y);
        face.rectTransform.sizeDelta = new Vector2(250, 54);
        face.color = new Color32(91, 51, 139, 255);
        button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        var label = new GameObject(title, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(face.transform, false);
        label.rectTransform.sizeDelta = new Vector2(250, 54);
        label.font = font;
        label.fontSize = 26;
        label.text = title;
        label.color = new Color32(255, 217, 130, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    void EndReveal()
    {
        if (reveal) reveal.Release();
        reveal = null;
        if (burning != null)
            foreach (var effect in burning) if (effect) effect.Release();
        burning = null;
    }

    // Stands in for the panel's own confirmation, to show the reveal on every option.
    void ConfirmWithReveal(MarathonRewardUI.Pair[] options)
    {
        if (chosen < 0 || reveal || revealDone) return;
        rewards.confirmButton.interactable = false;
        foreach (var choice in rewards.choices) choice.interactable = false;

        Color Tint(RunModifierSO mod) => rewards.colors ? rewards.colors.GetRarity(MarathonRewardUI.Rarity(mod))
            : MarathonRewardUI.RarityColor(MarathonRewardUI.Rarity(mod));
        burning = new MarathonRewardEffect[options.Length];
        for (int i = 0; i < options.Length; i++)
            if (i != chosen)
                burning[i] = MarathonRewardEffect.Create((RectTransform)rewards.cards[i].transform, false,
                    Tint(options[i].buff), Tint(options[i].debuff), 0);
        var pick = options[chosen];
        reveal = RewardRarityReveal.Create((RectTransform)rewards.cards[chosen].transform, (RectTransform)rewards.transform,
            (RectTransform)rewards.content.parent, Tint(pick.buff), Tint(pick.debuff),
            (int)MarathonRewardUI.Rarity(pick.buff), (int)MarathonRewardUI.Rarity(pick.debuff));
    }

    System.Collections.IEnumerator PlayReveal()
    {
        const float burnSeconds = 1.2f;
        for (float t = 0; t < Mathf.Max(reveal.Duration, burnSeconds); t += Time.unscaledDeltaTime)
        {
            foreach (var effect in burning) if (effect) effect.Sample(t);
            reveal.Sample(t);
            yield return null;
        }
        // Keep the spent card hidden until the next deal turns it back on.
        rewards.cards[chosen].gameObject.SetActive(false);
        EndReveal();
        revealDone = true;
    }

    System.Collections.IEnumerator Deal(Transform galleryTab)
    {
        if (!rewards)
        {
            rewards = Instantiate(GameModeAssets.Load().marathonRewardPrefab, transform);
            rewards.name = "Rarity reveals preview";
            // There is no live run to compare, and the gallery must not save preferences.
            rewards.compareAllToggle.gameObject.SetActive(false);
            foreach (var panel in rewards.previewPanels) panel.gameObject.SetActive(false);
            rewards.previewPanels = null;
            rewards.previewLabels = null;

            for (int i = 0; i < rewards.choices.Length; i++)
            {
                int index = i;
                rewards.choices[i].onClick.AddListener(() => { if (!reveal && !revealDone) chosen = index; });
            }
            var liveConfirm = rewards.confirmButton.onClick;
            rewards.confirmButton.onClick = new Button.ButtonClickedEvent();
            rewards.confirmButton.onClick.AddListener(() =>
            {
                if (newReveals) ConfirmWithReveal(dealt);
                else liveConfirm.Invoke();
            });
        }
        rewards.gameObject.SetActive(true);
        var random = new System.Random();
        while (true)
        {
            var options = new MarathonRewardUI.Pair[3];
            for (int i = 0; i < options.Length; i++)
            {
                // Cycle all five tiers, with one solid and two split-color cards per deal.
                var good = (RunModRarity)(onlyTier >= 0 ? onlyTier : (deal + 2 * i) % 5);
                var bad = (RunModRarity)(onlyTier >= 0 ? onlyTier : (deal + 3 * i) % 5);
                var buffs = System.Array.FindAll(previewRewards, m => m && m.isBuff && m.rarity == good);
                var buff = buffs[random.Next(buffs.Length)];
                var debuffs = System.Array.FindAll(previewRewards, m => m && !m.isBuff && m.rarity == bad &&
                    !MarathonRewardUI.Conflicts(buff, m));
                options[i] = new MarathonRewardUI.Pair { buff = buff, debuff = debuffs[random.Next(debuffs.Length)] };
            }
            bool confirmed = false;
            dealt = options;
            chosen = -1;
            revealDone = false;
            rewards.Show(++deal, options, (buff, debuff) => confirmed = true, keepOpenAfterConfirm: true);
            galleryTab.SetAsLastSibling();
            rewards.title.text = "Rarity Reveals";
            while (!reveal && (!confirmed || rewards.PlayingConfirmation)) yield return null;
            if (reveal)
            {
                // Stepped here, not nested, so stopping this loop also stops the reveal.
                var play = PlayReveal();
                while (play.MoveNext()) yield return play.Current;
            }
            yield return new WaitForSecondsRealtime(1f);
        }
    }
}
