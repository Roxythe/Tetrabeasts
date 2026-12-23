using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

public class TitleMenuUI : MonoBehaviour
{
    [Header("Demo Build Guard Rails")]
    [SerializeField] bool demoBuildGuardRailsEnabled = false;
    [SerializeField, TextArea(2, 4)] string demoPurchaseBlockedMessage =
        "Purchases are disabled in the demo. Your earned progress will still carry into the full game.";

    [Header("Scenes")]
    public string gameplaySceneName = "GameplayScene";

    [Header("Panels (optional)")]
    public GameObject highScorePanel;
    public GameObject settingsPanel;
    public GameObject shopPanel;
    public GameObject helpPanel;
    public GameObject achievementPanel;
    public GameObject codexPanel;
    public HelpMenuUI helpMenuUI;
    public AchievementPanelUI achievementPanelUI;
    public CodexPanelUI codexPanelUI;
    public ShopPanelUI shopPanelUI;
    public VolumePanelUI volumePanelUI;
    public MonsterSelectUI monsterSelectPanel;
    public HighScoreUI highScoreUI;
    public SteamLeaderboardUI steamLeaderboardUI;
    public CharacterSelectUI characterSelectPanel;

    [SerializeField] CharacterSelectUI characterSelectUI;
    [SerializeField] MonsterSelectUI monsterSelectUI;

    [Header("Credits")]
    public GameObject creditsPanel;
    [SerializeField] Button creditsButton;
    [SerializeField] CreditsPanelUI creditsPanelUI;

    [Header("Steam Leaderboard")]
    [SerializeField] GameObject steamLeaderboardPanel;
    [SerializeField] GameObject steamLeaderboardPrefab;
    [SerializeField] Transform steamLeaderboardParent;

    [Header("Temp Run Buttons")]
    public Button continueRunButton;
    public Button deleteTempRunButton;
    [SerializeField] GameObject saveDataWarning;

    [Header("Locked While Temp Run Exists")]
    public Button characterSelectButton;
    public Button monsterSelectButton;
    public Button shopButton;

    [Header("Selected Commander UI")]
    public Transform selectedCommanderParent;
    public GameObject selectedCommanderPrefab;

    [Header("Selected Monsters UI")]
    public Transform selectedMonstersParent;
    public GameObject selectedMonsterIconPrefab;

    [Header("Selected Monster Role Backgrounds")]
    public Sprite attackRoleBackgroundSprite;
    public Sprite defenseRoleBackgroundSprite;
    public Sprite healerRoleBackgroundSprite;

    [Header("Tutorial Popups")]
    [SerializeField] TriggeredTutorialPopupController triggeredTutorialPopups;

    [Header("Pause While Panels Open?")]
    public bool pauseOnPanels = false;

    [Header("Defaults")]
    public PlayerCharacterData defaultCharacter;
    public MonsterData defaultA;
    public MonsterData defaultB;

    [Header("Audio (Title)")]
    public AudioClip titleBGM;
    [Range(0f, 1f)] public float titleBGMVolume = 0.5f;

    public AudioClip startGameSFX;
    public AudioClip uiClickSFX;
    public AudioClip uiHoverSFX;

    [Header("Cursor (Menu)")]
    public UICursorController uiCursorController;

    TitleStarDifficultyUI _starDifficultyUI;
    Coroutine _titleMusicStartCoroutine;
    readonly Dictionary<Selectable, Navigation> automaticNavigationScope = new();
    GameObject automaticNavigationRoot;
    GameObject lastNavigationRoot;
    Vector2 heldNavigationDirection;
    float nextNavigationTime;
    bool navigationRootPrimed;
    bool eventSystemNavigationSuppressed;

    const string TutorialIdFirstShopOpen = "title_shop_intro";
    const float NavigationRepeatDelay = 0.28f;
    const float NavigationRepeatInterval = 0.12f;
    const string SavedRunLockedMessage =
        "A saved run is waiting. Continue that run or delete the temp save before changing your commander, squad, or shop buffs.";
    const string DeleteTempRunWarningMessage =
    "Deleting the current temp run will permanently erase that saved run. After deleting it, you will be able to change your commander, monsters, and access the shop again. Continue?";


    public bool IsInitializing { get; private set; }
    void Awake()
    {
        IsInitializing = true;
        if (modeSelection) modeSelection.gameObject.SetActive(false);
    }

    System.Collections.IEnumerator Start()
    {
        try
        {
            ApplyDemoBuildGuardRailsSetting();
            UnlockDeferredDemoAchievementsIfRetail();

            // --- Character ---
            if (characterSelectUI && characterSelectUI.roster != null && characterSelectUI.roster.Length > 0)
            {
                var savedChar = SelectedCharacterStore.ResolveFromRoster(characterSelectUI.roster);
                if (savedChar != null && UnlockStore.IsUnlocked(savedChar))
                {
                    SelectedCharacterStore.Current = savedChar;
                }
                else
                {
                    var fallback = GetFirstUnlockedCharacter(characterSelectUI.roster) ?? defaultCharacter ?? characterSelectUI.roster[0];
                    SelectedCharacterStore.Current = fallback;
                    SelectedCharacterStore.Save(fallback); // Persist so first launch has a stable default
                }

                characterSelectUI.RefreshPreview();
            }

            if (LoadingScreen.IsVisible) yield return null;
            // --- Monsters (deck) ---
            if (monsterSelectUI && monsterSelectUI.roster != null && monsterSelectUI.roster.Length > 0)
            {
                var resolved = SelectedMonstersStore.ResolveFromRoster(monsterSelectUI.roster);
                var sanitized = SanitizeMonsterSelection(resolved, monsterSelectUI.roster);

                SelectedMonstersStore.Active = sanitized;
                SelectedMonstersStore.SaveNames(sanitized); // Persist sanitized defaults / locked removals

                monsterSelectUI.RefreshAllUI();
            }

            if (TryGetValidTempRun(out var tempRun))
                ApplyTempRunSelectionsToStores(tempRun);

            if (LoadingScreen.IsVisible) yield return null;
            RefreshSelectedLoadoutUI();
            if (LoadingScreen.IsVisible) yield return null;
            TetrabeastsLocalization.EnsureInitialized();

            ApplyDemoBuildGuardRailsSetting();
            UnlockDeferredDemoAchievementsIfRetail();

            SettingsStore.ApplySavedVolumesToAudio();

            StartTitleMusicWhenLoadingComplete();

            if (volumePanelUI && volumePanelUI.uiCursor)
                volumePanelUI.uiCursor.SetScale(SettingsStore.LoadCursorScale());

            // Setup cursor
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;

            if (LoadingScreen.IsVisible) yield return null;
            EnsureStarDifficultyUI();
            ResolveCreditsReferences();
            HideCreditsPanel(instant: true);
            RefreshTempRunUI();
            HideSteamLeaderboardIfUnavailable();
            RefreshSteamLeaderboardIfVisible();
            HookAllButtonsForSFX(); // Auto-hook all buttons under this menu for click/hover sounds
            yield return PrewarmTitlePanels();
            TetrabeastsFirstLaunchLanguagePrompt.ShowIfNeeded(transform);
        }
        finally { IsInitializing = false; }
    }

