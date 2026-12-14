using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class MonsterSelectUI : MonoBehaviour
{
    [Header("Roster")]
    public MonsterData[] roster;

    [Header("UI")]
    public Transform listParent;
    public Button itemButtonPrefab;
    public Image previewImage;
    public TMP_Text previewNameText;
    public TMP_Text previewDescriptionText;
    public TMP_Text previewStatsText;
    public TMP_Text counterText;
    public TMP_Text counterTextShadow;
    public Button startButton;
    public CurrencyUI currencyUI;

    [Header("Scroll List")]
    [SerializeField] ScrollRect listScrollRect;

    [Header("Preview Toggle")]
    public Button previewToggleButton;

    [Header("Monster Button Portrait")]
    public string portraitImageChildName = "MonsterIcon_Image";

    [Header("Monster Button Banner")]
    public string bannerImageChildName = "MonsterClassBackground_Image";
    public Sprite attackBannerSprite;
    public Sprite defenseBannerSprite;
    public Sprite healerBannerSprite;

    [Header("Counter Colors")]
    public Color counterValidColor = Color.green;
    public Color counterInvalidColor = Color.red;

    [Header("Selection Visuals")]
    [Range(0f, 1f)] public float selectedAlpha = 1f;
    [Range(0f, 1f)] public float deselectedAlpha = 0.9f;
    [Range(0f, 1f)] public float deselectedBannerMultiplier = 0.9f;

    MonsterData previewMonster;
    int previewSkinIndex = 0;
    UIImagePingPongAnimator previewAnimator;
    Sprite previewFrameA, previewFrameB;
    bool showPreviewDescription = true;

    [Header("Preview Unlock UI")]
    public Button previewUnlockButton;
    public TMP_Text previewUnlockCostText;
    public GameObject previewLockedImage;
    public TMP_Text eliteSkinText;

    readonly Dictionary<MonsterData, Button> buttons = new();
    readonly HashSet<MonsterData> selected = new();
    Coroutine listLayoutRebuildRoutine;

    const int MinSelect = 2;
    const int MaxSelect = 4;

    [Header("Audio")]
    public AudioClip selectSFX;
    public AudioClip hoverSFX;
    public AudioClip unlockSFX;
    public AudioClip errorSFX;

    void Awake()
    {
        TMPLabelShadow.EnsurePreview(previewNameText);
        TMPLabelShadow.EnsurePreview(previewDescriptionText);
        TMPLabelShadow.EnsurePreview(previewStatsText);
        ConfigureListScrollInput();
        ResolveEliteSkinText();
        SetEliteSkinTextVisible(false);

        if (previewToggleButton)
        {
            previewToggleButton.onClick.RemoveAllListeners();
            previewToggleButton.onClick.AddListener(TogglePreviewText);
        }

        ApplyPreviewTextVisibility();
        BuildList();
        SyncUnlockedMonsterAchievementProgress();

        var resolved = SelectedMonstersStore.ResolveFromRoster(roster);
        var sanitized = SanitizeSelection(resolved);

        if (sanitized.Count == 0)
        {
            sanitized = BuildDefaultUnlockedSelection();
            SelectedMonstersStore.Active = sanitized;
            SelectedMonstersStore.SaveNames(sanitized);
        }
        else
        {
            SelectedMonstersStore.Active = sanitized;
        }

        SyncFromStore();
        RefreshAllUI();
    }

    void OnEnable()
    {
        ConfigureListScrollInput();
        ResolveEliteSkinText();
        SyncFromStore();
        RefreshAllUI();
        ScheduleListLayoutRebuild();
    }

    void TogglePreviewText()
    {
        showPreviewDescription = !showPreviewDescription;
        ApplyPreviewTextVisibility();
    }

    void ApplyPreviewTextVisibility()
    {
        if (previewDescriptionText)
            previewDescriptionText.gameObject.SetActive(showPreviewDescription);

        if (previewStatsText)
            previewStatsText.gameObject.SetActive(!showPreviewDescription);
    }

    void BuildList()
    {
        if (!listParent || !itemButtonPrefab)
            return;

        for (int i = listParent.childCount - 1; i >= 0; i--)
            Destroy(listParent.GetChild(i).gameObject);
        buttons.Clear();

        if (roster == null)
        {
            RebuildListLayout();
            return;
        }

        foreach (var md in roster)
        {
            if (!md) continue;

            var btn = Instantiate(itemButtonPrefab, listParent);
            UIButtonTargetVisual.Ensure(btn.gameObject).useSelectionSoundPitch = true;
            UIButtonTargetVisual.Ensure(btn.gameObject)?.Configure(
                hoverSFX,
                UIButtonTargetVisual.ControllerArrowPlacement.Above,
                btn.transform);

            var view = btn.GetComponent<MonsterButtonView>();
            if (view)
            {
                if (view.nameText) view.nameText.text = md.monsterName;
                if (view.nameShadowText) view.nameShadowText.text = md.monsterName;
            }

            bool monsterUnlocked = UnlockStore.IsUnlocked(md);
            int displaySkin = monsterUnlocked ? MonsterSkinStore.GetValidSelected(md) : 0;

            if (view && view.portraitImage)
                view.portraitImage.sprite = MonsterSkinStore.GetPortrait(md, displaySkin);

            var lockedImgT = FindDeep(btn.transform, "Locked_Image");
            if (lockedImgT) lockedImgT.gameObject.SetActive(!monsterUnlocked);

            var unlockBtnT = FindDeep(btn.transform, "Unlock_Button");
            var unlockBtn = unlockBtnT ? unlockBtnT.GetComponent<Button>() : null;
            if (unlockBtnT) unlockBtnT.gameObject.SetActive(!monsterUnlocked);
            if (unlockBtn) UIButtonTargetVisual.Ensure(unlockBtn.gameObject)?.Configure(null, false, btn.transform);

            var captured = md;
            ApplyBanner(btn, md);

            btn.interactable = true;
            btn.onClick.AddListener(() =>
            {
                previewMonster = captured;

                previewSkinIndex = UnlockStore.IsUnlocked(captured)
                    ? MonsterSkinStore.GetValidSelected(captured)
                    : 0;

                ShowPreview(captured, previewSkinIndex);

                if (!UnlockStore.IsUnlocked(captured))
                {
                    if (AudioManager.I && errorSFX) AudioManager.I.PlaySFX(errorSFX);
                    return;
                }

                ToggleSelect(captured);
            });

            var costTextT = unlockBtnT ? FindDeep(unlockBtnT, "Cur_Text (TMP)") : null;
            var costText = costTextT ? costTextT.GetComponent<TMP_Text>() : null;
            if (costText) costText.text = TetrabeastsLocalization.LocalizeFormat("x{0}", md.unlockCost);

            if (unlockBtn)
            {
                unlockBtn.onClick.RemoveAllListeners();
                unlockBtn.onClick.AddListener(() =>
                {
                    if (DemoBuildGuardRails.TryBlockPurchase(errorSFX))
                        return;

                    if (CurrencyStore.Total < md.unlockCost)
                    {
                        if (AudioManager.I && errorSFX)
                            AudioManager.I.PlaySFX(errorSFX);
                        return;
                    }

                    CurrencyStore.Add(-md.unlockCost);
                    currencyUI?.Refresh();
                    bool wasLocked = !UnlockStore.IsUnlocked(md);
                    UnlockStore.Unlock(md);

                    if (wasLocked && PlayerProgress.I)
                    {
                        SyncUnlockedMonsterAchievementProgress();
                        PlayerProgress.I.AddRunInt(AchievementSystem.Stat.RunUnlockedAnyMonster, 1);
                    }

                    if (AudioManager.I && unlockSFX)
                        AudioManager.I.PlaySFX(unlockSFX);

                    if (lockedImgT) lockedImgT.gameObject.SetActive(false);
                    unlockBtnT.gameObject.SetActive(false);
                    btn.interactable = true;

                    previewMonster = md;
                    previewSkinIndex = MonsterSkinStore.GetValidSelected(md);
                    RefreshAllUI();
                    ShowPreview(md, previewSkinIndex);
                });
            }

            buttons[captured] = btn;
            SetupSkinButtons(btn, md);
            SetButtonHighlight(btn, false);
        }

        RebuildListLayout();
        ScheduleListLayoutRebuild();
        SyncUnlockedMonsterAchievementProgress();
    }

    void ScheduleListLayoutRebuild()
    {
        if (!isActiveAndEnabled)
            return;

        if (listLayoutRebuildRoutine != null)
            StopCoroutine(listLayoutRebuildRoutine);

        listLayoutRebuildRoutine = StartCoroutine(RebuildListLayoutNextFrame());
    }

    IEnumerator RebuildListLayoutNextFrame()
    {
        yield return null;
        RebuildListLayout();
        listLayoutRebuildRoutine = null;
    }

    void RebuildListLayout()
    {
        if (listParent is not RectTransform content)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        ResizeGridContentToChildren(content);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        var scroll = ResolveListScrollRect();
        if (!scroll)
            return;

        scroll.content = content;
        MenuScrollRectInput.Attach(scroll, gameObject, autoCenterSelected: true);
        if (scroll.transform is RectTransform scrollRectTransform)
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRectTransform);

        scroll.verticalNormalizedPosition = 1f;
        Canvas.ForceUpdateCanvases();
    }

    ScrollRect ResolveListScrollRect()
    {
        if (listScrollRect)
            return listScrollRect;

        if (listParent)
            listScrollRect = listParent.GetComponentInParent<ScrollRect>(true);

        return listScrollRect;
    }

    void ConfigureListScrollInput()
    {
        var scroll = ResolveListScrollRect();
        if (scroll)
            MenuScrollRectInput.Attach(scroll, gameObject, autoCenterSelected: true);
    }

    void ResizeGridContentToChildren(RectTransform content)
    {
        var grid = content.GetComponent<GridLayoutGroup>();
        if (!grid)
            return;

        int childCount = GetActiveChildCount(content);
        int columns = GetGridColumnCount(grid, content, childCount);
        int rows = childCount > 0 ? Mathf.CeilToInt(childCount / (float)columns) : 0;

        float contentHeight = grid.padding.top + grid.padding.bottom;
        if (rows > 0)
            contentHeight += (rows * grid.cellSize.y) + ((rows - 1) * grid.spacing.y);

        if (TryGetContentVisualBounds(content, out var bounds))
            contentHeight = Mathf.Max(contentHeight, -bounds.min.y + grid.padding.bottom);

        var scroll = ResolveListScrollRect();
        float viewportHeight = 0f;
        if (scroll && scroll.viewport)
            viewportHeight = scroll.viewport.rect.height;
        else if (content.parent is RectTransform parent)
            viewportHeight = parent.rect.height;

        contentHeight = Mathf.Max(contentHeight, viewportHeight);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
    }

    static bool TryGetContentVisualBounds(RectTransform content, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;
        var corners = new Vector3[4];
        var children = content.GetComponentsInChildren<RectTransform>(false);

        foreach (var child in children)
        {
            if (!child || child == content)
                continue;

            child.GetWorldCorners(corners);
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 localCorner = content.InverseTransformPoint(corners[i]);
                if (hasBounds)
                    bounds.Encapsulate(localCorner);
                else
                {
                    bounds = new Bounds(localCorner, Vector3.zero);
                    hasBounds = true;
                }
            }
        }

        return hasBounds;
    }

    static int GetActiveChildCount(RectTransform content)
    {
        int count = 0;
        for (int i = 0; i < content.childCount; i++)
        {
            if (content.GetChild(i).gameObject.activeSelf)
                count++;
        }

        return count;
    }

    static int GetGridColumnCount(GridLayoutGroup grid, RectTransform content, int childCount)
    {
        if (childCount <= 0)
            return 1;

        if (grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount)
            return Mathf.Max(1, grid.constraintCount);

        if (grid.constraint == GridLayoutGroup.Constraint.FixedRowCount)
        {
            int rows = Mathf.Max(1, grid.constraintCount);
            return Mathf.Max(1, Mathf.CeilToInt(childCount / (float)rows));
        }

        float width = content.rect.width;
        if (width <= 0f && content.parent is RectTransform parent)
            width = parent.rect.width;

        float stride = grid.cellSize.x + grid.spacing.x;
        if (width <= 0f || stride <= 0f)
            return Mathf.Max(1, grid.constraintCount);

        float availableWidth = Mathf.Max(0f, width - grid.padding.left - grid.padding.right);
        int columns = Mathf.FloorToInt((availableWidth + grid.spacing.x) / stride);
        return Mathf.Clamp(columns, 1, childCount);
    }

    void SyncUnlockedMonsterAchievementProgress()
    {
        if (roster == null || PlayerProgress.I == null)
            return;

        int unlockedCount = 0;
        for (int i = 0; i < roster.Length; i++)
        {
            var md = roster[i];
            if (md && UnlockStore.IsUnlocked(md))
                unlockedCount++;
        }

        PlayerProgress.I.SetLifetimeBestInt(AchievementSystem.Stat.MonstersUnlocked, unlockedCount);
    }

    void ToggleSelect(MonsterData md)
    {
        bool changed = false;

        if (selected.Contains(md))
        {
            selected.Remove(md);
            changed = true;
        }
        else
        {
            if (selected.Count < MaxSelect)
            {
                selected.Add(md);
                changed = true;
            }
            else
            {
                if (AudioManager.I && errorSFX)
                    AudioManager.I.PlaySFX(errorSFX);
                return;
            }
        }

        if (!changed)
            return;

        if (AudioManager.I && selectSFX)
            AudioManager.I.PlaySelectionSFX(selectSFX);

        SelectedMonstersStore.Active = new List<MonsterData>(selected);
        SelectedMonstersStore.SaveNames(SelectedMonstersStore.Active);

        RefreshAllUI();
        RefreshTitleMenuLoadoutUI();
    }

    List<MonsterData> BuildDefaultUnlockedSelection()
    {
        var outList = new List<MonsterData>();
        if (roster == null) return outList;

        for (int i = 0; i < roster.Length && outList.Count < MinSelect; i++)
        {
            var md = roster[i];
            if (md == null) continue;
            if (!UnlockStore.IsUnlocked(md)) continue;
            if (!outList.Contains(md)) outList.Add(md);
        }

        if (outList.Count < MinSelect)
        {
            for (int i = 0; i < roster.Length && outList.Count < MinSelect; i++)
            {
                var md = roster[i];
                if (md == null) continue;
                if (!outList.Contains(md)) outList.Add(md);
            }
        }

        return outList;
    }

    List<MonsterData> SanitizeSelection(List<MonsterData> input)
    {
        var outList = new List<MonsterData>();
        if (input == null) return outList;

        foreach (var md in input)
        {
            if (md == null) continue;
            if (!UnlockStore.IsUnlocked(md)) continue;
            if (outList.Contains(md)) continue;
            outList.Add(md);
            if (outList.Count >= MaxSelect) break;
        }

        if (outList.Count < MinSelect)
        {
            var defaults = BuildDefaultUnlockedSelection();
            foreach (var d in defaults)
            {
                if (outList.Count >= MinSelect) break;
                if (d != null && !outList.Contains(d)) outList.Add(d);
            }
        }

        return outList;
    }

    void SyncFromStore()
    {
        selected.Clear();
        if (SelectedMonstersStore.Active != null)
            foreach (var md in SelectedMonstersStore.Active)
                if (md != null) selected.Add(md);
    }

    public void RefreshAllUI()
    {
        foreach (var kv in buttons)
            SetButtonHighlight(kv.Value, selected.Contains(kv.Key));

        int count = selected.Count;
        bool validCount = count >= MinSelect && count <= MaxSelect;

        string counterStr = $"{count}/{MaxSelect}";

        if (counterText)
        {
            counterText.text = counterStr;
            counterText.color = validCount ? counterValidColor : counterInvalidColor;
        }

        if (counterTextShadow)
        {
            counterTextShadow.text = counterStr;
        }

        if (startButton)
            startButton.interactable = validCount;

        if (previewMonster != null)
            ShowPreview(previewMonster, previewSkinIndex);
        else
            ShowPreview(GetAnySelected());

        ApplyPreviewTextVisibility();

        foreach (var kv in buttons)
        {
            var view = kv.Value.GetComponent<MonsterButtonView>();
            bool monsterUnlocked = UnlockStore.IsUnlocked(kv.Key);
            int skin = monsterUnlocked ? MonsterSkinStore.GetValidSelected(kv.Key) : 0;

            if (view && view.portraitImage)
                view.portraitImage.sprite = MonsterSkinStore.GetPortrait(kv.Key, skin);

            ApplyVariantOpacity(kv.Value, kv.Key);
            ApplyVariantLockVisuals(kv.Value, kv.Key);
            ApplyBanner(kv.Value, kv.Key);
            ApplyLevelBadge(kv.Value, kv.Key);
        }
    }

    void ApplyLevelBadge(Button btn, MonsterData md)
    {
        if (!btn || !md) return;

        var view = btn.GetComponent<MonsterButtonView>();
        if (!view) return;

        bool unlocked = UnlockStore.IsUnlocked(md);
        int lvl = MonsterProgressStore.GetPermanentLevel(md.monsterName);

        if (view.levelBg)
        {
            view.levelBg.SetActive(view.LevelBgDefaultActive && unlocked);
        }

        string s = unlocked ? $"{lvl}" : "";

        if (view.levelText)
        {
            view.levelText.gameObject.SetActive(unlocked);
            view.levelText.text = s;
        }

        if (view.levelShadowText)
        {
            view.levelShadowText.gameObject.SetActive(unlocked);
            view.levelShadowText.text = s;
        }
    }

    MonsterData GetAnySelected()
    {
        foreach (var md in selected) return md;
        return null;
    }

    void ShowPreview(MonsterData md)
    {
        if (!md) { ClearPreview(); return; }

        int idx = UnlockStore.IsUnlocked(md) ? MonsterSkinStore.GetValidSelected(md) : 0;
        previewMonster = md;
        previewSkinIndex = idx;
        ShowPreview(md, idx);
    }

    void ShowPreview(MonsterData md, int skinIdx)
    {
        if (!md) { ClearPreview(); return; }

        if (!MonsterSkinStore.IsSkinAvailable(md, skinIdx))
            skinIdx = 0;

        previewMonster = md;
        previewSkinIndex = skinIdx;

        RefreshPreviewAnimation(md, skinIdx);

        if (previewNameText)
        {
            bool unlocked = UnlockStore.IsUnlocked(md);
            int lvl = MonsterProgressStore.GetPermanentLevel(md.monsterName);
            previewNameText.text = unlocked
                ? TetrabeastsLocalization.LocalizeFormat("{0}  Lv.{1}", md.monsterName, lvl)
                : md.monsterName;
        }

        if (previewDescriptionText)
            previewDescriptionText.text = BuildPreviewDescription(md);

        if (previewStatsText)
            previewStatsText.text = BuildPreviewStatsString(md);

        ApplyPreviewTextVisibility();
        SetupPreviewUnlockUI(md, skinIdx);
    }

    string BuildPreviewDescription(MonsterData md)
    {
        if (!md) return "";

        int lvl = MonsterProgressStore.GetPermanentLevel(md.monsterName);
        string passiveBlock = MonsterPassiveSystem.GetPassivePreviewBlock(md, lvl);
        string description = TetrabeastsLocalization.LocalizeText(md.monsterDescription);

        if (string.IsNullOrEmpty(passiveBlock))
            return description;

        return $"{description}\n\n{passiveBlock}";
    }

    string BuildPreviewStatsString(MonsterData md)
    {
        if (!md) return "";

        int lvl = MonsterProgressStore.GetPermanentLevel(md.monsterName);
        float xpInto = MonsterProgressStore.GetPermanentXpIntoLevel(md.monsterName);

        var baseStats = MonsterLeveling.GetLeveledStats(md, lvl);

        float attackBonus = ShopBuffEffects.MonsterAttackBonus;
        int hpLvl = ShopBuffStore.GetLevel(ShopBuffType.HpUp);
        int healLvl = ShopBuffStore.GetLevel(ShopBuffType.HealPower);

        float baseAttack = baseStats.attackPower;
        float baseMaxHp = baseStats.maxHealth;
        float baseHeal = baseStats.healAmount;
        float baseRange = baseStats.healRange;
        float baseSpeed = baseStats.healSpeed;
        float baseSpecial = baseStats.specialGaugeGain;

        float totalAttack = baseAttack + attackBonus;
        float totalMaxHp = baseMaxHp + (hpLvl * 5f);
        float totalHeal = (baseHeal > 0f) ? (baseHeal + (healLvl * 2f)) : 0f;

        string roleLine = TetrabeastsLocalization.LocalizeFormat("Role: {0}", TetrabeastsLocalization.LocalizeText(md.role.ToString()));
        string levelLine = TetrabeastsLocalization.LocalizeFormat("Level: {0}  ({1:0.#}/{2})", lvl, xpInto, MonsterLeveling.XpPerLevel);

        string hpLine = TetrabeastsLocalization.LocalizeFormat("Max HP: {0:0.#}  (+{1}) = {2:0.#}", baseMaxHp, hpLvl * 5, totalMaxHp);
        string atkLine = TetrabeastsLocalization.LocalizeFormat("Attack: {0:0.#}  (+{1:0.#}) = {2:0.#}", baseAttack, attackBonus, totalAttack);
        string specialLine = TetrabeastsLocalization.LocalizeFormat("Special Gain: {0:0.#}", baseSpecial);

        string healBlock;
        if (baseHeal > 0f)
        {
            healBlock =
                TetrabeastsLocalization.LocalizeFormat("Heal: {0:0.#}  (+{1}) = {2:0.#}", baseHeal, healLvl * 2, totalHeal) + "\n" +
                TetrabeastsLocalization.LocalizeFormat("Heal Range: {0:0.#}", baseRange) + "\n" +
                TetrabeastsLocalization.LocalizeFormat("Heal Speed: {0:0.#}s", baseSpeed);
        }
        else
        {
            healBlock = TetrabeastsLocalization.LocalizeText("Heal: -");
        }

        return
            TetrabeastsLocalization.LocalizeText("Base Stats + Shop Buff = Total Stats") + "\n" +
            $"{roleLine}\n" +
            $"{levelLine}\n" +
            $"{hpLine}\n" +
            $"{atkLine}\n" +
            $"{specialLine}\n" +
            $"{healBlock}";
    }

    void RefreshPreviewAnimation(MonsterData monster, int skinIndex)
    {
        if (!previewImage) return;
        var frameA = MonsterSkinStore.GetPortrait(monster, skinIndex);
        var frameB = MonsterSkinStore.GetAltPortrait(monster, skinIndex);
        if (!frameA) frameA = frameB;
        if (!frameB) frameB = frameA;
        // Ordinary text/selection refreshes should not keep restarting the loop.
        if (previewAnimator && previewFrameA == frameA && previewFrameB == frameB) return;
        if (!previewAnimator)
            previewAnimator = previewImage.GetComponent<UIImagePingPongAnimator>()
                ?? previewImage.gameObject.AddComponent<UIImagePingPongAnimator>();
        previewFrameA = frameA;
        previewFrameB = frameB;
        previewImage.sprite = frameA;
        previewAnimator.Configure(previewImage, new[] { frameA, frameB }, MonsterSkinStore.PortraitAnimationFramesPerSecond);
    }

    void ClearPreview()
    {
        if (previewAnimator)
            previewAnimator.Configure(previewImage, System.Array.Empty<Sprite>(), MonsterSkinStore.PortraitAnimationFramesPerSecond, false);
        previewFrameA = previewFrameB = null;
        if (previewImage) previewImage.sprite = null;
        if (previewNameText) previewNameText.text = "";
        if (previewDescriptionText) previewDescriptionText.text = "";
        if (previewStatsText) previewStatsText.text = "";
        SetEliteSkinTextVisible(false);
        ApplyPreviewTextVisibility();
    }

    void SetButtonHighlight(Button btn, bool on)
    {
        if (!btn) return;

        var frame = btn.transform.Find("Highlight")?.GetComponent<Image>();
        if (frame) frame.enabled = on;

        ApplySelectionAlpha(btn, on);
    }

    public void ConfirmAndClose()
    {
        if (selected.Count < MinSelect && roster != null)
        {
            for (int i = 0; i < roster.Length && selected.Count < MinSelect; i++)
            {
                var md = roster[i];
                if (md != null && !selected.Contains(md))
                    selected.Add(md);
            }
        }

        foreach (var md in selected)
        {
            int valid = MonsterSkinStore.GetValidSelected(md);
            MonsterSkinStore.SetSelectedAndLastValid(md, valid);
        }

        SelectedMonstersStore.Active = new List<MonsterData>(selected);
        SelectedMonstersStore.SaveNames(SelectedMonstersStore.Active);
        RefreshAllUI();
        RefreshTitleMenuLoadoutUI();
        UIPanelTransition.Hide(gameObject);
    }

    public bool TryCloseFromInput()
    {
        if (selected.Count < MinSelect)
        {
            if (AudioManager.I && errorSFX)
                AudioManager.I.PlaySFX(errorSFX);

            RefreshAllUI();
            return false;
        }

        ConfirmAndClose();
        return true;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (!root) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    Image GetPortraitImage(Button btn)
    {
        if (!btn) return null;

        var t = FindDeep(btn.transform, portraitImageChildName);
        return t ? t.GetComponent<Image>() : null;
    }

    void SetupSkinButtons(Button monsterBtn, MonsterData md)
    {
        for (int i = 0; i < MonsterSkinStore.MaxSkinSlots; i++)
        {
            int idx = i;

            var t = FindDeep(monsterBtn.transform, $"SkinVariant_Button{idx}");
            if (!t) continue;

            var b = t.GetComponent<Button>();
            if (b)
                b.onClick.RemoveAllListeners();

            bool available = MonsterSkinStore.IsSkinAvailable(md, idx);
            t.gameObject.SetActive(available);
            if (!available || !b) continue;

            UIButtonTargetVisual.Ensure(t.gameObject)?.Configure(null, true, monsterBtn.transform);

            var iconT = FindDeep(t, "Icon_Image");
            var icon = iconT ? iconT.GetComponent<Image>() : null;
            if (!icon)
            {
                // Support older prefab instances while retaining the button's
                // background graphic behind the skin thumbnail.
                icon = new GameObject("Icon_Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(t, false);
                icon.transform.SetAsFirstSibling();
                icon.rectTransform.anchorMin = Vector2.zero;
                icon.rectTransform.anchorMax = Vector2.one;
                icon.rectTransform.offsetMin = new Vector2(4, 4);
                icon.rectTransform.offsetMax = new Vector2(-4, -4);
            }
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            icon.sprite = MonsterSkinStore.GetPortrait(md, idx);
            icon.enabled = icon.sprite;
            var background = t.GetComponent<Image>();
            if (background) background.color = MonsterSkinStore.GetSkinButtonColor(md, idx);
            if (background is SkinButtonDiamondImage diamond)
            {
                var accents = md.skinButtonAccentColors;
                diamond.SetAccent(accents != null && idx < accents.Length && accents[idx].a > 0
                    ? accents[idx] : Color.Lerp(background.color, Color.white, .6f));
            }

            b.onClick.AddListener(() =>
            {
                previewMonster = md;
                previewSkinIndex = idx;
                ShowPreview(md, idx);

                if (UnlockStore.IsUnlocked(md) && MonsterSkinStore.IsUnlocked(md, idx))
                {
                    MonsterSkinStore.SetSelectedAndLastValid(md, idx);
                    RefreshAllUI();
                }
            });
        }

        ApplyVariantOpacity(monsterBtn, md);
        ApplyVariantLockVisuals(monsterBtn, md);
    }

    void ApplyVariantOpacity(Button monsterBtn, MonsterData md)
    {
        int committed = UnlockStore.IsUnlocked(md) ? MonsterSkinStore.GetValidSelected(md) : 0;

        for (int i = 0; i < MonsterSkinStore.MaxSkinSlots; i++)
        {
            var t = FindDeep(monsterBtn.transform, $"SkinVariant_Button{i}");
            if (!t) continue;

            bool available = MonsterSkinStore.IsSkinAvailable(md, i);
            t.gameObject.SetActive(available);
            if (!available) continue;

            var b = t.GetComponent<Button>();
            if (!b) continue;

            bool selected = (i == committed);
            if (t.TryGetComponent<SkinButtonDiamondImage>(out var diamond))
                diamond.SetTracing(selected && UnlockStore.IsUnlocked(md));
            var colors = b.colors;
            float a = selected ? 1f : 0.5f;
            var c = new Color(1f, 1f, 1f, a);
            colors.normalColor = c;
            colors.highlightedColor = c;
            colors.selectedColor = c;
            colors.pressedColor = c;
            b.colors = colors;
        }
    }

    void SetupPreviewUnlockUI(MonsterData md, int skinIdx)
    {
        ResolveEliteSkinText();

        if (!UnlockStore.IsUnlocked(md))
        {
            if (previewUnlockButton) previewUnlockButton.gameObject.SetActive(false);
            if (previewLockedImage) previewLockedImage.SetActive(true);
            if (previewUnlockCostText) previewUnlockCostText.text = "";
            SetEliteSkinTextVisible(false);
            return;
        }

        if (previewUnlockButton)
            previewUnlockButton.onClick.RemoveAllListeners();

        bool available = MonsterSkinStore.IsSkinAvailable(md, skinIdx);
        bool unlocked = available && MonsterSkinStore.IsUnlocked(md, skinIdx);
        bool lockedSkin = available && !unlocked && skinIdx > 0;
        bool lockedEliteSkin = lockedSkin && MonsterSkinStore.IsEliteSkin(md, skinIdx);
        bool showUnlock = lockedSkin && MonsterSkinStore.IsPurchasableSkin(md, skinIdx);

        if (previewUnlockButton)
            previewUnlockButton.gameObject.SetActive(showUnlock);

        if (previewLockedImage) previewLockedImage.SetActive(lockedSkin);
        SetEliteSkinTextVisible(lockedEliteSkin);

        if (previewUnlockCostText)
            previewUnlockCostText.text = "";

        if (!showUnlock || !previewUnlockButton) return;

        int cost = MonsterSkinStore.GetCost(md, skinIdx);
        if (previewUnlockCostText) previewUnlockCostText.text = TetrabeastsLocalization.LocalizeFormat("x{0}", cost);

        previewUnlockButton.onClick.RemoveAllListeners();
        previewUnlockButton.onClick.AddListener(() =>
        {
            if (DemoBuildGuardRails.TryBlockPurchase(errorSFX))
                return;

            if (CurrencyStore.Total < cost)
            {
                if (AudioManager.I && errorSFX) AudioManager.I.PlaySFX(errorSFX);
                return;
            }

            CurrencyStore.Add(-cost);
            currencyUI?.Refresh();
            bool wasUnlocked = MonsterSkinStore.IsUnlocked(md, skinIdx);
            MonsterSkinStore.Unlock(md, skinIdx);

            if (!wasUnlocked && PlayerProgress.I)
            {
                PlayerProgress.I.AddLifetimeInt(AchievementSystem.Stat.SkinsUnlocked, 1);
                PlayerProgress.I.AddRunInt(AchievementSystem.Stat.RunUnlockedAnySkin, 1);
            }

            MonsterSkinStore.SetSelectedAndLastValid(md, skinIdx);

            if (AudioManager.I && unlockSFX) AudioManager.I.PlaySFX(unlockSFX);

            RefreshAllUI();
            ShowPreview(md, skinIdx);
        });
    }

    void ResolveEliteSkinText()
    {
        if (eliteSkinText)
            return;

        Transform eliteTextTransform = FindDeep(transform, "EliteSkin_Text");
        if (eliteTextTransform)
            eliteSkinText = eliteTextTransform.GetComponent<TMP_Text>();
    }

    void SetEliteSkinTextVisible(bool visible)
    {
        if (eliteSkinText)
            eliteSkinText.gameObject.SetActive(visible);
    }

    void ApplyVariantLockVisuals(Button monsterBtn, MonsterData md)
    {
        for (int i = 0; i < MonsterSkinStore.MaxSkinSlots; i++)
        {
            var t = FindDeep(monsterBtn.transform, $"SkinVariant_Button{i}");
            if (!t) continue;

            bool available = MonsterSkinStore.IsSkinAvailable(md, i);
            t.gameObject.SetActive(available);
            if (!available) continue;

            bool unlocked = MonsterSkinStore.IsUnlocked(md, i);

            var lockT = FindDeep(t, "Locked_Image");
            if (lockT) lockT.gameObject.SetActive(!unlocked);
        }
    }

    MonsterRole ResolveRole(MonsterData md)
    {
        return md ? md.role : MonsterRole.Attack;
    }

    Sprite GetBannerSpriteForRole(MonsterRole role)
    {
        return role switch
        {
            MonsterRole.Attack => attackBannerSprite,
            MonsterRole.Defense => defenseBannerSprite,
            MonsterRole.Healer => healerBannerSprite,
            _ => null
        };
    }

    void ApplyBanner(Button btn, MonsterData md)
    {
        if (!btn) return;

        var bannerT = FindDeep(btn.transform, bannerImageChildName);
        if (!bannerT) return;

        var bannerImg = bannerT.GetComponent<Image>();
        if (!bannerImg) return;

        var sprite = GetBannerSpriteForRole(ResolveRole(md));
        if (sprite)
        {
            bannerImg.sprite = sprite;
            bannerImg.enabled = true;
        }
        else
        {
            bannerImg.enabled = false;
        }
    }

    Image GetBannerImage(Button btn)
    {
        if (!btn) return null;

        var t = FindDeep(btn.transform, bannerImageChildName);
        return t ? t.GetComponent<Image>() : null;
    }

    static void SetImageAlpha(Image img, float alpha)
    {
        if (!img) return;

        var c = img.color;
        c.a = Mathf.Clamp01(alpha);
        img.color = c;
    }

    void ApplySelectionAlpha(Button btn, bool selectedOn)
    {
        float a = selectedOn ? selectedAlpha : deselectedAlpha;

        SetImageAlpha(GetPortraitImage(btn), a);

        float bannerA = selectedOn ? selectedAlpha : (deselectedAlpha * deselectedBannerMultiplier);
        SetImageAlpha(GetBannerImage(btn), bannerA);
    }

    void RefreshTitleMenuLoadoutUI()
    {
        var titleMenu = FindFirstObjectByType<TitleMenuUI>(FindObjectsInactive.Include);
        if (titleMenu)
            titleMenu.RefreshSelectedLoadoutUI();
    }
}
