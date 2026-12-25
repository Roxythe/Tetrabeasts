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
    [Tooltip("Pixel versions of the six flights, one sheet each.")]
    [SerializeField] Texture2D[] pixelFlights;
    [Tooltip("Keeps the pixels even at any window size.")]
    [SerializeField] Material pixelMaterial;
    [SerializeField] int[] leftFlights = { 1, 3, 5 };
    [SerializeField] int[] rightFlights = { 2, 4, 6 };
    [SerializeField] RunModifier[] previewRewards;
    MarathonRewardUI rewards;
    Coroutine rewardLoop;
    int deal;
    const int Slots = 4, RevealSlot = 3, PlayAll = 99;
    int choice, requested;
    bool hold;
    Button compareButton, rarityButton;
    int previewTier = -1;
    bool changeTier;
    readonly MarathonRewardEffect[] originals = new MarathonRewardEffect[Slots];
    readonly System.Collections.Generic.List<RewardVariantPreview> layers = new(9);
    // Impact pass over the variants. Off plays them exactly as first drawn.
    bool impact = true;
    readonly RewardVariantImpact[] impacts = new RewardVariantImpact[Slots];
    readonly Vector2[] slots = new Vector2[Slots];
    RectTransform fireworksSlot;
    Vector3 fireworksScale;
    RewardRarityReveal reveal;
    RewardRevealGraphic dimmer;
    float dim;

    readonly RawImage[] flights = new RawImage[6];
    Image flightPanel;
    float flightTime;
    int flightFrame;
    // The painted goblins stay in the project; this only picks which set the gallery shows.
    bool pixelGoblins = true;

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
        string[] next = { "Victory board", "Hallucinations", "Reward icons", "Reward choices", "Rarity reveals", "Goblin flights" };
        int page = 4;
        var caption = Label(tab.transform, next[page], 26, 0, 0);
        var button = tab.gameObject.AddComponent<Button>();
        button.targetGraphic = tab;
        // A child of the tab, so it stays above the page with it.
        var goblinPlate = Panel(tab.transform, "Goblin style", new Vector2(0, 61), new Vector2(250, 54), new Color32(91, 51, 139, 255));
        var goblinCaption = Label(goblinPlate.transform, "Goblins: Pixel", 26, 0, 0);
        var goblinButton = goblinPlate.gameObject.AddComponent<Button>();
        goblinButton.targetGraphic = goblinPlate;
        goblinButton.onClick.AddListener(() =>
        {
            pixelGoblins = !pixelGoblins;
            goblinCaption.text = pixelGoblins ? "Goblins: Pixel" : "Goblins: Painted";
            ApplyGoblins();
        });
        var reveals = gameObject.AddComponent<RarityRevealPreview>();
        reveals.Configure(previewRewards, font, tab.transform);
        void ShowPage()
        {
            if (rewardLoop != null)
            {
                StopCoroutine(rewardLoop);
                rewardLoop = null;
                ClearEffects();
                rewards.gameObject.SetActive(false);
            }
            flightPanel.gameObject.SetActive(page == 0);
            victory.SetActive(page == 1);
            gallery.gameObject.SetActive(page == 2);
            if (page == 4) rewardLoop = StartCoroutine(PreviewChoices(tab.transform));
            reveals.Show(page == 5);
            goblinPlate.gameObject.SetActive(page <= 1);
            // The reward pages build their own panel, goblins included, when first shown.
            ApplyGoblins();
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

    void ApplyGoblins()
    {
        foreach (var goblins in GetComponentsInChildren<VictoryFlightPreview>(true))
            goblins.UsePixelArt(pixelGoblins ? pixelFlights : null, pixelMaterial);
        foreach (var flight in flights)
            flight.material = pixelGoblins ? pixelMaterial : null;
        ShowFlightFrame(flightFrame);
    }

    System.Collections.IEnumerator PreviewChoices(Transform galleryTab)
    {
        if (!rewards)
        {
            // Build under an inactive parent, so the panel wakes up with all four cards.
            var staging = new GameObject("Staging");
            staging.SetActive(false);
            rewards = Instantiate(GameModeAssets.Load().marathonRewardPrefab, staging.transform);
            AddFourthCard();
            rewards.name = "Reward choices preview";
            // There is no live run to compare, and the gallery must not save preferences.
            rewards.compareAllToggle.gameObject.SetActive(false);
            foreach (var panel in rewards.previewPanels) panel.gameObject.SetActive(false);
            rewards.previewPanels = null;
            rewards.previewLabels = null;
            rewards.transform.SetParent(transform, false);
            Destroy(staging);
            ConfigureComparison();
        }
        rewards.gameObject.SetActive(true);
        var random = new System.Random();
        MarathonRewardUI.Pair[] options = null;
        while (true)
        {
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
            for (int i = 0; i < Slots; i++)
            {
                rewards.choices[i].interactable = false;
                rewards.cards[i].SetSelected(Wins(i));
                if (Wins(i) && i != RevealSlot) AddLayer(i, options[i], RewardVariantPreview.Layer.Back);
            }
            float duration = MarathonRewardEffect.Duration;
            for (int i = 0; impact && i < RevealSlot; i++)
            {
                if (!Wins(i)) continue;
                impacts[i] = RewardVariantImpact.Create(rewards.content, slots[i], (RewardVariantPreview.Style)i,
                    Tint(options[i].buff), Tint(options[i].debuff), Tier(options[i]),
                    requested == PlayAll ? .6f : 1);
                duration = Mathf.Max(duration, impacts[i].Duration);
            }
            dim = 0;
            dimmer = RewardVariantImpact.Layer(rewards.content, Vector2.zero, "Impact dim", mesh => RewardVariantImpactArt.Backdrop(mesh, dim));
            dimmer.transform.SetAsFirstSibling();
            fireworksScale = rewards.cards[1].transform.localScale;
            if (Wins(1)) fireworksSlot.SetAsLastSibling();
            for (int i = 0; i < Slots; i++)
                if (i != RevealSlot || !Wins(i)) AddLayer(i, options[i], RewardVariantPreview.Layer.Main);
            for (int i = 0; i < RevealSlot; i++)
                if (Wins(i)) AddLayer(i, options[i], RewardVariantPreview.Layer.Front);
            foreach (var hit in impacts) if (hit) hit.RaiseFront();
            if (Wins(RevealSlot))
            {
                var pair = options[RevealSlot];
                reveal = RewardRarityReveal.Create((RectTransform)rewards.cards[RevealSlot].transform, (RectTransform)rewards.transform, null,
                    Tint(pair.buff), Tint(pair.debuff), (int)MarathonRewardUI.Rarity(pair.buff), (int)MarathonRewardUI.Rarity(pair.debuff),
                    inPlace: requested == PlayAll);
                duration = Mathf.Max(duration, reveal.Duration);
            }

            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                SampleEffects(t);
                yield return null;
            }
            if (reveal) rewards.cards[RevealSlot].gameObject.SetActive(false);
            ClearEffects();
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
        bool winner = Wins(i);
        var style = (RewardVariantPreview.Style)i;
        if (layer == RewardVariantPreview.Layer.Main && (!winner || style == RewardVariantPreview.Style.Fireworks))
            originals[i] = MarathonRewardEffect.Create(rect, winner, top, bottom, tier);
        else
        {
            var variant = RewardVariantPreview.Create(rect, style, layer, top, bottom, tier);
            layers.Add(variant);
            layerSlots.Add(i);
            if (style != RewardVariantPreview.Style.Fireworks || layer != RewardVariantPreview.Layer.Back) return;
            // This card has its own holder; its backdrop still belongs under every card.
            variant.transform.SetParent(rewards.content, false);
            variant.rectTransform.anchoredPosition = slots[i];
            variant.transform.SetAsFirstSibling();
        }
    }

    readonly System.Collections.Generic.List<int> layerSlots = new(9);

    bool Wins(int i) => requested == PlayAll || requested == i;
    Color Tint(RunModifierSO modifier) => rewards.colors.GetRarity(MarathonRewardUI.Rarity(modifier));
    static int Tier(MarathonRewardUI.Pair pair) =>
        Mathf.Max((int)MarathonRewardUI.Rarity(pair.buff), (int)MarathonRewardUI.Rarity(pair.debuff));

    void SampleEffects(float time)
    {
        var offset = Vector2.zero;
        float zoom = 0, turn = 0;
        dim = 0;
        // Each variant keeps its own clock, so one card's hit-stop never holds up another.
        float Clock(int i) => Mathf.Min(MarathonRewardEffect.Duration, impacts[i] ? impacts[i].Now : time);
        for (int i = 0; i < Slots; i++)
        {
            if (!impacts[i]) continue;
            impacts[i].Sample(time);
            var kick = impacts[i].Camera;
            // Zoom in on the card rather than on the middle of the panel.
            offset += kick.offset - slots[i] * (rewards.content.localScale.x * kick.zoom);
            zoom += kick.zoom;
            turn += kick.turn;
            dim = Mathf.Max(dim, impacts[i].Dim);
        }
        for (int i = 0; i < Slots; i++) if (originals[i]) originals[i].Sample(Clock(i));
        if (impacts[1] && originals[1])
        {
            // The impact pass swirls the card in on itself, so the original steps aside until the blast.
            var card = rewards.cards[1].transform;
            float size = RewardVariantImpactArt.BurstScale(impacts[1].Now);
            if (card.gameObject.activeSelf) originals[1].transform.localScale = card.localScale *= size;
            else originals[1].transform.localScale = fireworksScale * size;
        }
        for (int i = 0; i < layers.Count; i++) layers[i].Sample(Clock(layerSlots[i]));
        if (reveal)
        {
            reveal.Sample(time);
            offset += reveal.Shake;
        }
        dimmer.SetVerticesDirty();
        MovePanel(offset, 1 + zoom, turn);
    }

    void MovePanel(Vector2 offset, float zoom, float turn)
    {
        var panel = (RectTransform)rewards.content.parent;
        panel.anchoredPosition = offset;
        panel.localScale = Vector3.one * zoom;
        panel.localRotation = Quaternion.Euler(0, 0, turn);
    }

    // The live panel has three cards. Copy the last one and list it everywhere the panel looks.
    void AddFourthCard()
    {
        var source = rewards.cards[2].transform;
        var copy = Instantiate(source.gameObject, source.parent).transform;
        copy.name = "Pair 4";
        copy.SetSiblingIndex(source.GetSiblingIndex() + 1);
        T[] Extend<T>(T[] list) where T : Component
        {
            if (list == null || list.Length != 3) return list;
            var longer = new T[4];
            list.CopyTo(longer, 0);
            if (list[2]) longer[3] = Twin(list[2].transform, source, copy).GetComponent<T>();
            return longer;
        }
        rewards.choices = Extend(rewards.choices);
        rewards.cards = Extend(rewards.cards);
        rewards.choiceLabels = Extend(rewards.choiceLabels);
        rewards.buffLabels = Extend(rewards.buffLabels);
        rewards.debuffLabels = Extend(rewards.debuffLabels);
        rewards.buffTitles = Extend(rewards.buffTitles);
        rewards.debuffTitles = Extend(rewards.debuffTitles);
        rewards.buffBackgrounds = Extend(rewards.buffBackgrounds);
        rewards.debuffBackgrounds = Extend(rewards.debuffBackgrounds);
        rewards.buffIcons = Extend(rewards.buffIcons);
        rewards.debuffIcons = Extend(rewards.debuffIcons);
        rewards.selectionOutlines = Extend(rewards.selectionOutlines);
    }

    static Transform Twin(Transform child, Transform source, Transform copy) =>
        child == source ? copy : Twin(child.parent, source, copy).GetChild(child.GetSiblingIndex());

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
        var options = new MarathonRewardUI.Pair[Slots];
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
        // Fit the wider four-column layout on narrow Game views as well.
        rewards.contentSize.x = 1700f;
        // Override confirmation only on the gallery clone. Normal selection, hover
        // and controller focus still come from the live Marathon card prefab.
        rewards.confirmButton.onClick = new Button.ButtonClickedEvent();
        rewards.confirmButton.onClick.AddListener(() => { if (requested < 0) requested = choice; });
        string[] names = { "Rune Gate", "Fireworks", "Twin Slash", "Rarity Reveal" };
        for (int i = 0; i < names.Length; i++)
        {
            int slot = i;
            rewards.choices[i].onClick.AddListener(() => choice = slot);
            float x = (i - 1.5f) * 440;
            slots[i] = new Vector2(x, -85);
            var card = (RectTransform)rewards.cards[i].transform;
            card.anchoredPosition = slots[i];
            if (i == 1)
            {
                // The live fireworks drift toward the panel's center line. Give this card
                // a line of its own, so the burst stays with the layers drawn around it.
                fireworksSlot = new GameObject("Fireworks slot", typeof(RectTransform)).GetComponent<RectTransform>();
                fireworksSlot.SetParent(card.parent, false);
                fireworksSlot.SetSiblingIndex(card.GetSiblingIndex());
                fireworksSlot.anchoredPosition = slots[i];
                card.SetParent(fireworksSlot, false);
                card.anchoredPosition = Vector2.zero;
            }
            var plate = Panel(rewards.content, names[i], new Vector2(x, 219), new Vector2(286, 49),
                new Color32(29, 15, 45, 230));
            plate.raycastTarget = false;
            Label(plate.transform, names[i], 29, 0, 0);
        }
        compareButton = ComparisonButton("Play All", -474, out _);
        compareButton.onClick.AddListener(() => { if (requested < 0) requested = PlayAll; });
        rarityButton = ComparisonButton("Rarity: Auto", -158, out var rarityLabel);
        rarityButton.onClick.AddListener(() =>
        {
            previewTier = previewTier == (int)RunModRarity.Legendary ? -1 : previewTier + 1;
            rarityLabel.text = previewTier < 0 ? "Rarity: Auto" : $"Rarity: {(RunModRarity)previewTier}";
            changeTier = true;
        });
        var keep = ComparisonButton("Hold Deal: Off", 158, out var caption);
        var impactButton = ComparisonButton("Impact: On", 474, out var impactLabel);
        impactButton.onClick.AddListener(() =>
        {
            impact = !impact; // applies from the next confirmation
            impactLabel.text = impact ? "Impact: On" : "Impact: Off";
        });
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
        // The reveal goes first: it borrowed its card from under the other layers.
        if (reveal) reveal.Release();
        reveal = null;
        for (int i = 0; i < originals.Length; i++)
        {
            if (originals[i]) originals[i].Release();
            originals[i] = null;
        }
        foreach (var layer in layers) layer.Release();
        layers.Clear();
        layerSlots.Clear();
        for (int i = 0; i < impacts.Length; i++)
        {
            if (impacts[i]) impacts[i].Release();
            impacts[i] = null;
        }
        if (dimmer)
        {
            dimmer.gameObject.SetActive(false);
            Destroy(dimmer.gameObject);
        }
        dimmer = null;
        MovePanel(Vector2.zero, 1, 0);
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
        flightFrame = frame;
        for (int i = 0; i < flights.Length; i++)
        {
            if (pixelGoblins) VictoryFlightPreview.ShowPixelFrame(flights[i], pixelFlights, i + 1, frame, false);
            else VictoryFlightPreview.ShowFrame(flights[i], flightPages, i + 1, frame, false);
        }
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