    void OnEnable()
    {
        if (!IsInitializing) HookAllButtonsForSFX();
    }

    void OnDisable()
    {
        if (_titleMusicStartCoroutine != null)
        {
            StopCoroutine(_titleMusicStartCoroutine);
            _titleMusicStartCoroutine = null;
        }

        RestoreAutomaticNavigationScope();
    }

    void StartTitleMusicWhenLoadingComplete()
    {
        // The loading screen owns the crossfade on a return from gameplay.
        // Do not pick another title track when it closes.
        if (LoadingScreen.IsSceneLoadRunning && AudioManager.I && AudioManager.I.TitleReturnPending)
            return;

        if (_titleMusicStartCoroutine != null)
            StopCoroutine(_titleMusicStartCoroutine);

        _titleMusicStartCoroutine = StartCoroutine(PlayTitleMusicWhenLoadingComplete());
    }

    System.Collections.IEnumerator PlayTitleMusicWhenLoadingComplete()
    {
        while (LoadingScreen.IsVisible)
            yield return null;

        _titleMusicStartCoroutine = null;

        if (AudioManager.I)
            AudioManager.I.PlayTitleMusic();
    }

    void ApplyDemoBuildGuardRailsSetting()
    {
        DemoBuildGuardRails.Configure(
            demoBuildGuardRailsEnabled,
            DemoBuildGuardRails.DefaultMaxCompletedLevel,
            demoPurchaseBlockedMessage);
    }

    void UnlockDeferredDemoAchievementsIfRetail()
    {
        if (DemoBuildGuardRails.IsDemoBuild || PlayerProgress.I == null)
            return;

        PlayerProgress.I.UnlockDeferredDemoAchievements();
        AchievementSystem.EvaluateStoredProgressForUnlocks();
        SteamAchievementService.Ensure().SyncPendingExternalUnlocks();
    }

    // --- Button hooks ---
    [SerializeField] GameModeSelectionUI modeSelection;
    public void OnStartGame()
    {
        if (IsMenuClickOnCooldown()) return;

        var assets = GameModeAssets.Load();
        if (!assets) { Debug.LogError("Game mode assets are missing."); return; }
        if (!modeSelection)
            EnsureModeSelectionInstance();
        if (!modeSelection) { Debug.LogError("Game mode menu is missing."); return; }
        modeSelection.Show(assets.standardLevelCount, mode =>
        {
            GameModeStore.Current = mode;
            StartSelectedGameMode();
        });
    }

    void StartSelectedGameMode()
    {
        if (TryGetValidTempRun(out _))
        {
            ShowConfirmationPopup(
                "Starting a new game will erase the saved run. Continue?",
                StartFreshGameFromTitle);
            return;
        }

        StartFreshGameFromTitle();
    }

    void StartFreshGameFromTitle()
    {
        TempRunSaveStore.Delete();

        // Stop title BGM
        if (AudioManager.I)
        {
            var clip = startGameSFX ? startGameSFX : AudioManager.I.sfxRestart;
            AudioManager.I.PlaySFX(clip);
            AudioManager.I.StopLevelMusic(); // Safe even if not playing level music
            AudioManager.I.StopMusic();      // Stops title music source
        }

        // Ensure character exists (and is unlocked) before loading Gameplay
        if (SelectedCharacterStore.Current == null || !UnlockStore.IsUnlocked(SelectedCharacterStore.Current))
        {
            PlayerCharacterData fallback = null;

            if (defaultCharacter != null && UnlockStore.IsUnlocked(defaultCharacter))
                fallback = defaultCharacter;
            else if (characterSelectPanel != null && characterSelectPanel.roster != null && characterSelectPanel.roster.Length > 0)
                fallback = GetFirstUnlockedCharacter(characterSelectPanel.roster) ?? characterSelectPanel.roster[0];
            else if (characterSelectUI != null && characterSelectUI.roster != null && characterSelectUI.roster.Length > 0)
                fallback = GetFirstUnlockedCharacter(characterSelectUI.roster) ?? characterSelectUI.roster[0];

            if (fallback != null)
            {
                SelectedCharacterStore.Current = fallback;
                SelectedCharacterStore.Save(fallback);
            }
            else
            {
                Debug.LogWarning("No character selected and no roster configured. Gameplay will use its own fallback if set.");
            }
        }

        // Ensure monster deck is valid, unlocked, and within [2 to 4].
        var rosterRef = (monsterSelectPanel && monsterSelectPanel.roster != null && monsterSelectPanel.roster.Length > 0)
            ? monsterSelectPanel.roster
            : (monsterSelectUI && monsterSelectUI.roster != null && monsterSelectUI.roster.Length > 0 ? monsterSelectUI.roster : null);

        SelectedMonstersStore.Active = SanitizeMonsterSelection(SelectedMonstersStore.Active, rosterRef);
        SelectedMonstersStore.SaveNames(SelectedMonstersStore.Active);
        TetrabeastsControls.SuppressMenuSubmit(0.35f);

        RunModsStore.ResetAll();

        LoadGameplayScene();
    }

