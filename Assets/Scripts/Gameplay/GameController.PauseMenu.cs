using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Part of GameController, split out of GameController.cs with no behavior change.
// Fields still live in GameController.cs; only methods moved here.
public partial class GameController
{
    // ================ Pause Menu Button Functions ===================

    void RefreshPauseMenuNavigation()
    {
        if (IsPauseMenuInputLocked())
        {
            DisablePauseMenuNavigation();
            return;
        }

        GameObject root = GetCurrentPauseNavigationRoot();
        if (!root)
        {
            DisablePauseMenuNavigation();
            return;
        }

        if (!pauseMenuNavigator)
            pauseMenuNavigator = ScopedMenuNavigator.Attach(pausePanel, root);

        if (!pauseMenuNavigator)
            return;

        pauseMenuNavigator.enabled = true;
        pauseMenuNavigator.SetNavigationRoot(root);
    }

    void DisablePauseMenuNavigation()
    {
        if (pauseMenuNavigator)
            pauseMenuNavigator.enabled = false;
    }

    GameObject GetCurrentPauseNavigationRoot()
    {
        if (!isPaused || !pausePanel || !UIPanelTransition.IsVisible(pausePanel))
            return null;

        if (IsPauseMenuInputLocked())
            return null;

        if (ConfirmationPopupUI.TryGetShowingRoot(out var popupRoot))
            return popupRoot;

        if (volumePanelInPause && UIPanelTransition.IsVisible(volumePanelInPause.gameObject))
            return null;

        if (gameplayStatsPanelUI && gameplayStatsPanelUI.IsVisible)
            return gameplayStatsPanelUI.gameObject;

        if (helpPanelRoot && UIPanelTransition.IsVisible(helpPanelRoot))
            return helpPanelRoot;

        if (runModsPanelRoot && UIPanelTransition.IsVisible(runModsPanelRoot))
            return runModsPanelUI && runModsPanelUI.OpenDetailsRoot ? runModsPanelUI.OpenDetailsRoot : runModsPanelRoot;

        return pausePanel;
    }

    bool IsPauseMenuInputLocked()
    {
        if (IsPanelTransitioning(pausePanel))
            return true;

        if (IsPanelTransitioning(helpPanelRoot))
            return true;

        if (IsPanelTransitioning(runModsPanelRoot))
            return true;

        if (volumePanelInPause && IsPanelTransitioning(volumePanelInPause.gameObject))
            return true;

        if (gameplayStatsPanelUI && IsPanelTransitioning(gameplayStatsPanelUI.gameObject))
            return true;

        return false;
    }

    static bool IsPanelTransitioning(GameObject panel)
    {
        return panel && UIPanelTransition.IsPanelTransitioning(panel);
    }

    bool HandlePauseMenuCancelInput()
    {
        if (IsPauseMenuInputLocked())
            return false;

        if (!TetrabeastsControls.WasPressed(TetrabeastsControlAction.MenuCancel))
            return false;

        if (ConfirmationPopupUI.TryCancelShowingPopup())
            return true;

        if (volumePanelInPause && UIPanelTransition.IsVisible(volumePanelInPause.gameObject))
            return false;

        if (gameplayStatsPanelUI && gameplayStatsPanelUI.IsVisible)
        {
            gameplayStatsPanelUI.Close();
            RefreshPauseMenuNavigation();
            return true;
        }

        if (helpPanelRoot && UIPanelTransition.IsVisible(helpPanelRoot))
        {
            UIPanelTransition.Hide(helpPanelRoot);
            RefreshPauseMenuNavigation();
            return true;
        }

        if (runModsPanelRoot && UIPanelTransition.IsVisible(runModsPanelRoot))
        {
            if (!runModsPanelUI || !runModsPanelUI.CloseDetails()) UIPanelTransition.Hide(runModsPanelRoot);
            RefreshPauseMenuNavigation();
            return true;
        }

        ResumeGame();
        EnterGameplayCursorMode();
        return true;
    }

    public void PauseGame()
    {
        if (gameOver || (!marathonTransitionActive && (levelWon || _levelStartBlocked))) return;
        if (isPaused || IsPauseMenuInputLocked()) return;

        isPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;  // Pause SFX/music globally
        if (marathonTransitionActive) SetMarathonPresentationPaused(true);

        if (AudioManager.I) AudioManager.I.PlayPauseMusic(forcePauseMain: _focusPausePending);
        if (pausePanel) UIPanelTransition.Show(pausePanel);
        RefreshPauseMenuNavigation();

        NotifyTutorialGameplayEvent(TutorialGameplayEvent.PauseOpened);

        EnterUICursorMode();
        StartCoroutine(ReapplyUICursorNextFrame());
    }

