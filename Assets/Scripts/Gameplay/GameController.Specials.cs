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
    // ================ Player Special Abilities ===================

    void ActivateSpecial()
    {
        if (gameOver || gameBoard == null || selectedCharacter == null) return;
        if (!IsRoundActive) return;
        if (_specialAbilityCinematicCR != null) return;

        if (levelModifierController && levelModifierController.BlocksSpecialUsage)
        {
            SetSpecialGaugeImmediate(0f);
            return;
        }

        if (!IsSpecialGaugeCharged(specialGauge, specialGaugeMax)) return;

        PlayerCharacterData character = selectedCharacter;
        TrackSpecialActivation(character);
        if (AudioManager.I && commanderActivationSFX)
            AudioManager.I.PlaySFX(commanderActivationSFX, commanderActivationSFXVolume, jitter: false);

        if (SettingsStore.LoadSkipCommanderIntro())
        {
            ApplySpecialGameplayEffect(character);
            return;
        }
        PlayCommanderIntroSFX(character);

        _specialAbilityCinematicActive = true;
        _specialAbilityCinematicCR = StartCoroutine(ActivateSpecialRoutine(character));
    }

    void PlayCommanderIntroSFX(PlayerCharacterData character)
    {
        if (AudioManager.I && character && character.specialAbilityAnimationSFX)
            AudioManager.I.PlaySpecialAbilityAnimationSFX(character.specialAbilityAnimationSFX, character.specialAbilityAnimationSFXVolume);
    }

    void TrackSpecialActivation(PlayerCharacterData character)
    {
        NotifyTutorialGameplayEvent(TutorialGameplayEvent.SpecialActivated);

        if (battleLog && character)
            battleLog.LogAbilityUse(
                TetrabeastsLocalization.LocalizeText(character.displayName),
                TetrabeastsLocalization.LocalizeText(character.specialAbilityName));

        if (PlayerProgress.I) // Track total special uses for achievements
        {
            PlayerProgress.I.AddLifetimeInt(AchievementSystem.Stat.SpecialsUsedTotal, 1);

            // Per-character special count (stable key based on asset name)
            string charKey = character ? character.name : "Unknown";
            PlayerProgress.I.AddLifetimeInt($"lt_specials_used_char_{charKey}", 1);

            // Check "each character specials" thresholds (20 / 100)
            TryMarkSpecialsEachCharacter(20, AchievementSystem.Stat.SpecialsEachChar_20);
            TryMarkSpecialsEachCharacter(100, AchievementSystem.Stat.SpecialsEachChar_100);
        }
    }

    IEnumerator ActivateSpecialRoutine(PlayerCharacterData character)
    {
        if (specialAbilityPopupPrefab)
        {
            PauseGameplayForSpecialAbilityPopup();
            yield return PlaySpecialAbilityPopup(character);
            ResumeGameplayAfterSpecialAbilityPopup();
        }

        _specialAbilityCinematicActive = false;
        _specialAbilityCinematicCR = null;

        if (!gameOver && !levelWon && character)
            ApplySpecialGameplayEffect(character);

        StartCoroutine(CoPrewarmSpecialAbilityPopupDeferred());
    }

    IEnumerator CoPrewarmSpecialAbilityPopupDeferred()
    {
        yield return null;

        if (!_specialAbilityCinematicActive)
            PrewarmSpecialAbilityPopup();
    }

    IEnumerator PlaySpecialAbilityPopup(PlayerCharacterData character)
    {
        Transform parent = ResolveSpecialAbilityPopupParent();
        SpecialAbilityPopup popupView;
        GameObject popup = TakePrewarmedSpecialAbilityPopup(character, parent, out popupView);
        if (!popup)
        {
            popup = Instantiate(specialAbilityPopupPrefab, parent, false);
            popup.SetActive(true);
            PrepareSpecialAbilityPopupRect(popup);

            popupView = popup.GetComponent<SpecialAbilityPopup>();
            if (!popupView)
                popupView = popup.AddComponent<SpecialAbilityPopup>();

            popupView.Prepare(character);
        }

        if (AudioManager.I)
        {
            AudioManager.I.PauseMainMusicForSpecialAbilityPopup();

            if (specialAbilityPopupLoopSFX)
                AudioManager.I.PlaySpecialAbilityPopupLoopSFX(specialAbilityPopupLoopSFX, specialAbilityPopupLoopSFXVolume);
        }

        yield return popupView.PlayPrepared(
            onSlideInComplete: () =>
            {
                if (AudioManager.I && specialAbilityPopupLockInSFX)
                    AudioManager.I.PlaySpecialAbilityAnimationSFX(specialAbilityPopupLockInSFX, specialAbilityPopupLockInSFXVolume);
            },
            onClosingStarted: fadeDuration =>
            {
                if (AudioManager.I)
                    AudioManager.I.FadeSpecialAbilityPopupLoopSFX(fadeDuration);
            });

        if (AudioManager.I)
        {
            AudioManager.I.StopSpecialAbilityPopupLoopSFX();
            AudioManager.I.ResumeMainMusicAfterSpecialAbilityPopup();
        }

        if (popup)
            Destroy(popup);
    }

    void PrewarmSpecialAbilityPopup()
    {
        if (!specialAbilityPopupPrefab || !selectedCharacter || SettingsStore.LoadSkipCommanderIntro())
            return;

        if (_prewarmedSpecialAbilityPopup && _prewarmedSpecialAbilityCharacter == selectedCharacter)
            return;

        ClearPrewarmedSpecialAbilityPopup();

        Transform parent = ResolveSpecialAbilityPopupParent();
        GameObject popup = Instantiate(specialAbilityPopupPrefab, parent, false);
        popup.SetActive(true);
        PrepareSpecialAbilityPopupRect(popup);

        SpecialAbilityPopup popupView = popup.GetComponent<SpecialAbilityPopup>();
        if (!popupView)
            popupView = popup.AddComponent<SpecialAbilityPopup>();

        popupView.Prepare(selectedCharacter);
        popup.SetActive(false);

        _prewarmedSpecialAbilityPopup = popup;
        _prewarmedSpecialAbilityCharacter = selectedCharacter;
        _prewarmedSpecialAbilityPopupView = popupView;
    }

    GameObject TakePrewarmedSpecialAbilityPopup(PlayerCharacterData character, Transform parent, out SpecialAbilityPopup popupView)
    {
        popupView = null;

        if (!_prewarmedSpecialAbilityPopup || _prewarmedSpecialAbilityCharacter != character)
            return null;

        GameObject popup = _prewarmedSpecialAbilityPopup;
        popupView = _prewarmedSpecialAbilityPopupView;

        _prewarmedSpecialAbilityPopup = null;
        _prewarmedSpecialAbilityCharacter = null;
        _prewarmedSpecialAbilityPopupView = null;

        if (!popupView && popup)
            popupView = popup.GetComponent<SpecialAbilityPopup>();

        if (!popup || !popupView)
        {
            if (popup)
                Destroy(popup);
            return null;
        }

        if (parent && popup.transform.parent != parent)
            popup.transform.SetParent(parent, false);

        popup.SetActive(true);
        PrepareSpecialAbilityPopupRect(popup);
        popupView.ResetIntroState();
        return popup;
    }

    void ClearPrewarmedSpecialAbilityPopup()
    {
        if (_prewarmedSpecialAbilityPopup)
            Destroy(_prewarmedSpecialAbilityPopup);

        _prewarmedSpecialAbilityPopup = null;
        _prewarmedSpecialAbilityCharacter = null;
        _prewarmedSpecialAbilityPopupView = null;
    }

    Transform ResolveSpecialAbilityPopupParent()
    {
        if (specialAbilityPopupRoot)
            return specialAbilityPopupRoot;

        Canvas canvas = null;
        if (pausePanel)
            canvas = pausePanel.GetComponentInParent<Canvas>(true);

        if (!canvas && specialSlider)
            canvas = specialSlider.GetComponentInParent<Canvas>(true);

        if (!canvas)
            canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);

        // Pause has its own sorting canvas and is inactive during gameplay.
        // A cinematic parented there would run invisibly with all graphics disabled.
        if (!canvas) return transform;
        // Canvas.rootCanvas can return the inactive nested canvas itself. Walk
        // the hierarchy explicitly, including inactive parents, before reparenting.
        Transform root = canvas.transform;
        for (Transform ancestor = root.parent; ancestor; ancestor = ancestor.parent)
            if (ancestor.TryGetComponent<Canvas>(out _)) root = ancestor;
        return root;
    }

    void PrepareSpecialAbilityPopupRect(GameObject popup)
    {
        if (!popup)
            return;

        var layer = popup.GetComponent<Canvas>();
        if (!layer) layer = popup.AddComponent<Canvas>();
        var parentCanvas = popup.transform.parent.GetComponentInParent<Canvas>();
        if (parentCanvas) layer.sortingLayerID = parentCanvas.rootCanvas.sortingLayerID;
        layer.overrideSorting = true;
        layer.sortingOrder = short.MaxValue;

        if (popup.TryGetComponent(out RectTransform rt))
        {
            rt.SetAsLastSibling();
            rt.localScale = Vector3.one;

            if (rt.parent is RectTransform)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.anchoredPosition = Vector2.zero;
            }
            else
            {
                rt.localPosition = Vector3.zero;
            }
        }
        else
        {
            popup.transform.SetAsLastSibling();
            popup.transform.localPosition = Vector3.zero;
            popup.transform.localScale = Vector3.one;
        }
    }

    void PauseGameplayForSpecialAbilityPopup()
    {
        isPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = false;

        if (pausePanel)
            UIPanelTransition.Hide(pausePanel, true);

        EnterGameplayCursorMode();
    }

    void ResumeGameplayAfterSpecialAbilityPopup()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        isPaused = false;

        EnterGameplayCursorMode();
    }

    void ApplySpecialGameplayEffect(PlayerCharacterData character)
    {
        switch (character.ability)
        {
            case SpecialAbility.ClearBottomRows:
                {
                    RunSummaryStats.AddSpecialUsed();

                    int rows = Mathf.Max(1, character.clearRows);

                    int squaresCleared = gameBoard.ClearBottomRowsWithCombat(rows, out int totalMonsterDamage,
                                         out float _specialChargeIgnored, out Dictionary<int, int> rowDamage,
                                         out Dictionary<int, MonsterData> rowDominantMonster,
                                         out Dictionary<int, List<int>> colsByRow);

                    ResetSpecialGauge();

                    if (squaresCleared > 0 && AudioManager.I)
                        AudioManager.I.PlayRandomLineClear();

                    if (rowDamage != null && rowDamage.Count > 0)
                        RunSummaryStats.AddLinesCleared(rowDamage.Count);

                    // Spawn one projectile per cleared row, using the dominant monster for visuals
                    if (rowDamage != null && rowDamage.Count > 0 && gameBoard && enemyCastleUI && enemyCastleUI.castleImage && !levelWon && !winQueued)
                    {
                        // Stable ordering
                        var ordered = new List<KeyValuePair<int, int>>(rowDamage);
                        ordered.Sort((a, b) => (a.Key / 1000).CompareTo(b.Key / 1000));

                        var usedCols = new HashSet<int>();

                        foreach (var kv in ordered)
                        {
                            int rowKey = kv.Key;
                            int rowY = rowKey % 1000;
                            rowY = Mathf.Clamp(rowY, 0, gameBoard.height - 1);

                            int dmg = Mathf.Max(0, kv.Value);
                            if (dmg <= 0) continue;

                            if (PlayerProgress.I) // Track best single attack damage for achievements
                                PlayerProgress.I.SetRunBestInt(AchievementSystem.Stat.RunMaxSingleAttackDmg, dmg);

                            // Per-row dominant visuals
                            Sprite attackSprite = null;
                            Sprite attackSpriteAlt = null;
                            AttackAnimType animType = AttackAnimType.None;
                            MonsterData attackerMD = null;

                            if (rowDominantMonster != null && rowDominantMonster.TryGetValue(rowKey, out var md) && md)
                            {
                                attackerMD = md;
                                animType = md.attackAnim;
                                attackSprite = MonsterSkinStore.GetAttackSprite(md);
                                attackSpriteAlt = MonsterSkinStore.GetAttackAltSprite(md);
                            }

                            // Choose a preferred start column from candidates on this row
                            int preferredCol = UnityEngine.Random.Range(0, gameBoard.width);
                            if (colsByRow != null && colsByRow.TryGetValue(rowY, out var cols) && cols != null && cols.Count > 0)
                                preferredCol = cols[UnityEngine.Random.Range(0, cols.Count)];

                            // Shift if another projectile already uses this column
                            int col = preferredCol;
                            if (usedCols.Contains(col))
                            {
                                for (int step = 1; step < gameBoard.width; step++)
                                {
                                    int r = preferredCol + step;
                                    if (r < gameBoard.width && !usedCols.Contains(r)) { col = r; break; }

                                    int l = preferredCol - step;
                                    if (l >= 0 && !usedCols.Contains(l)) { col = l; break; }
                                }
                            }
                            usedCols.Add(col);

                            Vector2 startBoard = gameBoard.CellToAnchoredPos(new Vector2Int(col, rowY));

                            var root = projectileRoot ? projectileRoot : gameBoard.gridRoot;
                            Vector2 start = LocalTo(root, gameBoard.gridRoot, startBoard);

                            Vector3 castleBottomWorld = enemyCastleUI.castleImage.rectTransform.TransformPoint(
                                new Vector3(0f, -enemyCastleUI.castleImage.rectTransform.rect.height * 0.5f, 0f));

                            Vector2 castleBottomInRoot = root.InverseTransformPoint(castleBottomWorld);
                            Vector2 target = new Vector2(start.x, castleBottomInRoot.y);

                            SpawnAttackProjectile(attackSprite, attackSpriteAlt, animType, start, target, dmg, attackerMD);
                        }
                    }

                    break;
                }

            case SpecialAbility.RestoreAllToFull:
                {
                    RunSummaryStats.AddSpecialUsed();

                    // Count how many were dead before revive
                    int deadBefore = gameBoard.CountDeadTiles();

                    var changed = new List<Vector2Int>();
                    int count = gameBoard.ReviveAllTilesToFull(changed, out float totalRestored);

                    if (totalRestored > 0f)
                        RunSummaryStats.AddHealingDone(totalRestored);

                    if (character.sfxRestoreAll && AudioManager.I)
                        AudioManager.I.PlaySFX(character.sfxRestoreAll);

                    Sprite vfx = character.reviveAllVFXSprite ? character.reviveAllVFXSprite : null;

                    if (vfx && count > 0)
                        foreach (var cell in changed)
                            gameBoard.SpawnHealBurst(cell, vfx, 0.5f);

                    // Refund lives by number of dead units at cast time (cap at max)
                    if (deadBefore > 0)
                    {
                        unitLives = Mathf.Clamp(unitLives + deadBefore, 0, EffectiveMaxUnitLives);
                        UpdateUnitLivesUI();
                    }

                    ResetSpecialGauge();
                    break;
                }

            case SpecialAbility.GlobalImmunity:
                {
                    RunSummaryStats.AddSpecialUsed();

                    // Start the timer/pulse co-routine
                    StartCoroutine(GlobalImmunityCo(Mathf.Max(0.25f, character.immunityDuration)));

                    ResetSpecialGauge();
                    break;
                }

            case SpecialAbility.ReducedGravity:
                {
                    float dur = Mathf.Max(0.25f, character.reducedGravityDuration);
                    float projectedInterval = CalculateFallInterval(
                        playerGravityMult: 1f,
                        playerBaseOverrideActive: true,
                        slowGravitySpecialMult: 1f,
                        slowGravitySpecialRampRateMult: 1f);

                    if (!ShouldReplaceTimedSlowGravityEffect(
                            TimedSlowGravitySource.PlayerAbility,
                            projectedInterval,
                            dur))
                    {
                        break;
                    }

                    RunSummaryStats.AddSpecialUsed();

                    if (_playerGravityCR != null)
                    {
                        ResetPlayerGravitySpecialEffect();
                    }

                    ResetSlowGravitySpecialEffect();

                    _playerGravityCR = StartCoroutine(PlayerReducedGravityCo(dur));

                    ResetSpecialGauge();
                    break;
                }

            case SpecialAbility.DoubleStats:
                {
                    RunSummaryStats.AddSpecialUsed();

                    float dur = Mathf.Max(0.25f, character.doubleStatsDuration);

                    if (_playerDoubleStatsCR != null)
                    {
                        StopCoroutine(_playerDoubleStatsCR);
                        _playerDoubleStatsCR = null;

                        // Refresh the attack boost without changing unit health.
                        _playerDoubleStatsAttackMult = 1f;
                    }

                    _playerDoubleStatsCR = StartCoroutine(PlayerDoubleStatsCo(dur));

                    ResetSpecialGauge();
                    break;
                }

            case SpecialAbility.ShakeNQuake:
                {
                    RunSummaryStats.AddSpecialUsed();
                    ResetSpecialGauge();
                    StartCoroutine(TrackSnapshotTransition(ShakeNQuakeSpecialCo()));
                    break;
                }

            case SpecialAbility.BombsAway:
                {
                    RunSummaryStats.AddSpecialUsed();
                    ResetSpecialGauge();
                    StartCoroutine(TrackSnapshotTransition(BombsAwaySpecialCo()));
                    break;
                }
        }
    }

    IEnumerator ShakeNQuakeSpecialCo()
    {
        int round = RoundActionToken;
        if (!gameBoard)
            yield break;

        _specialAbilityCinematicActive = true;

        try
        {
            TetrominoData earthquakeData = FindSpecialBlockData(SpecialType.Earthquake);

            if (AudioManager.I && earthquakeData && earthquakeData.specialSFX)
                AudioManager.I.PlaySFX(earthquakeData.specialSFX);

            gameBoard.PlaySpecialBoardVFX(SpecialType.Earthquake);

            var affected = new List<Vector2Int>();
            for (int y = 0; y < gameBoard.height; y++)
                for (int x = 0; x < gameBoard.width; x++)
                    affected.Add(new Vector2Int(x, y));

            if (earthquakeData)
                gameBoard.FlashCells(affected, earthquakeData.specialFlashSprite, earthquakeData.flashOnlyOccupied);

            yield return gameBoard.PlayEarthquakeRipple(gameBoard.width / 2);

            if (!IsRoundActionTokenCurrent(round))
                yield break;

            bool clearComplete = false;
            gameBoard.ClearFullLinesAnimated((rowsCleared, removedCells, damageFromMonsters, specialChargeFromMonsters, rowDamage, rowDominantMonster) =>
            {
                if (PlayerProgress.I != null && rowsCleared > 0)
                    PlayerProgress.I.AddLifetimeInt(AchievementSystem.Stat.EarthquakeRowClears, rowsCleared);

                var emptyCols = new Dictionary<int, List<int>>();
                OnPieceLocked(rowsCleared, removedCells, damageFromMonsters, 0f, rowDamage, rowDominantMonster, emptyCols);
                clearComplete = true;
            }, overrideCascadeDelay: 0f);

            while (!clearComplete && IsRoundActionTokenCurrent(round))
                yield return null;
        }
        finally
        {
            _specialAbilityCinematicActive = false;
            StartCoroutine(CoPrewarmSpecialAbilityPopupDeferred());
        }
    }

    IEnumerator BombsAwaySpecialCo()
    {
        int round = RoundActionToken;
        if (!gameBoard)
            yield break;

        _specialAbilityCinematicActive = true;

        try
        {
            TetrominoData bombData = FindSpecialBlockData(SpecialType.Bomb);
            var columns = PickBombsAwayColumns(4);
            if (columns.Count == 0)
                yield break;

            var landingCells = new List<Vector2Int>(columns.Count);
            var visuals = new List<RectTransform>(columns.Count);
            Vector2 cellSize = gameBoard.GetCellSize();

            for (int i = 0; i < columns.Count; i++)
            {
                int column = columns[i];
                Vector2Int landing = GetBombsAwayLandingCell(column);
                landingCells.Add(landing);

                RectTransform visual = CreateBombsAwayVisual(bombData);
                if (visual)
                {
                    visual.anchoredPosition = gameBoard.CellToAnchoredPos(new Vector2Int(column, gameBoard.height - 1))
                                            + new Vector2(0f, cellSize.y * 1.25f);
                    visual.SetAsLastSibling();
                }

                visuals.Add(visual);
            }

            var environmentTargets = PickBombsAwayEnvironmentTargets(4, landingCells);
            var warningVisuals = CreateBombsAwayWarningVisuals(bombData, environmentTargets);

            if (AudioManager.I && bombData && bombData.specialSFX)
                AudioManager.I.PlaySFX(bombData.specialSFX);

            float speed = Mathf.Max(1f, projectileSpeed);
            bool anyMoving = visuals.Count > 0;
            const float warningToggleSeconds = 0.10f;
            float warningToggleTimer = 0f;
            bool warningVisible = true;
            while (anyMoving && IsRoundActionTokenCurrent(round))
            {
                anyMoving = false;
                float step = speed * Time.unscaledDeltaTime;
                for (int i = 0; i < visuals.Count && i < landingCells.Count; i++)
                {
                    RectTransform visual = visuals[i];
                    if (!visual)
                        continue;

                    Vector2 target = gameBoard.CellToAnchoredPos(landingCells[i]);
                    visual.anchoredPosition = Vector2.MoveTowards(visual.anchoredPosition, target, step);
                    if ((visual.anchoredPosition - target).sqrMagnitude > 1f)
                        anyMoving = true;
                }

                warningToggleTimer += Time.unscaledDeltaTime;
                if (warningToggleTimer >= warningToggleSeconds)
                {
                    warningToggleTimer = 0f;
                    warningVisible = !warningVisible;
                    SetBombsAwayWarningVisualsVisible(warningVisuals, warningVisible);
                }

                yield return null;
            }

            SetBombsAwayWarningVisualsVisible(warningVisuals, true);

            for (int i = 0; i < visuals.Count; i++)
                if (visuals[i])
                    gameBoard.ReleaseTransientTileUI(visuals[i]);

            for (int i = 0; i < warningVisuals.Count; i++)
                if (warningVisuals[i])
                    gameBoard.ReleaseTransientTileUI(warningVisuals[i]);

            if (!IsRoundActionTokenCurrent(round)) yield break;
            if (AudioManager.I && bombData && bombData.specialSFX)
                AudioManager.I.PlaySFX(bombData.specialSFX);

            gameBoard.PlaySpecialBoardVFX(SpecialType.Bomb);
            yield return ResolveBombsAwayDetonationsCo(bombData, landingCells, environmentTargets);
        }
        finally
        {
            _specialAbilityCinematicActive = false;
            StartCoroutine(CoPrewarmSpecialAbilityPopupDeferred());
        }
    }

    TetrominoData FindSpecialBlockData(SpecialType special)
    {
        if (specialBlocks == null)
            return null;

        for (int i = 0; i < specialBlocks.Length; i++)
        {
            TetrominoData data = specialBlocks[i];
            if (data && data.special == special)
                return data;
        }

        return null;
    }

    List<int> PickBombsAwayColumns(int count)
    {
        var columns = new List<int>();
        if (!gameBoard)
            return columns;

        for (int x = 0; x < gameBoard.width; x++)
            columns.Add(x);

        for (int i = 0; i < columns.Count; i++)
        {
            int swap = UnityEngine.Random.Range(i, columns.Count);
            (columns[i], columns[swap]) = (columns[swap], columns[i]);
        }

        int keep = Mathf.Clamp(count, 0, columns.Count);
        if (columns.Count > keep)
            columns.RemoveRange(keep, columns.Count - keep);

        return columns;
    }

    List<Vector2Int> PickBombsAwayEnvironmentTargets(int count, List<Vector2Int> landingCells)
    {
        var targets = new List<Vector2Int>();
        if (!gameBoard)
            return targets;

        gameBoard.GetEnvironmentTargetCellsNonAlloc(targets);
        if (targets.Count == 0)
            return targets;

        var landingSet = new HashSet<Vector2Int>();
        if (landingCells != null)
            for (int i = 0; i < landingCells.Count; i++)
                landingSet.Add(landingCells[i]);

        var preferred = new List<Vector2Int>();
        var fallback = new List<Vector2Int>();
        for (int i = 0; i < targets.Count; i++)
        {
            if (landingSet.Contains(targets[i]))
                fallback.Add(targets[i]);
            else
                preferred.Add(targets[i]);
        }

        ShuffleCells(preferred);
        ShuffleCells(fallback);

        targets.Clear();
        int keep = Mathf.Max(0, count);
        for (int i = 0; i < preferred.Count && targets.Count < keep; i++)
            targets.Add(preferred[i]);

        for (int i = 0; i < fallback.Count && targets.Count < keep; i++)
            targets.Add(fallback[i]);

        return targets;
    }

    void ShuffleCells(List<Vector2Int> cells)
    {
        if (cells == null)
            return;

        for (int i = 0; i < cells.Count; i++)
        {
            int swap = UnityEngine.Random.Range(i, cells.Count);
            (cells[i], cells[swap]) = (cells[swap], cells[i]);
        }
    }

    Vector2Int GetBombsAwayLandingCell(int column)
    {
        column = Mathf.Clamp(column, 0, gameBoard.width - 1);

        for (int y = gameBoard.height - 1; y >= 0; y--)
        {
            var cell = new Vector2Int(column, y);
            if (gameBoard.TryGetMonster(cell, out var inst) && inst.data)
                return cell;
        }

        return new Vector2Int(column, 0);
    }

    RectTransform CreateBombsAwayVisual(TetrominoData bombData)
    {
        if (!gameBoard)
            return null;

        Sprite sprite = bombData ? bombData.specialSprite : null;
        Sprite background = bombData ? bombData.backgroundImage : null;
        Color color = bombData ? bombData.color : Color.white;
        return gameBoard.InstantiateTileUI(color, sprite, background, portraitScale: 0.9f);
    }

    List<RectTransform> CreateBombsAwayWarningVisuals(TetrominoData bombData, List<Vector2Int> targetCells)
    {
        var warningVisuals = new List<RectTransform>();
        if (!gameBoard || targetCells == null)
            return warningVisuals;

        for (int i = 0; i < targetCells.Count; i++)
        {
            RectTransform visual = CreateBombsAwayVisual(bombData);
            if (visual)
            {
                visual.anchoredPosition = gameBoard.CellToAnchoredPos(targetCells[i]);
                visual.SetAsLastSibling();
            }

            warningVisuals.Add(visual);
        }

        return warningVisuals;
    }

    void SetBombsAwayWarningVisualsVisible(List<RectTransform> warningVisuals, bool visible)
    {
        if (warningVisuals == null)
            return;

        for (int i = 0; i < warningVisuals.Count; i++)
            if (warningVisuals[i])
                warningVisuals[i].gameObject.SetActive(visible);
    }

    IEnumerator ResolveBombsAwayDetonationsCo(TetrominoData bombData, List<Vector2Int> landingCells, List<Vector2Int> environmentTargets)
    {
        int round = RoundActionToken;
        if (!gameBoard)
            yield break;

        var affectedEnvironment = new HashSet<Vector2Int>();
        var toRemove = new HashSet<Vector2Int>();
        var bombCenters = new List<Vector2Int>();

        if (landingCells != null)
            for (int i = 0; i < landingCells.Count; i++)
                AddBombsAwayCenter(landingCells[i], bombCenters);

        if (environmentTargets != null)
            for (int i = 0; i < environmentTargets.Count; i++)
                AddBombsAwayCenter(environmentTargets[i], bombCenters);

        if (bombCenters.Count == 0)
            yield break;

        for (int i = 0; i < bombCenters.Count; i++)
        {
            Vector2Int center = bombCenters[i];
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var cell = new Vector2Int(center.x + dx, center.y + dy);
                    if (!gameBoard.InBounds(cell))
                        continue;

                    affectedEnvironment.Add(cell);
                    if (!gameBoard.IsFree(cell))
                        toRemove.Add(cell);
                }
        }

        // Partition overlapping blast areas so each destroyed object emits debris
        // once, directed away from the nearest bomb, with its own block color.
        var presentations = new List<IEnumerator>();
        for (int i = 0; i < bombCenters.Count; i++)
        {
            var units = new List<Vector2Int>();
            var environment = new List<Vector2Int>();
            foreach (var cell in affectedEnvironment)
            {
                int nearest = 0;
                for (int j = 1; j < bombCenters.Count; j++)
                    if ((cell - bombCenters[j]).sqrMagnitude < (cell - bombCenters[nearest]).sqrMagnitude) nearest = j;
                if (nearest != i) continue;
                environment.Add(cell);
                if (toRemove.Contains(cell)) units.Add(cell);
            }
            presentations.Add(gameBoard.PlaySpecialDestruction(SpecialType.Bomb, bombCenters[i], units, environment));
        }
        try
        {
            while (presentations.Count > 0)
            {
                for (int i = presentations.Count - 1; i >= 0; i--)
                    if (!presentations[i].MoveNext())
                    {
                        (presentations[i] as System.IDisposable)?.Dispose();
                        presentations.RemoveAt(i);
                    }
                yield return null;
            }
        }
        finally { foreach (var presentation in presentations) (presentation as System.IDisposable)?.Dispose(); }

        if (!IsRoundActionTokenCurrent(round)) yield break;
        gameBoard.ApplySpecialToEnvironment(affectedEnvironment, SpecialType.Bomb);

        if (bombData)
            gameBoard.FlashCells(toRemove, bombData.specialFlashSprite, bombData.flashOnlyOccupied);

        gameBoard.RemoveCellsAndFall(toRemove, out var removedA, out int dmgA, out float chargeA, settleImmediately: false);

        if (environmentTargets != null)
            for (int i = 0; i < environmentTargets.Count; i++)
                gameBoard.ForceClearEnvironmentTarget(environmentTargets[i]);

        yield return gameBoard.SettleAfterSpecial(affectedEnvironment);
        if (!IsRoundActionTokenCurrent(round)) yield break;

        bool clearComplete = false;
        gameBoard.ClearFullLinesAnimated((rowsAfter, removedB, dmgB, chargeB, rowDamageB, rowDomB) =>
        {
            var emptyCols = new Dictionary<int, List<int>>();
            OnPieceLocked(rowsAfter, removedB, dmgA + dmgB, chargeA + chargeB, rowDamageB, rowDomB, emptyCols);
            clearComplete = true;
        });

        while (!clearComplete && IsRoundActionTokenCurrent(round))
            yield return null;
    }

    void AddBombsAwayCenter(Vector2Int cell, List<Vector2Int> centers)
    {
        if (centers == null || !gameBoard || !gameBoard.InBounds(cell) || centers.Contains(cell))
            return;

        centers.Add(cell);
    }

    void TryMarkSpecialsEachCharacter(int needed, string flagKey)
    {
        if (PlayerProgress.I == null) return;
        if (PlayerProgress.I.GetLifetimeInt(flagKey) != 0) return;

        if (achievementCharacterIds == null || achievementCharacterIds.Length == 0) return;

        for (int i = 0; i < achievementCharacterIds.Length; i++)
        {
            string id = achievementCharacterIds[i];
            if (string.IsNullOrEmpty(id)) return;

            long v = PlayerProgress.I.GetLifetimeInt("lt_specials_used_char_" + id);
            if (v < needed) return;
        }

        PlayerProgress.I.AddLifetimeInt(flagKey, 1); // All met
    }

    // ================== Player Special Co-Routines ==================

    System.Collections.IEnumerator PlayerReducedGravityCo(float seconds)
    {
        _playerGravityMultActive = 1f;
        _playerGravityBaseOverrideActive = true;
        SetTimedSlowGravityEffect(TimedSlowGravitySource.PlayerAbility, seconds);
        RefreshCurrentFallInterval(resetAccumulator: true);
        RefreshGravityTextColor();

        yield return TickTimedSlowGravityEffect(TimedSlowGravitySource.PlayerAbility, seconds);

        _playerGravityBaseOverrideActive = false;
        _playerGravityCR = null;
        ClearTimedSlowGravityEffect(TimedSlowGravitySource.PlayerAbility);
        RefreshCurrentFallInterval(resetAccumulator: false);
        RefreshGravityTextColor();
    }

    GrockAura grockAura;

    System.Collections.IEnumerator PlayerDoubleStatsCo(float seconds, bool restoring = false)
    {
        _savedDoubleStatsEndsAt = Time.time + seconds;
        if (!restoring && selectedCharacter && selectedCharacter.sfxDoubleStatsOn && AudioManager.I)
            AudioManager.I.PlaySFX(selectedCharacter.sfxDoubleStatsOn);

        _playerDoubleStatsAttackMult = 1.5f; // +50% outgoing attack only.
        if (!grockAura && gameBoard)
        {
            var canvas = gameBoard.GetComponentInParent<Canvas>(true);
            if (canvas) grockAura = GrockAura.Create(canvas.rootCanvas);
        }
        if (grockAura) grockAura.Pulse(seconds);

        yield return new WaitForSeconds(seconds);

        _playerDoubleStatsAttackMult = 1f;
        if (grockAura) grockAura.FadeOut();

        if (selectedCharacter && selectedCharacter.sfxDoubleStatsOff && AudioManager.I)
            AudioManager.I.PlaySFX(selectedCharacter.sfxDoubleStatsOff);

        _playerDoubleStatsCR = null;
    }
}