    public void OnContinueRun()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!TryGetValidTempRun(out var tempRun))
        {
            RefreshTempRunUI();
            return;
        }

        ApplyTempRunSelectionsToStores(tempRun);
        TempRunSaveStore.PrepareResume();

        if (AudioManager.I)
        {
            var clip = startGameSFX ? startGameSFX : AudioManager.I.sfxRestart;
            AudioManager.I.PlaySFX(clip);
            AudioManager.I.StopLevelMusic();
            AudioManager.I.StopMusic();
        }

        if (!LoadGameplayScene())
            TempRunSaveStore.CancelPendingResume();
    }

    public void OnDeleteTempRun()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!TryGetValidTempRun(out _))
        {
            RefreshTempRunUI();
            return;
        }

        ShowConfirmationPopup(
            DeleteTempRunWarningMessage,
            ConfirmDeleteTempRun);
    }

    void ConfirmDeleteTempRun()
    {
        TempRunSaveStore.Delete();
        RunModsStore.ResetAll();
        RefreshTempRunUI();
        RefreshSelectedLoadoutUI();
        characterSelectUI?.RefreshPreview();
        monsterSelectUI?.RefreshAllUI();
        monsterSelectPanel?.RefreshAllUI();
        shopPanelUI?.RefreshAll();
    }

    public void OnToggleHighScore()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!highScorePanel) return;
        bool show = !UIPanelTransition.IsVisible(highScorePanel);

        if (show)
        {
            HighScoreManager.EnsureInitialized(10);
            highScoreUI?.ShowReadOnly();
            highScorePanel.transform.SetAsLastSibling();
        }

        UIPanelTransition.SetVisible(highScorePanel, show);
        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleSteamLeaderboard()
    {
        if (IsMenuClickOnCooldown()) return;

        TryToggleSteamLeaderboard();
    }

    public void OnToggleSelectCharacter()
    {
        if (IsMenuClickOnCooldown()) return;

        if (TryGetValidTempRun(out _))
        {
            ShowSavedRunLockedPopup();
            return;
        }

        if (!characterSelectPanel) return;

        var go = characterSelectPanel.gameObject;
        bool show = !UIPanelTransition.IsVisible(go);
        UIPanelTransition.SetVisible(go, show);

        if (show)
            characterSelectPanel.RefreshPreview();  // Show the currently stored pick

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleSelectMonster()
    {
        if (IsMenuClickOnCooldown()) return;

        if (TryGetValidTempRun(out _))
        {
            ShowSavedRunLockedPopup();
            return;
        }

        if (!monsterSelectPanel) return;

        var go = monsterSelectPanel.gameObject;
        bool show = !UIPanelTransition.IsVisible(go);
        UIPanelTransition.SetVisible(go, show);

        if (show)
            monsterSelectPanel.RefreshAllUI();

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleSettings()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!settingsPanel) return;
        bool show = !UIPanelTransition.IsVisible(settingsPanel);
        UIPanelTransition.SetVisible(settingsPanel, show);

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleShop()
    {
        if (IsMenuClickOnCooldown()) return;

        if (TryGetValidTempRun(out _))
        {
            ShowSavedRunLockedPopup();
            return;
        }

        if (!shopPanel) return;

        bool show = !UIPanelTransition.IsVisible(shopPanel);
        if (show)
            shopPanelUI?.ClaimWelcomePromptForShopButtonPress();

        UIPanelTransition.SetVisible(shopPanel, show);

        if (show)
        {
            shopPanelUI?.RefreshAll();
            shopPanelUI?.NotifyShopOpened();

            EnsureTriggeredTutorialPopups();
            if (triggeredTutorialPopups)
            {
                triggeredTutorialPopups.QueueShowOnce(
                    TutorialIdFirstShopOpen,
                    "Welcome to the the shop, here you can purchase permanent buffs to help improve your monster " +
                    "units or other aspects of battle. (Press [F] to Continue)",
                    TutorialPopupView.PopupAnchorPreset.Top,
                    popupAlpha: 1f,
                    pauseGameplay: false,
                    freezePieceGravity: false,
                    allowSkip: true,
                    highlightTarget: null,
                    highlightPadding: default);
            }
        }
        else
        {
            shopPanelUI?.NotifyShopClosed();
        }

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleHelp()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!helpPanel) return;

        bool show = !UIPanelTransition.IsVisible(helpPanel);
        UIPanelTransition.SetVisible(helpPanel, show);

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleAchievement()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!achievementPanel) return;

        bool show = !UIPanelTransition.IsVisible(achievementPanel);
        UIPanelTransition.SetVisible(achievementPanel, show);

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleCodex()
    {
        if (IsMenuClickOnCooldown()) return;

        if (!codexPanel) return;

        bool show = !UIPanelTransition.IsVisible(codexPanel);
        UIPanelTransition.SetVisible(codexPanel, show);

        if (show)
            codexPanelUI?.RebuildAll();

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
    }

    public void OnToggleCredits()
    {
        if (IsMenuClickOnCooldown()) return;

        ResolveCreditsReferences();

        if (!creditsPanel)
            return;

        bool show = !UIPanelTransition.IsVisible(creditsPanel);
        if (show)
        {
            creditsPanel.transform.SetAsLastSibling();
            creditsPanelUI?.Refresh();
        }

        UIPanelTransition.SetVisible(creditsPanel, show);
        SetPanelPause(show);

        if (show)
        {
            navigationRootPrimed = false;
            ClearCurrentSelection();
        }
    }

    public void OnCloseCredits()
    {
        if (IsMenuClickOnCooldown()) return;

        ResolveCreditsReferences();
        HideCreditsPanel();
    }

    public void OnQuitGame()
    {
        if (IsMenuClickOnCooldown()) return;

        PlayerProgress.I?.EndRun();

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
    Application.Quit();
#endif
    }

    public void DEV_ClearAchievementProgress()
    {
        if (PlayerProgress.I != null)
            PlayerProgress.I.DEV_ClearAllProgress();

        _starDifficultyUI?.RefreshNow();
    }

    public void DEV_ClearAllPrefsAndProgress()
    {
        // Wipe PlayerPrefs
        PlayerPrefs.DeleteAll();
        PlayerPrefsSaveScheduler.QueueSave();

        DEV_ClearAchievementProgress(); // Wipe achievement/stat file 

        LoadingScreen.LoadSceneAsync(SceneManager.GetActiveScene().name); // Reload to reflect cleared progress
    }

    public void DEV_TestAchievementToast()
    {
        AchievementToastManager.I?.DEV_ShowToast(AchievementSystem.Ach.Skins_10);
    }

    public void DEV_ResetAllMonsterXp()
    {
        MonsterProgressStore.ClearAll();

        RunMonsterProgress.BeginRun(SelectedMonstersStore.Active);

        // Refresh monster UI
        monsterSelectUI?.RefreshAllUI();
        monsterSelectPanel?.RefreshAllUI();
    }

    void EnsureStarDifficultyUI()
    {
        if (!_starDifficultyUI)
            _starDifficultyUI = GetComponentInChildren<TitleStarDifficultyUI>(true);

        if (!_starDifficultyUI)
        {
            Debug.LogWarning("TitleMenuUI: No TitleStarDifficultyUI found in children. Add one to your title canvas and wire its references in the inspector.");
            return;
        }

        _starDifficultyUI.Initialize();
    }

    // ESC closes panels
    void Update()
    {
        if (_prewarmingPanels) return;

        TetrabeastsControls.RefreshActiveInputProfile();

        GameObject root = GetCurrentNavigationRoot();
        bool rootChanged = root != lastNavigationRoot;
        if (rootChanged)
        {
            lastNavigationRoot = root;
            MenuScrollRectInput.AttachToScrollRects(root);
            navigationRootPrimed = false;
            ResetNavigationRepeat();
        }

        RefreshAutomaticNavigationScope(root);

        bool settingsHandledByVolumePanel = volumePanelUI && settingsPanel && UIPanelTransition.IsVisible(settingsPanel);
        if (rootChanged)
        {
            if (UINavigationUtility.ShouldKeepNavigationSelection)
            {
                if (!settingsHandledByVolumePanel)
                    RestoreNavigationRootSelectionIfNeeded(root);
            }
            else
            {
                ClearCurrentSelection();
            }
        }

        if (settingsHandledByVolumePanel)
            return;

        if (WasCancelPressedThisFrame() && TryCloseVisiblePanelFromCancelInput(root))
            return;

        if (TetrabeastsControls.WasPressed(TetrabeastsControlAction.MenuSubmit) &&
            UINavigationUtility.TrySubmitSelected())
            return;

        HandleSpatialNavigation(root);
    }

    void LateUpdate()
    {
        if (_prewarmingPanels) return;

        if (!UICursorController.IsButtonNavigationMode)
            return;

        GameObject root = GetCurrentNavigationRoot();
        if (root)
            UINavigationUtility.ReleasePointerHoverForNavigation(root, force: true);
    }

    void HandleSpatialNavigation(GameObject root)
    {
        if (!root)
            return;

        bool tabPressed = WasTabPressedThisFrame();
        bool navigationInput = tabPressed ||
            TetrabeastsControls.WasButtonNavigationPressedThisFrame() ||
            TetrabeastsControls.IsButtonNavigationHeld();

        if (!navigationInput)
        {
            ResetNavigationRepeat();
            return;
        }

        UINavigationUtility.BeginButtonNavigation(root);
        if (!navigationRootPrimed)
            navigationRootPrimed = true;

        var current = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (!UINavigationUtility.IsSelectionUsableInside(current, root))
        {
            SelectInitialNavigationTarget(root);
            ResetNavigationRepeat();
            return;
        }

        if (tabPressed)
        {
            UINavigationUtility.SelectNextInOrder(root, IsShiftHeld() ? -1 : 1);
            ResetNavigationRepeat();
            return;
        }

        if (!TryConsumeDirectionalNavigation(out Vector2 direction))
            return;

        UINavigationUtility.SelectInDirection(root, direction);
    }

    bool SelectInitialNavigationTarget(GameObject root)
    {
        if (!root)
            return false;

        if (root == gameObject)
            return UINavigationUtility.SelectFirstUsable(root, "New", "Game");

        if (root == creditsPanel)
            return UINavigationUtility.SelectFirstUsable(root, "Close", "Back", "Cancel");

        return UINavigationUtility.SelectFirstUsable(root);
    }

    void RestoreNavigationRootSelectionIfNeeded(GameObject root)
    {
        if (!root || !UINavigationUtility.ShouldKeepNavigationSelection)
            return;

        if (SelectInitialNavigationTarget(root))
            navigationRootPrimed = true;
    }

    static void ClearCurrentSelection()
    {
        if (EventSystem.current)
            EventSystem.current.SetSelectedGameObject(null);
    }

    GameObject GetCurrentNavigationRoot()
    {
        if (modeSelection && modeSelection.gameObject.activeInHierarchy) return modeSelection.gameObject;
        if (ConfirmationPopupUI.TryGetShowingRoot(out var popupRoot))
            return popupRoot;

        if (IsVisiblePanel(settingsPanel)) return settingsPanel;
        if (characterSelectPanel && IsVisiblePanel(characterSelectPanel.gameObject)) return characterSelectPanel.gameObject;
        if (monsterSelectPanel && IsVisiblePanel(monsterSelectPanel.gameObject)) return monsterSelectPanel.gameObject;
        if (IsVisiblePanel(shopPanel)) return shopPanel;
        if (IsVisiblePanel(helpPanel)) return helpPanel;
        if (IsVisiblePanel(achievementPanel)) return achievementPanel;
        if (IsVisiblePanel(codexPanel)) return codexPanel;
        if (IsVisiblePanel(creditsPanel)) return creditsPanel;
        if (IsVisiblePanel(highScorePanel)) return highScorePanel;

        return gameObject;
    }

    bool TryConsumeDirectionalNavigation(out Vector2 direction)
    {
        direction = UINavigationUtility.GetPrimaryDirection(TetrabeastsControls.GetButtonNavigationDirection());
        if (direction.sqrMagnitude < 0.5f)
        {
            ResetNavigationRepeat();
            return false;
        }

        float now = Time.unscaledTime;
        if (direction != heldNavigationDirection)
        {
            heldNavigationDirection = direction;
            nextNavigationTime = now + NavigationRepeatDelay;
            return true;
        }

        if (now < nextNavigationTime)
            return false;

        nextNavigationTime = now + NavigationRepeatInterval;
        return true;
    }

    void ResetNavigationRepeat()
    {
        heldNavigationDirection = Vector2.zero;
        nextNavigationTime = 0f;
    }

    void RefreshAutomaticNavigationScope(GameObject root)
    {
        if (root != automaticNavigationRoot)
        {
            RestoreAutomaticNavigationScope();
            automaticNavigationRoot = root;
            UINavigationUtility.SuppressEventSystemNavigation();
            eventSystemNavigationSuppressed = true;
        }

        UINavigationUtility.SuppressAutomaticNavigation(root, automaticNavigationScope);
    }

    void RestoreAutomaticNavigationScope()
    {
        UINavigationUtility.RestoreAutomaticNavigation(automaticNavigationScope);
        if (eventSystemNavigationSuppressed)
        {
            UINavigationUtility.RestoreEventSystemNavigation();
            eventSystemNavigationSuppressed = false;
        }

        automaticNavigationRoot = null;
    }

    bool TryCloseVisiblePanelFromCancelInput(GameObject root)
    {
        if (ConfirmationPopupUI.TryCancelShowingPopup())
            return true;

        if (creditsPanel && root == creditsPanel && UIPanelTransition.IsVisible(creditsPanel))
        {
            HideTitlePanel(creditsPanel);
            return true;
        }

        if (root && root != gameObject && TryPressPanelBackOrCloseButton(root))
        {
            NotifyShopPanelClosedIfNeeded(root);
            return true;
        }

        if (settingsPanel && UIPanelTransition.IsVisible(settingsPanel))
        {
            if (volumePanelUI)
                volumePanelUI.Close();
            else
                HideTitlePanel(settingsPanel);

            return true;
        }

        if (codexPanel && UIPanelTransition.IsVisible(codexPanel)) { HideTitlePanel(codexPanel); return true; }
        if (helpPanel && UIPanelTransition.IsVisible(helpPanel)) { HideTitlePanel(helpPanel); return true; }
        if (achievementPanel && UIPanelTransition.IsVisible(achievementPanel)) { HideTitlePanel(achievementPanel); return true; }
        if (shopPanel && UIPanelTransition.IsVisible(shopPanel)) { HideTitlePanel(shopPanel); return true; }
        if (creditsPanel && UIPanelTransition.IsVisible(creditsPanel)) { HideTitlePanel(creditsPanel); return true; }

        if (monsterSelectPanel && UIPanelTransition.IsVisible(monsterSelectPanel.gameObject))
        {
            if (monsterSelectPanel.TryCloseFromInput())
                SetPanelPause(false);

            return true;
        }

        if (characterSelectPanel && UIPanelTransition.IsVisible(characterSelectPanel.gameObject))
        {
            HideTitlePanel(characterSelectPanel.gameObject);
            return true;
        }

        if (highScorePanel && UIPanelTransition.IsVisible(highScorePanel)) { HideTitlePanel(highScorePanel); return true; }

        return false;
    }

    bool TryPressPanelBackOrCloseButton(GameObject root)
    {
        if (!root)
            return false;

        if (monsterSelectPanel && root == monsterSelectPanel.gameObject)
            return false;

        return UINavigationUtility.TryPressNamedButton(root, "Back", "Close", "Cancel");
    }

    // Menu buttons ignore clicks for a moment after any panel opens/closes, so a quick
    // double click can't close a panel and then hit the button that was underneath it.
    static bool IsMenuClickOnCooldown()
    {
        return UIInputCooldown.IsActive;
    }

    // --- First-open lag fix ---
    // The first time a panel is shown Unity runs Awake/OnEnable/Start for everything in it
    // (monster/commander lists get instantiated, settings builds its dropdowns, the mode menu
    // prefab gets spawned, layouts/text meshes get built). Doing that once here, while the
    // loading screen is still up and the panels are invisible, means the first real open is
    // as quick as every later one.
    bool _prewarmingPanels;

    System.Collections.IEnumerator PrewarmTitlePanels()
    {
        EnsureModeSelectionInstance();

        var panels = new List<GameObject>();
        AddPrewarmPanel(panels, shopPanel);
        AddPrewarmPanel(panels, monsterSelectPanel ? monsterSelectPanel.gameObject : null);
        AddPrewarmPanel(panels, monsterSelectUI ? monsterSelectUI.gameObject : null);
        AddPrewarmPanel(panels, characterSelectPanel ? characterSelectPanel.gameObject : null);
        AddPrewarmPanel(panels, characterSelectUI ? characterSelectUI.gameObject : null);
        AddPrewarmPanel(panels, settingsPanel);
        AddPrewarmPanel(panels, helpPanel);
        AddPrewarmPanel(panels, achievementPanel);
        AddPrewarmPanel(panels, codexPanel);
        AddPrewarmPanel(panels, highScorePanel);
        AddPrewarmPanel(panels, creditsPanel);
        AddPrewarmPanel(panels, modeSelection ? modeSelection.gameObject : null);

        if (panels.Count == 0)
            yield break;

        float savedTimeScale = Time.timeScale;
        var savedGroups = new List<(CanvasGroup group, float alpha, bool interactable, bool blocksRaycasts)>(panels.Count);
        _prewarmingPanels = true;

        try
        {
            foreach (var panel in panels)
            {
                var group = panel.GetComponent<CanvasGroup>();
                if (!group)
                    group = panel.AddComponent<CanvasGroup>();

                savedGroups.Add((group, group.alpha, group.interactable, group.blocksRaycasts));
                HidePrewarmGroup(group);

                panel.SetActive(true); // Awake + OnEnable run here

                // Some panels (settings) force their CanvasGroup visible in OnEnable.
                HidePrewarmGroup(group);
            }

            Canvas.ForceUpdateCanvases();

            // Stay alive one frame so child Start() calls and the first render-side rebuild happen now too.
            yield return null;

            foreach (var entry in savedGroups)
                if (entry.group) HidePrewarmGroup(entry.group);

            Canvas.ForceUpdateCanvases();
        }
        finally
        {
            for (int i = 0; i < panels.Count; i++)
            {
                var panel = panels[i];
                if (!panel)
                    continue;

                panel.SetActive(false);

                if (i < savedGroups.Count && savedGroups[i].group)
                {
                    var entry = savedGroups[i];
                    entry.group.alpha = entry.alpha;
                    entry.group.interactable = entry.interactable;
                    entry.group.blocksRaycasts = entry.blocksRaycasts;
                }
            }

            Time.timeScale = savedTimeScale;
            _prewarmingPanels = false;
            ClearCurrentSelection();
        }

        // Opening the monster/commander pickers re-reads the saved squad. If a temp run is
        // waiting, put its picks back so the title loadout still matches the saved run.
        if (TryGetValidTempRun(out var tempRun))
        {
            ApplyTempRunSelectionsToStores(tempRun);
            RefreshSelectedLoadoutUI();
        }

        UIInputCooldown.Clear();
    }

    static void AddPrewarmPanel(List<GameObject> panels, GameObject panel)
    {
        // Only panels that are hidden right now and have never been shown need warming.
        if (!panel || panel.activeSelf || panels.Contains(panel))
            return;

        if (panel.transform.parent && !panel.transform.parent.gameObject.activeInHierarchy)
            return;

        panels.Add(panel);
    }

    static void HidePrewarmGroup(CanvasGroup group)
    {
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    void EnsureModeSelectionInstance()
    {
        if (modeSelection)
            return;

        var assets = GameModeAssets.Load();
        if (!assets || !assets.modeMenuPrefab)
            return;

        var canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
        if (!canvas)
            return;

        modeSelection = Instantiate(assets.modeMenuPrefab, canvas.transform);
        modeSelection.gameObject.SetActive(false);
    }

    void HideTitlePanel(GameObject panel)
    {
        if (!panel)
            return;

        UIPanelTransition.Hide(panel);
        NotifyShopPanelClosedIfNeeded(panel);
        SetPanelPause(false);
    }

    void NotifyShopPanelClosedIfNeeded(GameObject panel)
    {
        if (panel == shopPanel)
            shopPanelUI?.NotifyShopClosed();
    }

    void SetPanelPause(bool paused)
    {
        if (pauseOnPanels)
            Time.timeScale = paused ? 0f : 1f;
    }

    void ResolveCreditsReferences()
    {
        if (!creditsPanel)
            creditsPanel = FindSceneGameObjectByName("Credits_Panel");

        if (!creditsButton)
        {
            var buttonObject = FindSceneGameObjectByName("Credits_Button");
            if (buttonObject)
                creditsButton = buttonObject.GetComponent<Button>();
        }

        if (!creditsPanelUI && creditsPanel)
            creditsPanelUI = creditsPanel.GetComponent<CreditsPanelUI>();

        if (!creditsPanelUI && creditsPanel)
            creditsPanelUI = creditsPanel.AddComponent<CreditsPanelUI>();

        if (creditsPanelUI)
            creditsPanelUI.ResolveReferences();

        if (creditsButton)
        {
            creditsButton.onClick.RemoveListener(OnToggleCredits);

            if (!HasPersistentCreditsToggle(creditsButton))
                creditsButton.onClick.AddListener(OnToggleCredits);
        }
    }

    bool HasPersistentCreditsToggle(Button button)
    {
        if (!button)
            return false;

        int count = button.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (button.onClick.GetPersistentTarget(i) == this &&
                button.onClick.GetPersistentMethodName(i) == nameof(OnToggleCredits))
                return true;
        }

        return false;
    }

    void HideCreditsPanel(bool instant = false)
    {
        if (!creditsPanel)
            return;

        UIPanelTransition.Hide(creditsPanel, instant);
        SetPanelPause(false);
    }

    static bool WasCancelPressedThisFrame()
    {
        return Input.GetKeyDown(KeyCode.Escape) ||
               TetrabeastsControls.WasPressed(TetrabeastsControlAction.MenuCancel);
    }

    static bool WasTabPressedThisFrame()
    {
        bool pressed = false;

#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        pressed |= keyboard != null && keyboard.tabKey.wasPressedThisFrame;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        pressed |= Input.GetKeyDown(KeyCode.Tab);
#endif

        return pressed;
    }

    static bool IsShiftHeld()
    {
        bool held = false;

#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        held |= keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        held |= Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif

        return held;
    }

    static bool IsVisiblePanel(GameObject panel)
    {
        return panel && UIPanelTransition.IsVisible(panel);
    }

    bool TryGetValidTempRun(out TempRunSaveStore.SaveData saveData)
    {
        saveData = null;

        if (!TempRunSaveStore.Exists())
            return false;

        if (TempRunSaveStore.TryLoad(out saveData) && saveData != null)
            return true;

        return false;
    }

    void ApplyTempRunSelectionsToStores(TempRunSaveStore.SaveData saveData)
    {
        if (saveData == null)
            return;

        var characterRoster = (characterSelectUI && characterSelectUI.roster != null && characterSelectUI.roster.Length > 0)
            ? characterSelectUI.roster
            : (characterSelectPanel ? characterSelectPanel.roster : null);

        if (!string.IsNullOrWhiteSpace(saveData.selectedCharacterName) && characterRoster != null)
        {
            for (int i = 0; i < characterRoster.Length; i++)
            {
                var candidate = characterRoster[i];
                if (!candidate || candidate.displayName != saveData.selectedCharacterName)
                    continue;

                SelectedCharacterStore.Current = candidate;
                SelectedCharacterStore.Save(candidate);
                break;
            }
        }

        var monsterRoster = (monsterSelectUI && monsterSelectUI.roster != null && monsterSelectUI.roster.Length > 0)
            ? monsterSelectUI.roster
            : (monsterSelectPanel ? monsterSelectPanel.roster : null);

        if (monsterRoster != null && saveData.selectedMonsterNames != null && saveData.selectedMonsterNames.Count > 0)
        {
            var restored = new List<MonsterData>();

            for (int i = 0; i < saveData.selectedMonsterNames.Count; i++)
            {
                string wantedName = saveData.selectedMonsterNames[i];
                if (string.IsNullOrWhiteSpace(wantedName))
                    continue;

                for (int j = 0; j < monsterRoster.Length; j++)
                {
                    var candidate = monsterRoster[j];
                    if (!candidate || candidate.monsterName != wantedName || restored.Contains(candidate))
                        continue;

                    restored.Add(candidate);
                    break;
                }
            }

            if (restored.Count > 0)
            {
                SelectedMonstersStore.Active = restored;
                SelectedMonstersStore.SaveNames(restored);
            }
        }
    }

    void RefreshTempRunUI()
    {
        bool hasTempRun = TryGetValidTempRun(out var saveData);
        if (hasTempRun)
            ApplyTempRunSelectionsToStores(saveData);

        EnsureSaveDataWarningReference();
        if (saveDataWarning)
            saveDataWarning.SetActive(hasTempRun);

        if (continueRunButton)
            continueRunButton.interactable = hasTempRun;

        if (deleteTempRunButton)
            deleteTempRunButton.interactable = hasTempRun;

        if (characterSelectButton)
            characterSelectButton.interactable = !hasTempRun;

        if (monsterSelectButton)
            monsterSelectButton.interactable = !hasTempRun;

        if (shopButton)
            shopButton.interactable = !hasTempRun;

        if (hasTempRun)
        {
            if (shopPanel)
            {
                UIPanelTransition.Hide(shopPanel, true);
                NotifyShopPanelClosedIfNeeded(shopPanel);
            }

            if (monsterSelectPanel) UIPanelTransition.Hide(monsterSelectPanel.gameObject, true);
            if (characterSelectPanel) UIPanelTransition.Hide(characterSelectPanel.gameObject, true);
        }
    }

    bool LoadGameplayScene()
    {
        if (!string.IsNullOrEmpty(gameplaySceneName))
        {
            TetrabeastsControls.SuppressMenuSubmit(0.35f);
            if (LoadingScreen.LoadSceneAsync(gameplaySceneName))
                return true;

            Debug.LogError("TitleMenuUI: failed to start loading gameplay scene.");
            return false;
        }

        Debug.LogError("TitleMenuUI: gameplaySceneName is empty.");
        return false;
    }

    void ShowSavedRunLockedPopup()
    {
        ShowAlertPopup(SavedRunLockedMessage);
    }

    void ShowConfirmationPopup(string body, System.Action onConfirm, System.Action onCancel = null)
    {
        var popup = ConfirmationPopupUI.FindOrCreate();
        if (popup)
        {
            popup.ShowConfirmation(body, onConfirm, onCancel ?? (() => { }), showWarningVisual: true);
            return;
        }

        onConfirm?.Invoke();
    }

    void ShowAlertPopup(string body)
    {
        var popup = ConfirmationPopupUI.FindOrCreate();
        if (popup)
        {
            popup.ShowAlert(body, showWarningVisual: true);
            return;
        }

        Debug.LogWarning(body);
    }

    PlayerCharacterData GetFirstUnlockedCharacter(PlayerCharacterData[] roster)
    {
        if (roster == null) return null;
        foreach (var c in roster)
            if (c != null && UnlockStore.IsUnlocked(c))
                return c;
        return null;
    }

    List<MonsterData> SanitizeMonsterSelection(List<MonsterData> resolved, MonsterData[] roster)
    {
        var outList = new List<MonsterData>();

        // Keep only unlocked, unique, and cap at 4.
        if (resolved != null)
        {
            foreach (var md in resolved)
            {
                if (md == null) continue;
                if (!UnlockStore.IsUnlocked(md)) continue;
                if (outList.Contains(md)) continue;
                outList.Add(md);
                if (outList.Count >= 4) break;
            }
        }

        // Ensure minimum of 2 selections.
        if (outList.Count < 2)
        {
            // Prefer configured defaults if unlocked
            if (defaultA != null && UnlockStore.IsUnlocked(defaultA) && !outList.Contains(defaultA))
                outList.Add(defaultA);
            if (outList.Count < 2 && defaultB != null && UnlockStore.IsUnlocked(defaultB) && !outList.Contains(defaultB))
                outList.Add(defaultB);

            // Fill remaining from roster in order (unlocked only)
            if (roster != null)
            {
                for (int i = 0; i < roster.Length && outList.Count < 2; i++)
                {
                    var md = roster[i];
                    if (md == null) continue;
                    if (!UnlockStore.IsUnlocked(md)) continue;
                    if (!outList.Contains(md)) outList.Add(md);
                }
            }
        }

        // If nothing is unlocked
        if (outList.Count < 2 && roster != null)
        {
            for (int i = 0; i < roster.Length && outList.Count < 2; i++)
            {
                var md = roster[i];
                if (md == null) continue;
                if (!outList.Contains(md)) outList.Add(md);
            }
        }

        return outList;
    }

    // --- SFX hooking ---
    void HookAllButtonsForSFX()
    {
        var buttons = GetComponentsInChildren<Button>(includeInactive: true);
        foreach (var b in buttons)
        {
            UIButtonTargetVisual.Ensure(b.gameObject);

            var hover = b.gameObject.GetComponent<global::UIButtonSFX>();
            if (!hover) hover = b.gameObject.AddComponent<global::UIButtonSFX>();
            hover.hoverClip = uiHoverSFX;
            hover.clickClip = uiClickSFX;
        }
    }

    // --- Selected Loadout UI ---

    public void RefreshSelectedLoadoutUI()
    {
        RefreshSelectedCommanderUI();
        RefreshSelectedMonstersUI();
        RefreshSteamLeaderboardIfVisible();
    }

    bool TryToggleSteamLeaderboard()
    {
        if (!IsSteamLeaderboardAvailable())
        {
            HideSteamLeaderboardIfUnavailable();
            if (pauseOnPanels) Time.timeScale = 1f;
            return false;
        }

        var leaderboard = EnsureSteamLeaderboardUI();
        if (!leaderboard)
            return false;

        var panel = steamLeaderboardPanel ? steamLeaderboardPanel : leaderboard.gameObject;
        bool show = !UIPanelTransition.IsVisible(panel);

        if (highScorePanel && UIPanelTransition.IsVisible(highScorePanel))
            UIPanelTransition.Hide(highScorePanel);

        UIPanelTransition.SetVisible(panel, show);

        if (show)
        {
            leaderboard.SetCommanderRoster(GetCommanderRosterForLeaderboard());
            leaderboard.RefreshLeaderboard();
        }

        if (pauseOnPanels) Time.timeScale = show ? 0f : 1f;
        return true;
    }

    SteamLeaderboardUI EnsureSteamLeaderboardUI()
    {
        if (!steamLeaderboardUI)
            steamLeaderboardUI = FindFirstObjectByType<SteamLeaderboardUI>(FindObjectsInactive.Include);

        if (steamLeaderboardUI)
        {
            if (!steamLeaderboardPanel)
                steamLeaderboardPanel = steamLeaderboardUI.gameObject;

            return steamLeaderboardUI;
        }

        var prefab = steamLeaderboardPrefab;
        if (!prefab)
            prefab = Resources.Load<GameObject>("Prefabs/Panels/SteamLeaderboard_Panel");

        if (!prefab)
            prefab = Resources.Load<GameObject>("UI/SteamLeaderboard_Panel");

        if (!prefab)
            return null;

        var parent = steamLeaderboardParent ? steamLeaderboardParent : transform;
        var instance = Instantiate(prefab, parent);
        instance.name = prefab.name;
        UIPanelTransition.Hide(instance, true);

        steamLeaderboardPanel = instance;
        steamLeaderboardUI = instance.GetComponentInChildren<SteamLeaderboardUI>(true);
        return steamLeaderboardUI;
    }

    void RefreshSteamLeaderboardIfVisible()
    {
        if (!IsSteamLeaderboardAvailable())
        {
            HideSteamLeaderboardIfUnavailable();
            return;
        }

        if (!steamLeaderboardUI)
            steamLeaderboardUI = FindFirstObjectByType<SteamLeaderboardUI>(FindObjectsInactive.Include);

        if (!steamLeaderboardUI || !steamLeaderboardUI.gameObject.activeInHierarchy)
            return;

        steamLeaderboardUI.SetCommanderRoster(GetCommanderRosterForLeaderboard());
        steamLeaderboardUI.RefreshLeaderboard();
    }

    bool IsSteamLeaderboardAvailable()
    {
        var service = SteamLeaderboardService.Ensure();
        return service && service.IsAvailable;
    }

    void HideSteamLeaderboardIfUnavailable()
    {
        if (IsSteamLeaderboardAvailable())
            return;

        GameObject panel = steamLeaderboardPanel ? steamLeaderboardPanel : (steamLeaderboardUI ? steamLeaderboardUI.gameObject : null);
        if (panel)
            UIPanelTransition.Hide(panel, true);
    }

    PlayerCharacterData[] GetCommanderRosterForLeaderboard()
    {
        if (characterSelectUI && characterSelectUI.roster != null && characterSelectUI.roster.Length > 0)
            return characterSelectUI.roster;

        if (characterSelectPanel && characterSelectPanel.roster != null && characterSelectPanel.roster.Length > 0)
            return characterSelectPanel.roster;

        return null;
    }

    void RefreshSelectedCommanderUI()
    {
        if (!selectedCommanderParent || !selectedCommanderPrefab)
            return;

        for (int i = selectedCommanderParent.childCount - 1; i >= 0; i--)
            Destroy(selectedCommanderParent.GetChild(i).gameObject);

        var current = SelectedCharacterStore.Current;
        if (!current)
            return;

        var entry = Instantiate(selectedCommanderPrefab, selectedCommanderParent);
        entry.GetComponent<CommanderCompletionBadge>()?.Bind(current);
        var refs = entry.GetComponent<CommanderIconUIRefs>();

        if (!refs)
        {
            Debug.LogWarning("Selected commander prefab is missing CommanderIconUIRefs.", entry);
            return;
        }

        if (refs.iconImage)
            refs.iconImage.sprite = current.portrait;

        if (refs.borderImage)
            CommanderBorderFrameStore.ApplyToImage(refs.borderImage, current);
    }

    void RefreshSelectedMonstersUI()
    {
        if (!selectedMonstersParent || !selectedMonsterIconPrefab)
            return;

        for (int i = selectedMonstersParent.childCount - 1; i >= 0; i--)
            Destroy(selectedMonstersParent.GetChild(i).gameObject);

        if (SelectedMonstersStore.Active == null)
            return;

        foreach (var monster in SelectedMonstersStore.Active)
        {
            if (!monster)
                continue;

            var entry = Instantiate(selectedMonsterIconPrefab, selectedMonstersParent);
            var refs = entry.GetComponent<MonsterIconUIRefs>();

            if (!refs)
            {
                Debug.LogWarning("Selected monster prefab is missing MonsterIconUIRefs.", entry);
                continue;
            }

            int skinIndex = MonsterSkinStore.GetValidSelected(monster);
            refs.BindLabels(monster);

            if (refs.iconImage)
                refs.iconImage.sprite = MonsterSkinStore.GetPortrait(monster, skinIndex);

            if (refs.roleBackgroundImage)
            {
                var roleSprite = GetRoleBackgroundSprite(monster.role);
                refs.roleBackgroundImage.sprite = roleSprite;
                refs.roleBackgroundImage.enabled = roleSprite != null;
            }
        }
    }

    Sprite GetRoleBackgroundSprite(MonsterRole role)
    {
        return role switch
        {
            MonsterRole.Attack => attackRoleBackgroundSprite,
            MonsterRole.Defense => defenseRoleBackgroundSprite,
            MonsterRole.Healer => healerRoleBackgroundSprite,
            _ => null
        };
    }

    // --- Helper Functions ---
    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) return;

        RefreshTempRunUI();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); // Clear any leftover hardware cursor

        if (uiCursorController)
            uiCursorController.SetVisible(true);
    }

    void EnsureSaveDataWarningReference()
    {
        if (saveDataWarning)
            return;

        saveDataWarning = FindSceneGameObjectByName("Save Data Warning");
    }

    GameObject FindSceneGameObjectByName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        var transforms = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < transforms.Length; i++)
        {
            var candidate = transforms[i];
            if (!candidate ||
                candidate.gameObject.scene != gameObject.scene ||
                candidate.name != objectName)
                continue;

            return candidate.gameObject;
        }

        return null;
    }

    void EnsureTriggeredTutorialPopups()
    {
        if (!triggeredTutorialPopups)
            triggeredTutorialPopups = FindFirstObjectByType<TriggeredTutorialPopupController>(FindObjectsInactive.Include);
    }

}