    public void RestartGame()
    {
        if (IsPauseMenuInputLocked()) return;

        if (ShouldWarnBeforeDiscardingCurrentRun())
        {
            ShowConfirmationPopup(
                "Restarting will treat this run as a loss. The current temp save will be erased and this run will not be saved. Continue?",
                RestartGameAfterDiscardingTempRun);
            return;
        }

        RestartGameAfterDiscardingTempRun();
    }

    void RestartGameAfterDiscardingTempRun()
    {
        ClearTempRunCheckpoint();

        // If still on level 1 (no run XP earned yet), restart immediately
        if (currentLevel == 0)
        {
            DoRestartGameNow();
            RunMonsterProgress.BeginRun(GetActiveMonsterRoster());
            return;
        }

        // Treat restart like a loss
        if (xpAwardUI && RunMonsterProgress.RunActive)
        {
            OpenXpUiMode();

            if (AudioManager.I) AudioManager.I.PlayIntermissionLoseMusic();

            xpAwardUI.ShowRunEndCommit(
                GetActiveMonsterRoster(),
                GetRunEndXpConversionFraction(HasReachedSuccessfulRunEnd()),
                () =>
                {
                    CloseXpUiMode();
                    DoRestartGameNow();

                    // New run starts from updated permanent progression
                    RunMonsterProgress.BeginRun(GetActiveMonsterRoster());
                });

            return;
        }

        DoRestartGameNow();
        RunMonsterProgress.BeginRun(GetActiveMonsterRoster());
    }

    void DoRestartGameNow()
    {
        TutorialTestingScope.Reset();
        EnsureSpecialBlockTutorials();
        specialBlockTutorials?.ResetRunState();
        tutorialPieceInputBlocked = false;
        _tutorialHardDropInputBlockedUntilRealtime = 0f;
        ClearTempRunCheckpoint();
        HideRoundTransitionImmediate();

        // Unpause if needed
        Time.timeScale = 1f;
        AudioListener.pause = false;
        isPaused = false;
        if (pausePanel) UIPanelTransition.Hide(pausePanel, true);
        DisablePauseMenuNavigation();

        ClosePauseSubPanels(true);

        if (AudioManager.I) AudioManager.I.StopPauseMusic();
        if (AudioManager.I) AudioManager.I.PlaySFX(AudioManager.I.sfxRestart);

        if (piece) piece.ResetPiece(); // Stop the current drop
        if (gameBoard) gameBoard.ClearAll(); // Clear board tiles

        if (_bossGravityCR != null) { StopCoroutine(_bossGravityCR); _bossGravityCR = null; }
        _bossGravityBonusActive = 0f;
        ResetBossGravityVisuals();
        ResetForcedDuplicationEffect();
        StopSpecialSiphonChannel(forceDestroyParticles: true);

        // Reset run state
        levelModifierController?.ResetRunState();
        RunModsStore.ResetAll();
        ResetRunMods();
        RefreshStarDifficultyState();
        RefreshActiveMonsterPassives(applyStartingReserveDelta: false);
        _roundRewardRerollsAvailable = 0;
        _postFinalSurvivalActive = false;
        _pendingPostFinalSurvivalIntro = false;

        // Reset Level 1 difficulty baseline + unit lives
        unitLives = EffectiveMaxUnitLives;
        SetupUnitLivesUI();

        ResetModeProgress();
        currentLevel = 0;
        ResetRunGridToBase();
        ApplyRunGridSize(currentLevel);
        InitLevel(currentLevel);
        gameOver = false;

        specialGaugeMax = (selectedCharacter && selectedCharacter.specialGaugeMax > 0f)
        ? selectedCharacter.specialGaugeMax
        : 100f;
        ResetSpecialGauge();

        score = 0;
        if (scoreUI) scoreUI.Set(score);

        ResetCombo();
        if (highScoreUI) highScoreUI.Hide(); // Close high-score panel if it was open
        if (victoryPanelUI) victoryPanelUI.Hide();

        RunSummaryStats.BeginRun();
        _finalWinStateApplied = false;
        _commanderAnimatedBorderUnlockedThisRun = false;
        _eliteSkinsUnlockedThisRun.Clear();
        _demoLimitRunEnding = false;

        // Reset bag and preview
        StartCoroutine(BeginCurrentLevelSequence());
        if (restartButton) restartButton.gameObject.SetActive(true);
    }

