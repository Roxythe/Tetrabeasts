using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Style = LevelModifierSO.ProtectionStyle;

// Play Mode gallery in AnimationTestScene only.
public sealed class HallucinationPreview : MonoBehaviour
{
    [SerializeField] LevelModifierSO modifier;
    [SerializeField] Sprite board;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] Sprite castle;
    [SerializeField] VictoryFlightPreview pair;
    [SerializeField] Texture2D[] flightPages;
    [SerializeField] int[] leftFlights = { 1, 3, 5 };
    [SerializeField] int[] rightFlights = { 2, 4, 6 };
    [SerializeField] RunModifier[] previewRewards;
    MarathonRewardUI rewards;
    Coroutine rewardLoop;
    int deal;
<<<<<<< HEAD
    const int PlayAll = 3;
    int choice, requested;
    bool hold;
    Button compareButton, rarityButton;
    int previewTier = -1;
    bool changeTier;
    readonly MarathonRewardEffect[] originals = new MarathonRewardEffect[3];
    readonly System.Collections.Generic.List<RewardVariantPreview> layers = new(9);
=======
    // Reward choices page: compare the rarity reveals with the live animation.
    bool newReveals = true;
    int onlyTier = -1; // -1 deals every rarity
    int chosen = -1;
    bool revealDone;
    MarathonRewardUI.Pair[] dealt;
    RewardRarityReveal reveal;
    MarathonRewardEffect[] burning;
