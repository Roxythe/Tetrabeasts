#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class MarathonUIPolishTests
{
    List<Object> temporary = new();
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Call(object target, string name) => target.GetType().GetMethod(name, Private).Invoke(target, null);

    [Test]
    public void CommanderIntroSkipHasItsOwnOffByDefaultToggle()
    {
        var panel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Panels/Volume_Panel.prefab")
            .GetComponent<VolumePanelUI>();
        Assert.IsNotNull(panel.skipCommanderIntroToggle);
        Assert.AreNotSame(panel.skipIntroToggle, panel.skipCommanderIntroToggle);
        Assert.IsFalse(panel.skipCommanderIntroToggle.isOn);
        string key = SettingsStore.KeySkipCommanderIntro;
        bool existed = PlayerPrefs.HasKey(key);
        int previous = PlayerPrefs.GetInt(key);
        try
        {
            PlayerPrefs.DeleteKey(key);
            Assert.IsFalse(SettingsStore.LoadSkipCommanderIntro());
            PlayerPrefs.SetInt(key, 1);
            Assert.IsTrue(SettingsStore.LoadSkipCommanderIntro());
        }
        finally
        {
            if (existed) PlayerPrefs.SetInt(key, previous);
            else PlayerPrefs.DeleteKey(key);
        }
    }

    [UnityTest]
    public IEnumerator RewardSelectionLockedTooltipsAndCursorFocusWorkWhilePaused()
    {
        yield return new EnterPlayMode();
        VerifyPausedInteractions();
        Cleanup();
        yield return null;
        yield return new ExitPlayMode();
    }

    // Create captured reward callbacks after EnterPlayMode's domain reload.
    void VerifyPausedInteractions()
    {
        temporary ??= new List<Object>();
        var canvas = new GameObject("UI test canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)); temporary.Add(canvas);
        var events = new GameObject("UI test events", typeof(EventSystem)); temporary.Add(events);
        var config = GameModeAssets.Load();
        Assert.IsNotNull(config);
        var rewards = Object.Instantiate(config.marathonRewardPrefab, canvas.transform);
        Assert.IsNotNull(rewards);
        var buff = ScriptableObject.CreateInstance<RunModifier>(); temporary.Add(buff);
        var debuff = ScriptableObject.CreateInstance<RunModifier>(); temporary.Add(debuff);
        Assert.IsNotNull(buff); Assert.IsNotNull(debuff);
        buff.displayName = "Test buff"; debuff.displayName = "Test debuff";
        buff.rarity = debuff.rarity = RunModRarity.Rare;
        buff.icon = config.boulderSprite; debuff.icon = config.boulderSprite;
        var pair = new MarathonRewardUI.Pair { buff = buff, debuff = debuff };
        int confirmations = 0;
        rewards.Show(3, new[] { pair, pair, pair }, (b, d) => { Assert.AreSame(buff, b); Assert.AreSame(debuff, d); confirmations++; });
        Time.timeScale = 0;
        Assert.IsFalse(rewards.confirmButton.interactable);
        Assert.AreSame(buff.icon, rewards.buffIcons[0].sprite);
        Assert.AreSame(debuff.icon, rewards.debuffIcons[0].sprite);
        Assert.AreEqual(rewards.colors.buffDescription, rewards.buffLabels[0].color);
        Assert.AreEqual(rewards.colors.debuffDescription, rewards.debuffLabels[0].color);
        Assert.AreEqual(rewards.colors.buffTitle, rewards.buffTitles[0].color);
        Assert.AreNotEqual(rewards.buffTitles[0].color, rewards.buffLabels[0].color);
        Assert.AreEqual(Color.black, rewards.buffTitles[0].GetComponent<TMPLabelShadow>().shadow.color);
        Assert.AreEqual(.82f, rewards.cards[1].GetComponent<CanvasGroup>().alpha);
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        var sourceField = typeof(UICursorController).GetField("s_targetInputSource", BindingFlags.Static | BindingFlags.NonPublic);
        var previousSource = sourceField.GetValue(null);
        try
        {
            sourceField.SetValue(null, UITargetInputSource.MousePointer);
            ExecuteEvents.Execute(rewards.choices[2].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(1f, rewards.cards[2].GetComponent<CanvasGroup>().alpha);
            ExecuteEvents.Execute(rewards.choices[2].gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.AreEqual(.82f, rewards.cards[2].GetComponent<CanvasGroup>().alpha);
        }
        finally { sourceField.SetValue(null, previousSource); }
        ExecuteEvents.Execute(rewards.choices[1].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Assert.IsTrue(rewards.confirmButton.interactable);
        Assert.IsTrue(rewards.cards[1].selectionAnimation.activeSelf);
        Assert.AreEqual(1f, rewards.cards[1].GetComponent<CanvasGroup>().alpha);
        Assert.IsFalse(rewards.selectionOutlines[1].enabled);
        Assert.IsFalse(rewards.selectionOutlines[0].enabled);
        Assert.AreEqual(MarathonRewardUI.RarityColor(RunModRarity.Rare), rewards.cards[1].rarityBorder.color, "Selection must preserve rarity.");
        ExecuteEvents.Execute(rewards.confirmButton.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Assert.AreEqual(1, confirmations);
        Assert.IsFalse(rewards.gameObject.activeSelf);
        buff.icon = null;
        rewards.Show(4, new[] { pair, pair, pair }, null);
        Assert.IsFalse(rewards.buffIcons[0].enabled, "Reused choices must clear missing icons.");
        Assert.IsFalse(rewards.selectionOutlines[1].enabled);
        Assert.IsFalse(rewards.cards[1].selectionAnimation.activeSelf);
        rewards.gameObject.SetActive(false);

        var menu = Object.Instantiate(config.modeMenuPrefab, canvas.transform);
        TetrabeastsLocalizedTextScanner.ScanNow();
        void CheckModeTitle(Button button)
        {
            var expected = button.GetComponentInChildren<TMPro.TMP_Text>().text;
            Assert.AreEqual(expected, menu.tooltipTitle.text);
            Assert.AreEqual(expected, menu.tooltipTitle.GetComponent<TMPLabelShadow>().shadow.text);
        }
        var overlay = menu.transform.Find("Panel/Mode Hover Background").GetComponent<RawImage>();
        Assert.AreEqual(0, overlay.transform.GetSiblingIndex());
        Assert.AreEqual(215, ((Color32)overlay.color).a);
        Assert.IsFalse(overlay.raycastTarget);
        ExecuteEvents.Execute(menu.standardButton.gameObject, pointer, ExecuteEvents.selectHandler);
        Assert.IsFalse(overlay.gameObject.activeSelf, "Initial menu focus must not count as hover.");
        void Advance(float seconds) => typeof(GameModeSelectionUI).GetMethod("AdvanceBackgroundFade", Private)
            .Invoke(menu, new object[] { seconds });
        void Enter(Button button) => ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        void Exit(Button button) => ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Enter(menu.standardButton);
        CheckModeTitle(menu.standardButton);
        Advance(.075f);
        Assert.AreEqual("StandardMode", overlay.texture.name);
        Assert.AreEqual(.5f, overlay.canvasRenderer.GetAlpha(), .01f);
        Advance(.1f);
        Exit(menu.standardButton);
        Enter(menu.chaosButton);
        CheckModeTitle(menu.chaosButton);
        Advance(.075f);
        var chaos = overlay.transform.parent.GetChild(1).GetComponent<RawImage>();
        Assert.AreEqual("ChaosMode", chaos.texture.name);
        float front = chaos.color.a * chaos.canvasRenderer.GetAlpha();
        float back = overlay.color.a * overlay.canvasRenderer.GetAlpha();
        Assert.AreEqual(215f / 255f, front + back * (1f - front), .01f);
        Exit(menu.chaosButton);
        // Reproduce a stretched tooltip inheriting the full prefab width as an extra delta.
        menu.tooltip.anchorMin = Vector2.zero;
        menu.tooltip.anchorMax = Vector2.right;
        menu.tooltip.sizeDelta = new Vector2(664, 200);
        Enter(menu.marathonButton);
        CheckModeTitle(menu.marathonButton);
        Assert.AreEqual(664f, menu.tooltip.rect.width, .01f);
        var body = menu.tooltipDescription;
        Assert.AreEqual(628f, body.rectTransform.rect.width, .01f);
        Assert.GreaterOrEqual(body.rectTransform.rect.height,
            body.GetPreferredValues(body.text, body.rectTransform.rect.width, Mathf.Infinity).y);
        Advance(.05f);
        var marathon = overlay.transform.parent.GetChild(2).GetComponent<RawImage>();
        Assert.AreEqual("MarathonMode", marathon.texture.name);
        Assert.IsTrue(overlay.gameObject.activeSelf && chaos.gameObject.activeSelf && marathon.gameObject.activeSelf);
        Advance(.2f);
        Assert.IsFalse(overlay.gameObject.activeSelf || chaos.gameObject.activeSelf);
        Exit(menu.marathonButton);
        Advance(.075f);
        Assert.AreEqual(.5f, marathon.canvasRenderer.GetAlpha(), .01f);
        Advance(.1f);
        Assert.IsFalse(marathon.gameObject.activeSelf);
        Assert.IsNotNull(menu.descriptions);
        menu.descriptions.marathon = "Custom editable Marathon description";
        menu.ShowTooltip(menu.marathonButton, "Old description");
        Assert.AreEqual(menu.descriptions.marathon, menu.tooltipDescription.text);
        Assert.IsTrue((menu.tooltipTitle.fontStyle & TMPro.FontStyles.Bold) != 0);
        Assert.IsNotNull(menu.tooltipTitle.GetComponent<TMPLabelShadow>());
        menu.chaosButton.interactable = false;
        ExecuteEvents.Execute(menu.chaosButton.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        Assert.IsTrue(menu.tooltip.gameObject.activeSelf);
        Assert.IsTrue(menu.tooltipLockNote.gameObject.activeSelf);
        Assert.AreEqual("Reach the final level in Standard to unlock this game mode.", menu.tooltipLockNote.text);
        var panel = (RectTransform)menu.tooltip.parent;
        Assert.AreEqual(panel.rect.width - 36f, menu.tooltip.rect.width, .01f);
        var button = (RectTransform)menu.chaosButton.transform;
        float buttonTop = button.anchoredPosition.y + button.rect.yMax;
        Assert.AreEqual(16f, menu.tooltip.anchoredPosition.y + menu.tooltip.rect.yMin - buttonTop, .01f);
        Assert.AreEqual(.65f, menu.tooltip.GetComponent<Image>().color.a, .01f);
        Assert.IsNotNull(menu.tooltip.GetComponent<TooltipBorder>());
        ExecuteEvents.Execute(menu.chaosButton.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        Assert.IsTrue(menu.gameObject.activeSelf, "Locked mode must not close or select.");
        ExecuteEvents.Execute(menu.chaosButton.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Assert.IsFalse(menu.tooltip.gameObject.activeSelf);
        ExecuteEvents.Execute(menu.standardButton.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        Assert.IsFalse(menu.tooltipLockNote.gameObject.activeSelf);

        var controller = new GameObject("Inactive cursor test controller"); controller.SetActive(false); temporary.Add(controller);
        var gc = controller.AddComponent<GameController>();
        var rewardFlag = typeof(GameController).GetField("marathonRewardActive", Private);
        rewardFlag.SetValue(gc, true);
        Assert.IsTrue((bool)Call(gc, "ShouldUseUICursorModeForCurrentState"));
        Cursor.lockState = CursorLockMode.Locked;
        Call(gc, "ApplyCursorModeForCurrentState");
        Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "Restoring focus during a reward must not lock the cursor.");
        Call(gc, "EnterGameplayCursorMode");
        Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "Deferred gameplay cursor callbacks cannot lock an open reward panel.");
        rewardFlag.SetValue(gc, false);
        Assert.IsFalse((bool)Call(gc, "ShouldUseUICursorModeForCurrentState"));
    }

    [TestCase("Assets/Prefabs/Panels/HighScore_Panel.prefab")]
    [TestCase("Assets/Resources/Prefabs/Panels/SteamLeaderboard_Panel.prefab")]
    public void LeaderboardModeTemplatesKeepCheckmarksClearOfLabels(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var menu = Object.Instantiate(prefab.GetComponentInChildren<TMPro.TMP_Dropdown>(true));
        temporary.Add(menu.gameObject);
        bool mainMenu = prefab.GetComponent<SteamLeaderboardUI>() != null;
        LeaderboardDropdownArt.Apply(menu, mainMenu);
        if (mainMenu) Assert.AreEqual(Color.white, menu.captionText.color);
        Assert.IsNotNull(menu.captionText.GetComponent<TMPLabelShadow>());
        var item = menu.template.GetComponentInChildren<Toggle>(true);
        var check = item.graphic.rectTransform;
        Assert.Less(check.anchoredPosition.x + check.rect.xMax, menu.itemText.rectTransform.offsetMin.x);
        Assert.AreEqual(3, menu.options.Count);
        Assert.GreaterOrEqual(menu.template.rect.height, ((RectTransform)item.transform).rect.height * menu.options.Count);
        using var mesh = new VertexHelper();
        item.gameObject.SetActive(true);
        menu.template.gameObject.SetActive(true);
        item.graphic.GetComponent<LeaderboardDropdownArt>().ModifyMesh(mesh);
        Assert.Greater(mesh.currentVertCount, 4);

        // Simulate TMP's active rows between clicking an option and closing the list.
        menu.template.gameObject.SetActive(false);
        menu.SetValueWithoutNotify(0);
        var rows = new Toggle[menu.options.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = Object.Instantiate(item, menu.transform);
            rows[i].SetIsOnWithoutNotify(i == 0);
        }
        int changes = 0;
        menu.onValueChanged.AddListener(_ => changes++);
        foreach (int next in new[] { 2, 1, 0 })
        {
            rows[next].isOn = true;
            menu.value = next;
            for (int i = 0; i < rows.Length; i++)
                Assert.AreEqual(i == next, rows[i].isOn, "Only the new selection should be checked during fade-out.");
        }
        Assert.AreEqual(3, changes);
    }

    [Test]
    public void GaugeSloshDeformsSurfaceAndKeepsLiquidInsideTheGauge()
    {
        var gauge = Object.Instantiate(GameModeAssets.Load().marathonGaugePrefab); temporary.Add(gauge.gameObject);
        gauge.Refresh(1, 0, 500);
        Assert.AreEqual(0f, gauge.gauge.normalizedValue);
        gauge.Refresh(1, 250, 500);
        Assert.Greater(gauge.liquidSlosh.WaveEnergy, 0f);
        float energy = gauge.liquidSlosh.WaveEnergy;
        gauge.Refresh(1, 250, 500);
        Assert.AreEqual(energy, gauge.liquidSlosh.WaveEnergy, "Repeated UI refreshes must not create new waves.");
        Canvas.ForceUpdateCanvases();
        var bounds = gauge.gauge.fillRect.rect;
        float top = Mathf.Lerp(bounds.yMin, bounds.yMax, 0.5f);
        using (var mesh = new VertexHelper())
        {
            var quad = new UIVertex[4];
            for (int i = 0; i < 4; i++) { quad[i] = UIVertex.simpleVert; }
            quad[0].position = new Vector3(bounds.xMin, bounds.yMin); quad[0].uv0 = Vector2.zero;
            quad[1].position = new Vector3(bounds.xMin, top); quad[1].uv0 = new Vector2(0, 0.5f);
            quad[2].position = new Vector3(bounds.xMax, top); quad[2].uv0 = new Vector2(1, 0.5f);
            quad[3].position = new Vector3(bounds.xMax, bounds.yMin); quad[3].uv0 = new Vector2(1, 0);
            mesh.AddUIVertexQuad(quad);
            gauge.liquidSlosh.ModifyMesh(mesh);
            Assert.Greater(mesh.currentVertCount, 4);
            float highest = float.MinValue, lowest = float.MaxValue;
            UIVertex vertex = default;
            for (int i = 1; i < mesh.currentVertCount; i += 2)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                highest = Mathf.Max(highest, vertex.position.y); lowest = Mathf.Min(lowest, vertex.position.y);
                Assert.That(vertex.position.y, Is.InRange(bounds.yMin, bounds.yMax));
            }
            Assert.Greater(highest - lowest, 1f, "Liquid surface should have an actual wave, not just a color animation.");
        }
        gauge.gameObject.SetActive(false);
        Assert.AreEqual(0f, gauge.liquidSlosh.WaveEnergy);
    }

    [Test]
    public void SavedPrefabsUseExistingGaugeArtworkAndButtonSounds()
    {
        var config = GameModeAssets.Load();
        var special = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SpecialGauge_UI.prefab");
        foreach (var name in new[] { "Border_Image", "GlassOverlay" })
        {
            var expected = System.Array.Find(special.GetComponentsInChildren<Image>(), i => i.name == name);
            Assert.AreSame(expected.sprite, config.marathonGaugePrefab.transform.Find(name).GetComponent<Image>().sprite);
        }
        foreach (var root in new[] { config.modeMenuPrefab.gameObject, config.marathonRewardPrefab.gameObject })
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                var sound = button.GetComponent<UIButtonSFX>();
                Assert.IsNotNull(sound, button.name);
                Assert.IsNotNull(sound.hoverClip, button.name);
            }
        Assert.IsNull(config.marathonGaugePrefab.levelLabel);
        var reward = config.marathonRewardPrefab;
        Assert.IsNotNull(reward.transform.Find("Panel/Panel Border"));
        foreach (var icon in reward.buffIcons)
        {
            Assert.AreEqual(1f, icon.color.a); Assert.IsTrue(icon.preserveAspect);
            Assert.IsNotNull(icon.transform.parent.Find("Icon Border"));
        }
        Assert.Greater(config.marathonGaugePrefab.horizontalOffset, 0);
        Assert.AreEqual(1f, config.marathonGaugePrefab.transform.Find("Background").GetComponent<Image>().color.a);
    }

    [TearDown]
    public void Cleanup()
    {
        Time.timeScale = 1f; Cursor.lockState = CursorLockMode.None;
        foreach (var item in temporary) if (item) Object.DestroyImmediate(item);
        temporary.Clear();
    }
}
#endif