    public void ResumeGame()
    {
        if (IsPauseMenuInputLocked())
            return;

        ClosePauseSubPanels(true);

        if (AudioManager.I) AudioManager.I.StopPauseMusic();

        isPaused = false;
        Time.timeScale = marathonTransitionActive ? 0f : 1f;
        AudioListener.pause = false;
        if (marathonTransitionActive) SetMarathonPresentationPaused(false);

        if (AudioManager.I) // Handle music mode changes that were made while paused
            AudioManager.I.ApplyPendingMusicModeAfterUnpause(); 

        if (pausePanel) UIPanelTransition.Hide(pausePanel);
        DisablePauseMenuNavigation();
        NotifyTutorialGameplayEvent(TutorialGameplayEvent.PauseClosed);
        EnterGameplayCursorMode();
    }

    public void ReturnToMainMenu()
    {
        if (IsPauseMenuInputLocked()) return;

        if (ShouldWarnBeforeDiscardingCurrentRun())
        {
            ShowConfirmationPopup(
                "Returning to the main menu will treat this run as a loss. The current temp save will be erased and this run will not be saved. Continue?",
                ReturnToMainMenuAfterDiscardingTempRun);
            return;
        }

        ReturnToMainMenuAfterDiscardingTempRun();
    }

    void ReturnToMainMenuAfterDiscardingTempRun()
    {
        ClearTempRunCheckpoint();

        if (currentLevel == 0)
        {
            _pendingMainMenuAfterXp = false;
            DoReturnToMainMenuNow();
            return;
        }

        if (xpAwardUI && RunMonsterProgress.RunActive)
        {
            _pendingMainMenuAfterXp = true;

            OpenXpUiMode();
            if (AudioManager.I) AudioManager.I.PlayIntermissionLoseMusic();

            xpAwardUI.ShowRunEndCommit(
                GetActiveMonsterRoster(),
                GetRunEndXpConversionFraction(HasReachedSuccessfulRunEnd()),
                () =>
                {
                    _pendingMainMenuAfterXp = false;

                    DoReturnToMainMenuNow(); // Keep XP UI visible to avoid flashing the gameplay scene
                }, 
                hideOnFinalContinue: false);

            return;
        }

        _pendingMainMenuAfterXp = false;
        DoReturnToMainMenuNow();
    }

    void DoReturnToMainMenuNow()
    {
        ClearTempRunCheckpoint();

        if (_pendingMainMenuAfterXp && xpAwardUI && xpAwardUI.gameObject.activeInHierarchy)
            return;

        Time.timeScale = 1f;
        isPaused = false;

        if (AudioManager.I)
        {
            AudioManager.I.TransitionToTitleMusic();
        }

        AudioListener.pause = false;

        levelModifierController?.ResetRunState();

        if (!string.IsNullOrEmpty(titleSceneName))
        {
            TetrabeastsControls.SuppressMenuSubmit(0.35f);
            if (!LoadingScreen.LoadSceneAsync(titleSceneName))
                Debug.LogError("GameController: failed to start loading title scene.");
        }
        else
            Debug.LogError("GameController.titleSceneName is empty or not set.");
    }

    public void RequestSaveAndQuit()
    {
        if (IsPauseMenuInputLocked()) return;

        ShowConfirmationPopup(
            IsMarathon
                ? "Save this Marathon match and quit the game? Continue will restore your current board and progress with the pause menu open. While a run is saved, your commander, squad, and shop buffs stay locked."
                : "Save this run and quit the game? Continuing later will resume from the start of the current level checkpoint. While a run is saved, you will not be able to change your commander, squad, or shop buffs from the title menu.",
            ConfirmSaveAndQuit);
    }

    void ConfirmSaveAndQuit()
    {
        if (!SaveTempRunForQuit())
        {
            ShowAlertPopup(_snapshotSaveError ?? "The run could not be saved. The game will stay open so you can try again.");
            return;
        }

        QuitGameNow();
    }

    public void QuitGame()
    {
        if (IsPauseMenuInputLocked()) return;

        ShowConfirmationPopup(
            QuitWithoutSavingWarningMessage,
            ConfirmQuitWithoutSaving);
    }

    void ConfirmQuitWithoutSaving()
    {
        QuitGameNow();
    }