>>>>>>> 51dfff892a70dd10ff43c401234f70b18e042d39

    readonly RawImage[] flights = new RawImage[6];
    Image flightPanel;
    float flightTime;

    readonly Image[] ghosts = new Image[3];
    RectTransform gallery;
    Outline outline;
    TMP_Text status;
    float clock;
    bool protectedLastFrame;

    void Start()
    {
        gameObject.AddComponent<GraphicRaycaster>();

        gallery = Panel(transform, "Ghost comparison", Vector2.zero, Vector2.zero, new Color32(21, 15, 35, 255)).rectTransform;
        gallery.anchorMin = Vector2.zero;
        gallery.anchorMax = Vector2.one;
        Label(gallery, "HALLUCINATION", 52, 0, 448);
        status = Label(gallery, "Merge protection active", 32, 0, 378);
        string[] labels = { "Light purple", "Opacity 225 / 255", "Red outline" };
        for (int i = 0; i < ghosts.Length; i++)
        {
            float x = (i - 1) * 540;
            Label(gallery, labels[i], 36, x, 293);
            var frame = Panel(gallery, labels[i], new Vector2(x, -49), new Vector2(414, 594),
                new Color32(188, 130, 72, 255));
            var field = Panel(frame.transform, "Board", Vector2.zero, new Vector2(406, 586), Color.white);
            field.sprite = board;
            var ghost = Panel(field.transform, "Ghost", Vector2.zero, Vector2.one * 190f, Color.white);
            ghost.preserveAspect = true;
            if (i == 2) outline = ghost.gameObject.AddComponent<Outline>();
            var animator = ghost.gameObject.AddComponent<UIImagePingPongAnimator>();
            animator.Configure(ghost, modifier.hallucinationIdleFrames, modifier.hallucinationIdleFramesPerSecond);
            ghosts[i] = ghost;
        }

        gallery.gameObject.SetActive(false);
        flightPanel = CastlePanel("Goblin flights");
        for (int i = 0; i < flights.Length; i++)
        {
            var position = new Vector2((i % 3 - 1) * 580, i < 3 ? 286 : -208);
            var flight = new GameObject($"Flight {i + 1}", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            flight.transform.SetParent(flightPanel.transform, false);
            flight.rectTransform.anchoredPosition = position;
            flight.rectTransform.sizeDelta = Vector2.one * 440;
            flight.raycastTarget = false;
            flights[i] = flight;
            var plate = Panel(flightPanel.transform, "Caption", position + Vector2.down * 228,
                new Vector2(190, 48), new Color32(23, 12, 30, 220));
            Label(plate.transform, flight.name, 28, 0, 0);
        }
        ShowFlightFrame(0);
        flightPanel.gameObject.SetActive(false);
        var victory = pair.gameObject;
        victory.SetActive(false);
        pair.Configure(flightPages, leftFlights, rightFlights);
        var reroll = Panel(victory.transform, "New pair", Vector2.zero, new Vector2(200, 54), new Color32(91, 51, 139, 255));
        reroll.rectTransform.anchorMin = reroll.rectTransform.anchorMax = Vector2.zero;
        reroll.rectTransform.anchoredPosition = new Vector2(123, 47);
        Label(reroll.transform, "New pair", 26, 0, 0);
        var rerollButton = reroll.gameObject.AddComponent<Button>();
        rerollButton.targetGraphic = reroll;
        rerollButton.onClick.AddListener(pair.PickFlights);

        var tab = Panel(transform, "Switch gallery", Vector2.zero, new Vector2(250, 54), new Color32(91, 51, 139, 255));
        tab.rectTransform.anchorMin = tab.rectTransform.anchorMax = new Vector2(1, 0);
        tab.rectTransform.anchoredPosition = new Vector2(-148, 47);
        string[] next = { "Victory board", "Hallucinations", "Reward icons", "Reward choices", "Goblin flights" };
        int page = 4;
        var caption = Label(tab.transform, next[page], 26, 0, 0);
        var button = tab.gameObject.AddComponent<Button>();
        button.targetGraphic = tab;
        // Children of the tab, so they stay above the reward panel with it.
        var styleLabel = TabButton(tab.transform, "Animation: New", 122, out var styleButton);
        var tierLabel = TabButton(tab.transform, "Rarity: Mixed", 61, out var tierButton);
        styleButton.onClick.AddListener(() =>
        {
            newReveals = !newReveals;
            styleLabel.text = newReveals ? "Animation: New" : "Animation: Current";
        });
        tierButton.onClick.AddListener(() =>
        {
            onlyTier = onlyTier == 4 ? -1 : onlyTier + 1;
            tierLabel.text = "Rarity: " + (onlyTier < 0 ? "Mixed" : ((RunModRarity)onlyTier).ToString());
            StopChoices();
            rewardLoop = StartCoroutine(PreviewChoices(tab.transform));
        });
        void ShowPage()
        {
<<<<<<< HEAD
            if (rewardLoop != null)
            {
                StopCoroutine(rewardLoop);
                rewardLoop = null;
                ClearEffects();
                rewards.gameObject.SetActive(false);
            }
=======
            StopChoices();
            styleButton.gameObject.SetActive(page == 4);
            tierButton.gameObject.SetActive(page == 4);
>>>>>>> 51dfff892a70dd10ff43c401234f70b18e042d39
            flightPanel.gameObject.SetActive(page == 0);
            victory.SetActive(page == 1);
            gallery.gameObject.SetActive(page == 2);
            if (page == 4) rewardLoop = StartCoroutine(PreviewChoices(tab.transform));
            caption.text = next[page];
            clock = 0f;
        }
        button.onClick.AddListener(() =>
        {
            page = (page + 1) % next.Length;
            ShowPage();
        });
        ShowPage();
    }

    TMP_Text TabButton(Transform tab, string title, float y, out Button button)
    {
        var face = Panel(tab, title, new Vector2(0, y), new Vector2(250, 54), new Color32(91, 51, 139, 255));
        button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        return Label(face.transform, title, 26, 0, 0);
    }

    void StopChoices()
    {
        if (rewardLoop == null) return;
        StopCoroutine(rewardLoop);
        rewardLoop = null;
        // Hand the card back first; it cannot be reparented while the panel deactivates.
        EndReveal();
        rewards.gameObject.SetActive(false);
    }

    void EndReveal()
    {
        if (reveal) reveal.Release();
        reveal = null;
        if (burning != null)
            foreach (var effect in burning) if (effect) effect.Release();
        burning = null;
    }

    // Stands in for the panel's own confirmation, which stays untouched for gameplay.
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

    System.Collections.IEnumerator PreviewChoices(Transform galleryTab)
    {
        if (!rewards)
        {
            rewards = Instantiate(GameModeAssets.Load().marathonRewardPrefab, transform);
            rewards.name = "Reward choices preview";
            // There is no live run to compare, and the gallery must not save preferences.
            rewards.compareAllToggle.gameObject.SetActive(false);
            foreach (var panel in rewards.previewPanels) panel.gameObject.SetActive(false);
            rewards.previewPanels = null;
            rewards.previewLabels = null;
<<<<<<< HEAD
            ConfigureComparison();
=======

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
>>>>>>> 51dfff892a70dd10ff43c401234f70b18e042d39
        }
        rewards.gameObject.SetActive(true);
        var random = new System.Random();
        MarathonRewardUI.Pair[] options = null;
        while (true)
        {
<<<<<<< HEAD
            if (options == null || !hold || changeTier) options = Deal(random);
            changeTier = false;
            choice = requested = -1;
            rarityButton.interactable = compareButton.interactable = true;
            rewards.Show(deal, options, null, keepOpenAfterConfirm: true);
            galleryTab.SetAsLastSibling();
            rewards.title.text = "Reward Animations";
            while (requested < 0 && !changeTier) yield return null;
            if (changeTier) continue;

            rarityButton.interactable = compareButton.interactable = rewards.confirmButton.interactable = false;
            // Install all back layers before Fireworks records the card's sibling
            // index. Keep those layers in place until the original restores it.
            for (int i = 0; i < 3; i++)
            {
                rewards.choices[i].interactable = false;
                bool winner = requested == PlayAll || requested == i;
                rewards.cards[i].SetSelected(winner);
                if (winner) AddLayer(i, options[i], RewardVariantPreview.Layer.Back);
            }
            for (int i = 0; i < 3; i++)
                AddLayer(i, options[i], RewardVariantPreview.Layer.Main);
            for (int i = 0; i < 3; i++)
                if (requested == PlayAll || requested == i)
                    AddLayer(i, options[i], RewardVariantPreview.Layer.Front);
            for (float t = 0; t < MarathonRewardEffect.Duration; t += Time.unscaledDeltaTime)
            {
                foreach (var effect in originals) if (effect) effect.Sample(t);
                foreach (var layer in layers) layer.Sample(t);
                yield return null;
            }
            ClearEffects();
=======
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
            rewards.title.text = "Reward Choices";
            while (!reveal && (!confirmed || rewards.PlayingConfirmation)) yield return null;
            if (reveal)
            {
                // Stepped here, not nested, so stopping this loop also stops the reveal.
                var play = PlayReveal();
                while (play.MoveNext()) yield return play.Current;
            }
>>>>>>> 51dfff892a70dd10ff43c401234f70b18e042d39
            yield return new WaitForSecondsRealtime(1f);
        }
    }

    void AddLayer(int i, MarathonRewardUI.Pair pair, RewardVariantPreview.Layer layer)
    {
        var rect = (RectTransform)rewards.cards[i].transform;
        var good = MarathonRewardUI.Rarity(pair.buff);
        var bad = MarathonRewardUI.Rarity(pair.debuff);
        var top = rewards.colors.GetRarity(good);
        var bottom = rewards.colors.GetRarity(bad);
        int tier = Mathf.Max((int)good, (int)bad);
        bool winner = requested == PlayAll || requested == i;
        var style = (RewardVariantPreview.Style)i;
        if (layer == RewardVariantPreview.Layer.Main && (!winner || style == RewardVariantPreview.Style.Fireworks))
            originals[i] = MarathonRewardEffect.Create(rect, winner, top, bottom, tier);
        else
            layers.Add(RewardVariantPreview.Create(rect, style, layer, top, bottom, tier));
    }

    MarathonRewardUI.Pair[] Deal(System.Random random)
    {
        // Use the same color pair across slots so rarity never biases the comparison.
        var good = (RunModRarity)(previewTier >= 0 ? previewTier : deal % 5);
        var bad = previewTier >= 0 ? good : (RunModRarity)((deal + (deal % 2 == 0 ? 2 : 0)) % 5);
        deal++;
        var buffs = new System.Collections.Generic.List<RunModifier>();
        var debuffs = new System.Collections.Generic.List<RunModifier>();
        foreach (var m in previewRewards)
        {
            if (m && m.isBuff && m.rarity == good) buffs.Add(m);
            if (m && !m.isBuff && m.rarity == bad) debuffs.Add(m);
        }
        var options = new MarathonRewardUI.Pair[3];
        for (int i = 0; i < options.Length; i++)
        {
            var buff = buffs[random.Next(buffs.Count)];
            var legal = debuffs.FindAll(d => !MarathonRewardUI.Conflicts(buff, d));
            var debuff = legal[random.Next(legal.Count)];
            options[i] = new MarathonRewardUI.Pair { buff = buff, debuff = debuff };
            buffs.Remove(buff);
            debuffs.Remove(debuff);
        }
        return options;
    }

    void ConfigureComparison()
    {
        // Fit the wider three-column layout on narrow Game views as well.
        rewards.contentSize.x = 1400f;
        // Override confirmation only on the gallery clone. Normal selection, hover
        // and controller focus still come from the live Marathon card prefab.
        rewards.confirmButton.onClick = new Button.ButtonClickedEvent();
        rewards.confirmButton.onClick.AddListener(() => { if (requested < 0) requested = choice; });
        string[] names = { "Rune Gate", "Fireworks", "Twin Slash" };
        for (int i = 0; i < names.Length; i++)
        {
            int slot = i;
            rewards.choices[i].onClick.AddListener(() => choice = slot);
            float x = (i - 1) * 468;
            ((RectTransform)rewards.cards[i].transform).anchoredPosition = new Vector2(x, -85);
            var plate = Panel(rewards.content, names[i], new Vector2(x, 219), new Vector2(286, 49),
                new Color32(29, 15, 45, 230));
            plate.raycastTarget = false;
            Label(plate.transform, names[i], 29, 0, 0);
        }
        compareButton = ComparisonButton("Play All", -316, out _);
        compareButton.onClick.AddListener(() => { if (requested < 0) requested = PlayAll; });
        rarityButton = ComparisonButton("Rarity: Auto", 0, out var rarityLabel);
        rarityButton.onClick.AddListener(() =>
        {
            previewTier = previewTier == (int)RunModRarity.Legendary ? -1 : previewTier + 1;
            rarityLabel.text = previewTier < 0 ? "Rarity: Auto" : $"Rarity: {(RunModRarity)previewTier}";
            changeTier = true;
        });
        var keep = ComparisonButton("Hold Deal: Off", 316, out var caption);
        keep.onClick.AddListener(() =>
        {
            hold = !hold;
            caption.text = hold ? "Hold Deal: On" : "Hold Deal: Off";
        });
    }

    Button ComparisonButton(string text, float x, out TMP_Text caption)
    {
        var plate = Panel(rewards.content, text, new Vector2(x, 312), new Vector2(294, 58),
            new Color32(91, 51, 139, 255));
        caption = Label(plate.transform, text, 26, 0, 0);
        caption.rectTransform.sizeDelta = new Vector2(280, 50);
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 16;
        caption.fontSizeMax = 26;
        var button = plate.gameObject.AddComponent<Button>();
        button.targetGraphic = plate;
        return button;
    }

    void ClearEffects()
    {
        for (int i = 0; i < originals.Length; i++)
        {
            if (originals[i]) originals[i].Release();
            originals[i] = null;
        }
        foreach (var layer in layers) layer.Release();
        layers.Clear();
    }

    Image CastlePanel(string title)
    {
        var panel = Panel(transform, title, Vector2.zero, Vector2.zero, Color.white);
        panel.rectTransform.anchorMin = Vector2.zero;
        panel.rectTransform.anchorMax = Vector2.one;
        panel.sprite = castle;
        return panel;
    }

    void ShowFlightFrame(int frame)
    {
        for (int i = 0; i < flights.Length; i++)
            VictoryFlightPreview.ShowFrame(flights[i], flightPages, i + 1, frame, false);
    }

    void Update()
    {
        if (flightPanel && flightPanel.gameObject.activeSelf)
        {
            ShowFlightFrame(VictoryFlightPreview.Advance(ref flightTime));
            return;
        }
        if (!gallery || !gallery.gameObject.activeSelf) return;
        clock = Mathf.Repeat(clock + Time.unscaledDeltaTime, LevelModifierController.ProtectionSeconds + 1.5f);
        bool guarding = clock < LevelModifierController.ProtectionSeconds;
        if (guarding != protectedLastFrame)
        {
            status.text = guarding ? "Merge protection active" : "Normal";
            protectedLastFrame = guarding;
        }
        float angle = clock * (2 * Mathf.PI / (LevelModifierController.ProtectionSeconds + 1.5f));
        for (int i = 0; i < ghosts.Length; i++)
        {
            var ghost = ghosts[i];
            ghost.rectTransform.anchoredPosition = new Vector2(96 * Mathf.Sin(angle), -158 * Mathf.Cos(angle));
            float heading = Mathf.Atan2(158 * Mathf.Sin(angle), 96 * Mathf.Cos(angle)) * Mathf.Rad2Deg;
            ghost.rectTransform.localRotation = Quaternion.Euler(0, 0, heading - 90f);
            LevelModifierController.ApplyGhostProtection(ghost, i == 2 ? outline : null, (Style)i, guarding, Color.white);
        }
    }

    static Image Panel(Transform parent, string title, Vector2 position, Vector2 size, Color color)
    {
        var image = new GameObject(title, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.color = color;
        return image;
    }

    TMP_Text Label(Transform parent, string title, float size, float x, float y)
    {
        var label = new GameObject(title, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(900, 72);
        label.font = font;
        label.fontSize = size;
        label.text = title;
        label.color = new Color32(255, 217, 130, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }
}