    void QuitGameNow()
    {
        TetrabeastsControls.BeginShutdown();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    bool ShouldWarnBeforeDiscardingCurrentRun() => !gameOver && !levelWon;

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

    void ShowAlertPopup(string body, System.Action onClosed = null, string continueText = "OK")
    {
        var popup = ConfirmationPopupUI.FindOrCreate();
        if (popup)
        {
            popup.ShowAlert(body, onClosed, continueText, showWarningVisual: true);
            return;
        }

        Debug.LogWarning(body);
        onClosed?.Invoke();
    }

    public void OpenRunModsPanel()
    {
        if (!runModsPanelRoot) return;
        if (IsPauseMenuInputLocked()) return;

        if (runModsPanelUI) runModsPanelUI.Refresh(); // Make sure the list is up to date before showing

        if (gameplayStatsPanelUI && gameplayStatsPanelUI.IsVisible)
            gameplayStatsPanelUI.Close();

        UIPanelTransition.Show(runModsPanelRoot);
        RefreshPauseMenuNavigation();
    }

    public void CloseRunModsPanel()
    {
        if (IsPauseMenuInputLocked()) return;

        if (runModsPanelRoot) UIPanelTransition.Hide(runModsPanelRoot);
        RefreshPauseMenuNavigation();
    }

    public void OpenGameplayStatsPanel()
    {
        if (IsPauseMenuInputLocked()) return;

        SetupGameplayStatsPanel();
        if (!gameplayStatsPanelUI)
            return;

        if (helpPanelRoot && UIPanelTransition.IsVisible(helpPanelRoot))
            UIPanelTransition.Hide(helpPanelRoot);

        if (runModsPanelRoot && UIPanelTransition.IsVisible(runModsPanelRoot))
            UIPanelTransition.Hide(runModsPanelRoot);

        if (volumePanelInPause && UIPanelTransition.IsVisible(volumePanelInPause.gameObject))
            volumePanelInPause.Close();

        gameplayStatsPanelUI.Open(this);
        RefreshPauseMenuNavigation();
    }

    public void CloseGameplayStatsPanel(bool instant = false)
    {
        if (!instant && IsPauseMenuInputLocked()) return;

        if (gameplayStatsPanelUI)
            gameplayStatsPanelUI.Close(instant);

        RefreshPauseMenuNavigation();
    }

    void SetupGameplayStatsPanel()
    {
        if (!gameplayStatsPanelUI)
            gameplayStatsPanelUI = FindFirstObjectByType<GameplayStatsPanelUI>(FindObjectsInactive.Include);

        if (!gameplayStatsPanelUI && gameplayStatsPanelPrefab && pausePanel)
        {
            GameObject instance = Instantiate(gameplayStatsPanelPrefab, pausePanel.transform);
            instance.name = gameplayStatsPanelPrefab.name;
            gameplayStatsPanelUI = instance.GetComponent<GameplayStatsPanelUI>();
            if (!gameplayStatsPanelUI)
                gameplayStatsPanelUI = instance.AddComponent<GameplayStatsPanelUI>();
        }

        if (!gameplayStatsPanelUI && pausePanel)
            gameplayStatsPanelUI = GameplayStatsPanelUI.Create(this, pausePanel.transform, gameplayStatsMonsterPrefab);

        if (gameplayStatsPanelUI)
            gameplayStatsPanelUI.Initialize(this, gameplayStatsMonsterPrefab);

        if (!openGameplayStatsButton && pausePanel)
            openGameplayStatsButton = FindPauseMenuButton("Stats_Button");

        if (openGameplayStatsButton)
        {
            openGameplayStatsButton.onClick.RemoveListener(OpenGameplayStatsPanel);
            openGameplayStatsButton.onClick.AddListener(OpenGameplayStatsPanel);
        }
    }

    Button FindPauseMenuButton(string buttonName)
    {
        if (!pausePanel || string.IsNullOrWhiteSpace(buttonName))
            return null;

        Button[] buttons = pausePanel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button && button.name == buttonName)
                return button;
        }

        return null;
    }

    void ClosePauseSubPanels(bool instant = false)
    {
        // Close Help panel
        if (helpPanelRoot && UIPanelTransition.IsVisible(helpPanelRoot))
            UIPanelTransition.Hide(helpPanelRoot, instant);

        // Close Run Mods
        if (runModsPanelRoot && UIPanelTransition.IsVisible(runModsPanelRoot))
            UIPanelTransition.Hide(runModsPanelRoot, instant);

        // Close Gameplay Stats
        if (gameplayStatsPanelUI && gameplayStatsPanelUI.IsVisible)
            gameplayStatsPanelUI.Close(instant);

        // Close Volume settings panel
        if (volumePanelInPause && UIPanelTransition.IsVisible(volumePanelInPause.gameObject))
            volumePanelInPause.Close(instant);

        RefreshPauseMenuNavigation();
    }
}
