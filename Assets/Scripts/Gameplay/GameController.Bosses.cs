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
    // ================ Boss Abilities ===================

    bool TryPickBossObstacleCell(out Vector2Int cell, int avoidLastNEmptyInRow = 0)
    {
        cell = default;
        if (!gameBoard) return false;

        int minY = 0;
        int maxY = gameBoard.height - 1;

        if (bossPreferLowerHalf)
            maxY = Mathf.Max(0, (gameBoard.height / 2) - 1); // Lower half = smaller y values

        int minFreeInRowExclusive = Mathf.Max(0, avoidLastNEmptyInRow);

        // Scan y from bottom up and take the first row that has candidates
        if (bossPreferAsLowAsPossible)
        {
            for (int y = minY; y <= maxY; y++)
            {
                if (minFreeInRowExclusive > 0 && gameBoard.CountFreeCellsInRow(y) <= minFreeInRowExclusive)
                    continue;

                _bossObstacleCandidateColumns.Clear();
                for (int x = 0; x < gameBoard.width; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!gameBoard.IsFree(c)) continue;

                    if (bossAvoidCompletingRow && gameBoard.WouldCompleteRowIfFilled(c))
                        continue;

                    _bossObstacleCandidateColumns.Add(x);
                }

                if (_bossObstacleCandidateColumns.Count > 0)
                {
                    int xPick = _bossObstacleCandidateColumns[Random.Range(0, _bossObstacleCandidateColumns.Count)];
                    cell = new Vector2Int(xPick, y);
                    return true;
                }
            }

            return false;
        }

        // Random attempts in the allowed range
        for (int a = 0; a < 300; a++)
        {
            int x = Random.Range(0, gameBoard.width);
            int y = Random.Range(minY, maxY + 1);

            if (minFreeInRowExclusive > 0 && gameBoard.CountFreeCellsInRow(y) <= minFreeInRowExclusive)
                continue;

            var c = new Vector2Int(x, y);

            if (!gameBoard.IsFree(c)) continue;
            if (bossAvoidCompletingRow && gameBoard.WouldCompleteRowIfFilled(c)) continue;

            cell = c;
            return true;
        }

        return false;
    }

    void Boss_PylonShield()
    {
        if (!bossEnablePylonShield) return;
        if (!gameBoard || _castleData == null) return;

        StartCoroutine(TrackSnapshotTransition(Boss_PylonShieldRoutine(_roundLifecycleToken)));
    }

    void RefreshPylonShieldState()
    {
        bool pylonsAlive = gameBoard && gameBoard.CountObstaclesOfType(Board.ObstacleType.MagicPylon) > 0;

        _bossPylonShieldActive = pylonsAlive;

        if (enemyCastleUI)
            enemyCastleUI.SetMagicShieldActive(pylonsAlive);
    }

    void Boss_MagicExplosive()
    {
        if (!bossEnableMagicExplosive) return;
        if (!gameBoard || _castleData == null) return;

        StartCoroutine(TrackSnapshotTransition(Boss_MagicExplosiveRoutine(_roundLifecycleToken)));
    }

    bool TryPickBossObstacleCellExcluding(HashSet<Vector2Int> used, HashSet<int> usedRows,
                                       out Vector2Int cell, int avoidLastNEmptyInRow = 0, int maxTries = 250)
    {
        cell = default;

        for (int i = 0; i < maxTries; i++)
        {
            if (!TryPickBossObstacleCell(out cell, avoidLastNEmptyInRow))
                return false;

            if (used != null && used.Contains(cell))
                continue;

            if (usedRows != null && usedRows.Contains(cell.y))
                continue;

            return true;
        }

        cell = default;
        return false;
    }

    IEnumerator Boss_PylonShieldRoutine(int roundToken)
    {
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        float baseWarn = BossWarnSeconds();
        int blockedPlacements = 0;
        int want = Mathf.Max(1, _castleData.bossPylonCount);

        var used = new HashSet<Vector2Int>();
        int remaining = want;

        // Safety cap to avoid infinite loops if board is too full
        int batches = 0;
        int maxBatches = Mathf.Max(5, want * 5);

        while (remaining > 0 && batches < maxBatches)
        {
            if (!IsRoundActionTokenCurrent(roundToken))
                yield break;

            batches++;

            // Pick remaining cells for this batch
            var batchCells = new List<Vector2Int>(remaining);
            var usedRowsThisBatch = new HashSet<int>();

            for (int i = 0; i < remaining; i++)
            {
                // Prefer different rows
                bool picked = TryPickBossObstacleCellExcluding(used, usedRowsThisBatch, out var c, want)
                              || TryPickBossObstacleCellExcluding(used, null, out c, want);

                if (!picked)
                    break;

                used.Add(c);
                usedRowsThisBatch.Add(c.y);
                batchCells.Add(c);
            }

            if (batchCells.Count == 0)
                break;

            // Warn all at once
            float warn = BossWarnSecondsForBlockedRetry(baseWarn, blockedPlacements);
            PlayBossAbilityWarningSFX();
            for (int i = 0; i < batchCells.Count; i++)
                FlashBossWarning(batchCells[i], gameBoard.magicPylonSprite, warn);

            // Wait once
            if (warn > 0f)
                yield return new WaitForSeconds(warn);

            if (!IsRoundActionTokenCurrent(roundToken))
                yield break;

            while (IsRoundActionTokenCurrent(roundToken) && (_rowClearComboResolutionActive || IsGameplaySuspended))
                yield return null;
            if (!IsRoundActionTokenCurrent(roundToken)) yield break;

            // Spawn all at once
            int spawnedThisBatch = 0;
            var spawnedColsByRow = new Dictionary<int, List<int>>();
            for (int i = 0; i < batchCells.Count; i++)
            {
                if (gameBoard.TrySpawnMagicPylonObstacle(batchCells[i]))
                {
                    spawnedThisBatch++;
                    AddClearOriginColumn(spawnedColsByRow, batchCells[i]);
                }
            }

            blockedPlacements += Mathf.Max(0, batchCells.Count - spawnedThisBatch);

            RefreshPylonShieldState();
            bool rowClearStarted = ResolveFullRowsAfterBossObstacleSpawn(spawnedColsByRow);

            // If none spawned in this batch, don't loop forever
            if (spawnedThisBatch == 0)
                continue;

            if (rowClearStarted)
                yield return new WaitUntil(() => !_environmentRowClearResolving);

            if (!IsRoundActionTokenCurrent(roundToken))
                yield break;

            remaining -= spawnedThisBatch; // Retry only for those that failed
        }

        RefreshPylonShieldState(); // Final state refresh in case some spawned late in the process
    }

    IEnumerator Boss_MagicExplosiveRoutine(int roundToken)
    {
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        float baseWarn = BossWarnSeconds();
        int blockedPlacements = 0;
        var used = new HashSet<Vector2Int>(); // Used cells so retries don't keep flashing the same tile

        // Safety cap so it won't loop forever
        for (int attempts = 0; attempts < 10; attempts++)
        {
            if (!IsRoundActionTokenCurrent(roundToken))
                yield break;

            if (!TryPickBossObstacleCellExcluding(used, null, out var cell, 1))
                yield break;

            used.Add(cell);

            float warn = BossWarnSecondsForBlockedRetry(baseWarn, blockedPlacements);
            PlayBossAbilityWarningSFX();
            FlashBossWarning(cell, gameBoard.magicExplosiveSprite, warn);

            if (warn > 0f)
                yield return new WaitForSeconds(warn);

            if (!IsRoundActionTokenCurrent(roundToken))
                yield break;

            while (IsRoundActionTokenCurrent(roundToken) && (_rowClearComboResolutionActive || IsGameplaySuspended))
                yield return null;
            if (!IsRoundActionTokenCurrent(roundToken)) yield break;

            // If spawn fails, pick a new cell, flash again, and retry
            if (gameBoard.TrySpawnMagicExplosiveObstacle(
                    cell,
                    _castleData.bossExplosiveFuseSeconds,
                    _castleData.bossExplosiveRowClearBonusDamage,
                    _castleData.bossExplosiveDetonateVFXSprite,
                    _castleData.bossExplosiveDetonateSFX))
            {
                var spawnedColsByRow = new Dictionary<int, List<int>>();
                AddClearOriginColumn(spawnedColsByRow, cell);
                ResolveFullRowsAfterBossObstacleSpawn(spawnedColsByRow);
                yield break;
            }

            blockedPlacements++;
        }
    }

    void TryCastRandomBossAbility()
    {
        if (_castleData == null || !IsCastleBossForCurrentMode(_castleData)) return;

        // --- Weighted option pool path ---
        if (_castleData.useBossAbilityOptionPool &&
            _castleData.bossAbilityOptions != null &&
            _castleData.bossAbilityOptions.Length > 0)
        {
            if (TryPickBossAbilityKindFromPool(_castleData, out var pickedKind))
                LogAndExecuteBossAbility(pickedKind);

            return;
        }

        // --- Prototype behavior fallback ---
        var picks = new List<CastleData.BossAbilityKind>();

        if (_castleData.bossEnableRowBlast) picks.Add(CastleData.BossAbilityKind.RowBlast);
        if (_castleData.bossEnableFullBoardBlast) picks.Add(CastleData.BossAbilityKind.FullBoardBlast);
        if (_castleData.bossEnableLightningStrike) picks.Add(CastleData.BossAbilityKind.LightningStrike);
        if (_castleData.bossEnableSpawnTraps) picks.Add(CastleData.BossAbilityKind.SpawnTraps);
        if (_castleData.bossEnableInvulnerability) picks.Add(CastleData.BossAbilityKind.Invulnerability);
        if (_castleData.bossEnableGravityBoost) picks.Add(CastleData.BossAbilityKind.GravityBoost);
        if (_castleData.bossEnablePylonShield) picks.Add(CastleData.BossAbilityKind.PylonShield);
        if (_castleData.bossEnableMagicExplosive) picks.Add(CastleData.BossAbilityKind.MagicExplosive);
        if (_castleData.bossEnableForcedDuplication) picks.Add(CastleData.BossAbilityKind.ForcedDuplication);
        if (_castleData.bossEnableSpecialSiphon) picks.Add(CastleData.BossAbilityKind.SpecialSiphon);
        if (_castleData.bossEnableTeleport) picks.Add(CastleData.BossAbilityKind.Teleport);
        if (_castleData.bossEnableZipPad) picks.Add(CastleData.BossAbilityKind.ZipPad);
        if (_castleData.bossEnableRocksForEveryone) picks.Add(CastleData.BossAbilityKind.RocksForEveryone);

        for (int i = picks.Count - 1; i >= 0; i--)
        {
            if (!CanBossAbilityCurrentlyResolve(picks[i]))
                picks.RemoveAt(i);
        }

        if (picks.Count == 0) return;

        var pickedFallbackKind = picks[Random.Range(0, picks.Count)];

        LogAndExecuteBossAbility(pickedFallbackKind);
    }

    void LogAndExecuteBossAbility(CastleData.BossAbilityKind pickedKind)
    {
        if (battleLog && pickedKind != CastleData.BossAbilityKind.SpawnTraps)
            battleLog.LogBossAbility(pickedKind.ToString());

        if (enemyCastleUI && pickedKind != CastleData.BossAbilityKind.SpecialSiphon)
            enemyCastleUI.PlayBossAttackSprite();

        switch (pickedKind)
        {
            case CastleData.BossAbilityKind.RowBlast: Boss_RowBlastTop3(); break;
            case CastleData.BossAbilityKind.FullBoardBlast: Boss_FullBoardBlast(); break;
            case CastleData.BossAbilityKind.LightningStrike: Boss_LightningStrike(); break;
            case CastleData.BossAbilityKind.SpawnTraps: Boss_SpawnTraps(); break;
            case CastleData.BossAbilityKind.Invulnerability: Boss_Invulnerability(); break;
            case CastleData.BossAbilityKind.GravityBoost: Boss_GravityBoost(); break;
            case CastleData.BossAbilityKind.PylonShield: Boss_PylonShield(); break;
            case CastleData.BossAbilityKind.MagicExplosive: Boss_MagicExplosive(); break;
            case CastleData.BossAbilityKind.ForcedDuplication: Boss_ForcedDuplication(); break;
            case CastleData.BossAbilityKind.SpecialSiphon: Boss_SpecialSiphon(); break;
            case CastleData.BossAbilityKind.Teleport: Boss_Teleport(); break;
            case CastleData.BossAbilityKind.ZipPad: Boss_ZipPad(); break;
            case CastleData.BossAbilityKind.RocksForEveryone: PlayBossAbilityWarningSFX(); boulders.RequestBossVolley(); break;
        }
    }

    bool TryPickBossAbilityKindFromPool(CastleData cd, out CastleData.BossAbilityKind pickedKind)
    {
        pickedKind = default;

        // Build filtered active options
        var active = new List<CastleData.BossAbilityOption>(cd.bossAbilityOptions.Length);

        for (int i = 0; i < cd.bossAbilityOptions.Length; i++)
        {
            var opt = cd.bossAbilityOptions[i];

            // Respect existing toggles
            if (!IsBossAbilityEnabled(cd, opt.kind))
                continue;

            if (!CanBossAbilityCurrentlyResolve(opt.kind))
                continue;

            // Cooldown gate
            if (_bossNextReadyTime.TryGetValue(opt.kind, out float readyAt) && Time.time < readyAt)
                continue;

            // No-repeat gate
            if (!opt.allowRepeat && (int)_bossLastAbility != -1 && opt.kind == _bossLastAbility)
                continue;

            active.Add(opt);
        }

        // If everything got filtered out, repeat/cooldown but still respect toggles
        if (active.Count == 0)
        {
            for (int i = 0; i < cd.bossAbilityOptions.Length; i++)
            {
                var opt = cd.bossAbilityOptions[i];
                if (IsBossAbilityEnabled(cd, opt.kind) && CanBossAbilityCurrentlyResolve(opt.kind))
                    active.Add(opt);
            }
        }

        if (active.Count == 0)
            return false;

        var picked = PickWeightedBossAbilityOption(active);

        // Apply cooldown
        if (picked.cooldown > 0f)
            _bossNextReadyTime[picked.kind] = Time.time + picked.cooldown;

        _bossLastAbility = picked.kind;
        pickedKind = picked.kind;
        return true;
    }

    bool IsBossAbilityEnabled(CastleData cd, CastleData.BossAbilityKind kind)
    {
        switch (kind)
        {
            case CastleData.BossAbilityKind.RowBlast: return cd.bossEnableRowBlast;
            case CastleData.BossAbilityKind.FullBoardBlast: return cd.bossEnableFullBoardBlast;
            case CastleData.BossAbilityKind.LightningStrike: return cd.bossEnableLightningStrike;
            case CastleData.BossAbilityKind.SpawnTraps: return cd.bossEnableSpawnTraps;
            case CastleData.BossAbilityKind.Invulnerability: return cd.bossEnableInvulnerability;
            case CastleData.BossAbilityKind.GravityBoost: return cd.bossEnableGravityBoost;
            case CastleData.BossAbilityKind.PylonShield: return cd.bossEnablePylonShield;
            case CastleData.BossAbilityKind.MagicExplosive: return cd.bossEnableMagicExplosive;
            case CastleData.BossAbilityKind.ForcedDuplication: return cd.bossEnableForcedDuplication;
            case CastleData.BossAbilityKind.SpecialSiphon: return cd.bossEnableSpecialSiphon;
            case CastleData.BossAbilityKind.Teleport: return cd.bossEnableTeleport;
            case CastleData.BossAbilityKind.ZipPad: return cd.bossEnableZipPad;
            case CastleData.BossAbilityKind.RocksForEveryone: return cd.bossEnableRocksForEveryone;
            default: return false;
        }
    }

    bool CanBossAbilityCurrentlyResolve(CastleData.BossAbilityKind kind)
    {
        switch (kind)
        {
            case CastleData.BossAbilityKind.RocksForEveryone:
                return boulders && boulders.CanSpawnVolley;
            case CastleData.BossAbilityKind.SpecialSiphon:
                if (_specialSiphonActive)
                    return false;

                if (levelModifierController && levelModifierController.BlocksSpecialUsage)
                    return false;

                return specialGaugeMax > 0f && specialGauge > 0.001f;

            case CastleData.BossAbilityKind.Teleport:
                if (_castleData == null || !gameBoard)
                    return false;

                return gameBoard.HasTeleportableMonsterDestination(
                    _castleData.bossTeleportDestinationExcludedTopRows,
                    _castleData.bossTeleportDestinationExcludedBottomRows,
                    requireNonCompletingDestination: true);

            case CastleData.BossAbilityKind.ZipPad:
                if (_castleData == null || !gameBoard)
                    return false;

                return gameBoard.HasAnyFloorEffectSpawnCell(
                    _castleData.bossZipPadExcludedTopRows,
                    _castleData.bossZipPadExcludedBottomRows,
                    requireEmpty: true);

            default:
                return true;
        }
    }

    CastleData.BossAbilityOption PickWeightedBossAbilityOption(List<CastleData.BossAbilityOption> options)
    {
        int total = 0;
        for (int i = 0; i < options.Count; i++)
            total += Mathf.Max(1, options[i].weight);

        int roll = Random.Range(0, total);

        for (int i = 0; i < options.Count; i++)
        {
            roll -= Mathf.Max(1, options[i].weight);
            if (roll < 0) return options[i];
        }

        return options[0];
    }

    float BossWarnSeconds()
    {
        return (_castleData != null) ? Mathf.Max(0f, _castleData.bossAbilityWarningSeconds) : 3f;
    }

    float BossWarnSecondsForBlockedRetry(float baseWarnSeconds, int blockedPlacements)
    {
        if (baseWarnSeconds <= 0f)
            return 0f;

        float multiplier = Mathf.Pow(0.67f, Mathf.Max(0, blockedPlacements));
        return Mathf.Max(0.1f, baseWarnSeconds * multiplier);
    }

    float BlastWarningSeconds() => Mathf.Max(0f, BossWarnSeconds() - 1f);

    Sprite PickWarningSprite(Sprite preferred)
    {
        if (preferred) return preferred;
        if (_castleData != null && _castleData.bossLightningWarningSprite) return _castleData.bossLightningWarningSprite;
        return null;
    }

    void PlayBossAbilityWarningSFX()
    {
        if (AudioManager.I) AudioManager.I.PlayBossAbilityCast();
    }

    int GetHighestAliveMonsterRow()
    {
        int highest = -1;
        for (int x = 0; x < gameBoard.width; x++)
            for (int y = gameBoard.height - 1; y >= 0; y--)
            {
                var c = new Vector2Int(x, y);
                if (gameBoard.TryGetMonster(c, out var mi) && mi.data && mi.hp > 0f)
                {
                    if (y > highest) highest = y;
                    break; // Higher rows checked first per column
                }
            }
        return highest;
    }

    void Boss_RowBlastTop3()
    {
        if (_castleData == null || gameBoard == null) return;

        int highest = GetHighestAliveMonsterRow();
        int yTop = (highest <= 1) ? 2 : highest;
        int y0 = Mathf.Clamp(yTop, 0, gameBoard.height - 1);
        int y1 = Mathf.Clamp(yTop - 1, 0, gameBoard.height - 1);
        int y2 = Mathf.Clamp(yTop - 2, 0, gameBoard.height - 1);

        float dmg = GetScaledBossAbilityDamage(Mathf.Max(0f, _castleData.bossRowBlastDamage));

        var targets = new List<Vector2Int>();
        for (int x = 0; x < gameBoard.width; x++)
        {
            targets.Add(new Vector2Int(x, y0));
            targets.Add(new Vector2Int(x, y1));
            targets.Add(new Vector2Int(x, y2));
        }

        StartCoroutine(TrackSnapshotTransition(BossRowBlastWarnThenDamage(
            targets,
            dmg,
            PickWarningSprite(_castleData.bossRowBlastWarningSprite),
            _roundLifecycleToken
        )));
    }

    void Boss_FullBoardBlast()
    {
        if (_castleData == null || gameBoard == null) return;

        float dmg = GetScaledBossAbilityDamage(Mathf.Max(0f, _castleData.bossFullBoardDamage));
        float warn = BlastWarningSeconds();

        // Collect only occupied monster cells (hp > 0)
        var targets = new List<Vector2Int>();
        for (int x = 0; x < gameBoard.width; x++)
        {
            for (int y = 0; y < gameBoard.height; y++)
            {
                var c = new Vector2Int(x, y);

                if (gameBoard.TryGetMonster(c, out var inst) && inst.hp > 0f)
                    targets.Add(c);
            }
        }

        if (targets.Count == 0) return;

        StartCoroutine(TrackSnapshotTransition(BossFullBoardBlastWarnThenDamage(targets, dmg, warn, _roundLifecycleToken)));
    }

    IEnumerator BossRowBlastWarnThenDamage(List<Vector2Int> targets, float damage, Sprite warningSprite, int roundToken)
    {
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        float warn = BlastWarningSeconds();

        if (warningSprite != null)
        {
            PlayBossAbilityWarningSFX();
            foreach (var c in targets)
                if (gameBoard.InBounds(c))
                    FlashBossWarning(c, warningSprite, warn);
        }

        yield return new WaitForSeconds(warn);

        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        if (AudioManager.I) AudioManager.I.PlayBossRowBlastHit();

        foreach (var c in targets)
            if (gameBoard.InBounds(c))
                gameBoard.DamageTile(c, damage, Board.DamageSource.BossAbility);
    }

    IEnumerator BossFullBoardBlastWarnThenDamage(List<Vector2Int> targets, float dmg, float warn, int roundToken)
    {
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        PlayBossAbilityWarningSFX(); // SFX at warning start

        Sprite sprite = _castleData.bossFullBoardWarningSprite;
        foreach (var c in targets)
            FlashBossWarning(c, sprite, warn);

        yield return new WaitForSeconds(warn);

        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        if (AudioManager.I) AudioManager.I.PlayBossBoardBlastHit();

        foreach (var c in targets)
            gameBoard.DamageTile(c, dmg, Board.DamageSource.BossAbility);
    }

    void Boss_LightningStrike()
    {
        int highest = GetHighestAliveMonsterRow();
        if (highest < 0) return;

        int minY = Mathf.Max(0, highest - 2);
        int maxY = Mathf.Min(gameBoard.height - 1, highest);

        // Pick an empty tile in that band
        var candidates = new List<Vector2Int>();
        for (int x = 0; x < gameBoard.width; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                var c = new Vector2Int(x, y);
                if (!gameBoard.IsFree(c) && gameBoard.TryGetMonster(c, out var inst) && inst.data != null && inst.hp > 0f)
                    candidates.Add(c);
            }
        }

        if (candidates.Count == 0) return;

        int minTargets = Mathf.Max(1, _castleData.bossLightningTargetsMin);
        int maxTargets = Mathf.Max(minTargets, _castleData.bossLightningTargetsMax);

        // How many unique cells to strike this cast
        int strikes = Random.Range(minTargets, maxTargets + 1);
        strikes = Mathf.Min(strikes, candidates.Count);

        for (int i = 0; i < strikes; i++)
        {
            int pickIndex = Random.Range(0, candidates.Count);
            var target = candidates[pickIndex];
            candidates.RemoveAt(pickIndex); // ensures uniqueness

            float warn = BossWarnSeconds();
            StartCoroutine(TrackSnapshotTransition(BossLightningRoutine(target, warn, _roundLifecycleToken)));
        }

    }

    void FlashBossWarning(Vector2Int cell, Sprite sprite, float seconds)
    {
        if (!sprite) return;

        float toggle = (_castleData != null) ? Mathf.Max(0.02f, _castleData.bossWarningToggleInterval) : 0.16f;
        gameBoard.FlashWarningAtCell(cell, sprite, seconds, toggleInterval: toggle);
    }

    IEnumerator BossDelayedDamageRoutine(List<Vector2Int> targets, float damage, Sprite warningSprite, int roundToken)
    {
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        float warn = BossWarnSeconds();

        if (warningSprite != null)
        {
            PlayBossAbilityWarningSFX();
            foreach (var c in targets)
                if (gameBoard.InBounds(c))
                    FlashBossWarning(c, warningSprite, warn);
        }

        yield return new WaitForSeconds(warn);

        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        foreach (var c in targets)
            if (gameBoard.InBounds(c))
                gameBoard.DamageTile(c, damage, Board.DamageSource.BossAbility);
    }

    IEnumerator BossLightningRoutine(Vector2Int cell, float warningSeconds, int roundToken)
    {
        if (_castleData == null || gameBoard == null) yield break;
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        // Warning flash
        if (_castleData.bossLightningWarningSprite)
        {
            PlayBossAbilityWarningSFX();
            FlashBossWarning(cell, _castleData.bossLightningWarningSprite, warningSeconds);
        }

        yield return new WaitForSeconds(warningSeconds);

        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        if (AudioManager.I) AudioManager.I.PlayBossLightningStrike();

        // Initial impact damage if a monster is there now (even if it was empty when chosen)
        float initial = GetScaledBossAbilityDamage(Mathf.Max(0f, _castleData.bossLightningInitialDamage));

        if (initial > 0f) gameBoard.DamageTile(cell, initial, Board.DamageSource.FloorLightning);

        // Spawn temporary hazard (ticks) without destroying monsters
        float tickDmg = GetScaledBossFloorEffectDamage(Mathf.Max(0f, _castleData.bossLightningTickDamage));
        float interval = Mathf.Max(0.05f, _castleData.bossLightningTickInterval);
        float duration = Mathf.Max(0.05f, _castleData.bossLightningHazardDuration);

        int ticks = Mathf.CeilToInt(duration / interval);
        // This layer owns its own ticks and expiration, including after save/load.
        gameBoard.AddBossLightning(cell, tickDmg, interval, ticks);
    }

    struct TrapSpawnBatch
    {
        public CastleData.BossTrapKind kind;
        public List<Vector2Int> cells;
    }

    void Boss_SpawnTraps()
    {
        if (obstacleManager == null || gameBoard == null || _castleData == null) return;

        if (bossEnableMagicExplosive)
            Boss_MagicExplosive();

        var castOpt = GetBossTrapOptionForThisSpawn();
        StartCoroutine(TrackSnapshotTransition(BossSpawnTrapsSplitWithWarningRoutine(castOpt, _roundLifecycleToken)));
    }

    void FlashBossTrapWarning(Vector2Int cell, Sprite sprite, float seconds)
    {
        if (!sprite) return;

        float toggle = (_castleData != null) ? Mathf.Max(0.02f, _castleData.bossWarningToggleInterval) : 0.16f;
        gameBoard.FlashWarningAtCell(cell, sprite, seconds, toggleInterval: toggle, alpha: 0.65f);
    }

    CastleData.BossTrapSpawnOption GetBossTrapOptionForThisSpawn()
    {
        if (_castleData.useBossTrapOptionPool && _castleData.bossTrapOptions != null && _castleData.bossTrapOptions.Length > 0)
            return PickWeightedBossTrapOption(_castleData.bossTrapOptions);

        // Build a fallback option using the legacy single-choice fields
        CastleData.BossTrapSpawnOption opt;
        opt.kind = _castleData.bossTrapKind;
        opt.pattern = _castleData.bossTrapPattern;
        opt.weight = 1;
        return opt;
    }

    IEnumerator BossSpawnTrapsSplitWithWarningRoutine(CastleData.BossTrapSpawnOption castOpt, int roundToken)
    {
        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        float warn = BossWarnSeconds();

        var reserved = new HashSet<Vector2Int>();
        var batches = new List<TrapSpawnBatch>();

        // Decide how many placements based on the selected pattern
        int count =
            (castOpt.pattern == CastleData.BossTrapPattern.Single)
            ? Mathf.Max(0, _castleData.bossTrapCountPerUse)
            : Mathf.Max(0, _castleData.bossTrapCountPerClusterUse);

        for (int i = 0; i < count; i++)
        {
            if (TryPickBossTrapClusterCells(castOpt.kind, castOpt.pattern, reserved, out var cells))
            {
                foreach (var c in cells) reserved.Add(c);
                batches.Add(new TrapSpawnBatch { kind = castOpt.kind, cells = cells });
            }
        }

        if (batches.Count == 0)
            yield break;

        if (battleLog)
            battleLog.LogBossTrapAbility(castOpt.kind);

        // Warning flash
        PlayBossAbilityWarningSFX();

        foreach (var b in batches)
        {
            var warnSprite = GetTrapWarningSprite(b.kind);
            if (!warnSprite) continue;

            foreach (var c in b.cells)
                if (gameBoard.InBounds(c))
                    FlashBossTrapWarning(c, warnSprite, warn);
        }

        yield return new WaitForSeconds(warn);

        if (!IsRoundActionTokenCurrent(roundToken))
            yield break;

        // Place after warning ends
        foreach (var b in batches)
            PlaceBossTrapCells(b.kind, b.cells);
    }

    bool TryPickBossTrapClusterCells(
    CastleData.BossTrapKind kind,
    CastleData.BossTrapPattern pattern,
    HashSet<Vector2Int> reserved,
    out List<Vector2Int> cellsOut)
    {
        cellsOut = null;
        int attempts = 250;
        int stoneTopBuffer = 7; // Number of rows from the top to avoid when spawning stone traps
        int maxStoneY = Mathf.Max(0, gameBoard.height - 1 - stoneTopBuffer);

        // Require free cells in the first pass to maximize fairness
        for (int k = 0; k < attempts; k++)
        {
            var cells = MakePatternCells(pattern, kind, maxStoneY);
            if (cells == null || cells.Count == 0) continue;

            if (AllCellsValid(cells, kind, reserved, requireFreeCells: true))
            {
                cellsOut = cells;
                return true;
            }
        }

        // Allowed to spawn on occupied cells in fallback pass, except stone traps (to avoid unfair insta-deaths)
        bool allowOccupied = (kind != CastleData.BossTrapKind.Stone);

        if (allowOccupied)
        {
            for (int k = 0; k < attempts; k++)
            {
                var cells = MakePatternCells(pattern, kind, maxStoneY);
                if (cells == null || cells.Count == 0) continue;

                if (AllCellsValid(cells, kind, reserved, requireFreeCells: false))
                {
                    cellsOut = cells;
                    return true;
                }
            }
        }

        return false;

        bool AllCellsValid(List<Vector2Int> cells, CastleData.BossTrapKind knd, HashSet<Vector2Int> res, bool requireFreeCells)
        {
            foreach (var c in cells)
            {
                if (!gameBoard.InBounds(c)) return false;
                if (res != null && res.Contains(c)) return false;
                if (gameBoard.HasFloorEffect(c)) return false; // Never stack floor effects

                // Stone obstacles must spawn into free cells 
                if (knd == CastleData.BossTrapKind.Stone)
                {
                    if (!gameBoard.IsFree(c)) return false;
                    if (c.y > maxStoneY) return false;
                    continue;
                }

                // Prefer empty first pass, allow occupied only in fallback pass
                if (requireFreeCells && !gameBoard.IsFree(c))
                    return false;
            }

            return true;
        }

        List<Vector2Int> MakePatternCells(CastleData.BossTrapPattern pat, CastleData.BossTrapKind knd, int maxStoneRowY)
        {
            int maxY = (knd == CastleData.BossTrapKind.Stone) ? maxStoneRowY : (gameBoard.height - 1);
            maxY = Mathf.Clamp(maxY, 0, gameBoard.height - 1);

            // Bottom-biased random cell
            Vector2Int PickOne()
            {
                int x = Random.Range(0, gameBoard.width);

                int y = Mathf.FloorToInt(Mathf.Pow(Random.value, 2.0f) * (maxY + 1));
                y = Mathf.Clamp(y, 0, maxY);

                return new Vector2Int(x, y);
            }

            var a = PickOne(); // Anchor point

            switch (pat)
            {
                case CastleData.BossTrapPattern.Single:
                    return new List<Vector2Int> { a };

                case CastleData.BossTrapPattern.Square2x2:
                    return new List<Vector2Int>
            {
                a,
                new Vector2Int(a.x + 1, a.y),
                new Vector2Int(a.x, a.y + 1),
                new Vector2Int(a.x + 1, a.y + 1),
            };

                case CastleData.BossTrapPattern.Line4_H:
                    return new List<Vector2Int>
            {
                a,
                new Vector2Int(a.x + 1, a.y),
                new Vector2Int(a.x + 2, a.y),
                new Vector2Int(a.x + 3, a.y),
            };

                case CastleData.BossTrapPattern.Line4_V:
                    return new List<Vector2Int>
            {
                a,
                new Vector2Int(a.x, a.y + 1),
                new Vector2Int(a.x, a.y + 2),
                new Vector2Int(a.x, a.y + 3),
            };

                case CastleData.BossTrapPattern.Line4:
                    return (Random.value < 0.5f)
                        ? new List<Vector2Int>
                        {
                    a,
                    new Vector2Int(a.x + 1, a.y),
                    new Vector2Int(a.x + 2, a.y),
                    new Vector2Int(a.x + 3, a.y),
                        }
                        : new List<Vector2Int>
                        {
                    a,
                    new Vector2Int(a.x, a.y + 1),
                    new Vector2Int(a.x, a.y + 2),
                    new Vector2Int(a.x, a.y + 3),
                        };

                case CastleData.BossTrapPattern.Line4_Random:
                    {
                        var cells = new List<Vector2Int>(4);
                        var used = new HashSet<Vector2Int>();

                        int tries = 0;
                        while (cells.Count < 4 && tries++ < 50)
                        {
                            var c = PickOne();
                            if (used.Add(c))
                                cells.Add(c);
                        }

                        return (cells.Count == 4) ? cells : null;
                    }
            }

            return new List<Vector2Int> { a };
        }
    }

    void PlaceBossTrapCells(CastleData.BossTrapKind kind, List<Vector2Int> cells)
    {
        foreach (var c in cells)
        {
            switch (kind)
            {
                case CastleData.BossTrapKind.Stone:
                    gameBoard.TrySpawnStoneObstacle(c, obstacleManager.stoneHitsToBreak);
                    break;

                case CastleData.BossTrapKind.Spike:
                    gameBoard.SetFloorEffect(c, Board.FloorEffectType.Spike,
                        GetScaledBossFloorEffectDamage(obstacleManager.spikeOneShotDamage), 1f, 1);
                    break;

                case CastleData.BossTrapKind.Poison:
                    gameBoard.SetFloorEffect(c, Board.FloorEffectType.Poison,
                        GetScaledBossFloorEffectDamage(obstacleManager.poisonTickDamage), obstacleManager.poisonTickInterval, obstacleManager.poisonTicks);
                    break;

                case CastleData.BossTrapKind.Fire:
                    gameBoard.SetFloorEffect(c, Board.FloorEffectType.Burn,
                        GetScaledBossFloorEffectDamage(obstacleManager.fireTickDamage), obstacleManager.fireTickInterval, obstacleManager.fireTicks);
                    break;
            }
        }
    }

    CastleData.BossTrapSpawnOption PickWeightedBossTrapOption(CastleData.BossTrapSpawnOption[] options)
    {
        int total = 0;
        for (int i = 0; i < options.Length; i++)
            total += Mathf.Max(1, options[i].weight);

        int roll = Random.Range(0, total);

        for (int i = 0; i < options.Length; i++)
        {
            roll -= Mathf.Max(1, options[i].weight);
            if (roll < 0) return options[i];
        }

        return options[0];
    }

    Sprite GetTrapWarningSprite(CastleData.BossTrapKind kind)
    {
        if (!gameBoard) return null;

        switch (kind)
        {
            case CastleData.BossTrapKind.Spike: return gameBoard.spikeSpriteHigh;
            case CastleData.BossTrapKind.Poison: return gameBoard.poisonBorderSprite;
            case CastleData.BossTrapKind.Fire: return gameBoard.fireBorderSprite;
            case CastleData.BossTrapKind.Lightning: return gameBoard.lightningBorderSprite;
            case CastleData.BossTrapKind.Stone: return gameBoard.stoneUndamagedSprite;
            default: return null;
        }
    }

    void Boss_Invulnerability()
    {
        if (_castleData == null) return;

        if (bossEnablePylonShield)
        {
            Boss_PylonShield();
            return;
        }

        if (enemyCastleUI == null) return;

        PlayBossAbilityWarningSFX();
        enemyCastleUI.StartInvulnerability(_castleData.bossInvulnDuration);
    }

    void Boss_ForcedDuplication()
    {
        if (_castleData == null) return;

        int minPieces = Mathf.Max(1, _castleData.bossForcedDuplicationMinPieces);
        int maxPieces = Mathf.Max(minPieces, _castleData.bossForcedDuplicationMaxPieces);
        int duplicateCount = Random.Range(minPieces, maxPieces + 1);

        if (!TryStartForcedDuplication(duplicateCount))
            return;

        PlayForcedDuplicationSFX();
    }

    void PlayForcedDuplicationSFX()
    {
        if (AudioManager.I && duplicationSFX)
        {
            AudioManager.I.PlaySFX(duplicationSFX, duplicationSFXVolume, pitch: 1f, jitter: false);
            return;
        }

        PlayBossAbilityWarningSFX();
    }

    void Boss_Teleport()
    {
        if (_castleData == null || gameBoard == null) return;

        int excludedTopRows = Mathf.Max(0, _castleData.bossTeleportDestinationExcludedTopRows);
        int excludedBottomRows = Mathf.Max(0, _castleData.bossTeleportDestinationExcludedBottomRows);

        gameBoard.GetMonsterCellsNonAlloc(_bossTeleportTargetScratch, includeDead: false);
        for (int i = _bossTeleportTargetScratch.Count - 1; i >= 0; i--)
        {
            if (!gameBoard.HasTeleportDestinationForMonster(
                _bossTeleportTargetScratch[i],
                excludedTopRows,
                excludedBottomRows,
                requireNonCompletingDestination: true))
            {
                _bossTeleportTargetScratch.RemoveAt(i);
            }
        }

        if (_bossTeleportTargetScratch.Count == 0)
            return;

        ShuffleVectorCells(_bossTeleportTargetScratch);

        int minTargets = Mathf.Max(1, _castleData.bossTeleportTargetsMin);
        int maxTargets = Mathf.Max(minTargets, _castleData.bossTeleportTargetsMax);
        int targetCount = Mathf.Min(_bossTeleportTargetScratch.Count, Random.Range(minTargets, maxTargets + 1));

        var targets = new List<Vector2Int>(targetCount);
        for (int i = 0; i < targetCount; i++)
            targets.Add(_bossTeleportTargetScratch[i]);

        StartCoroutine(TrackSnapshotTransition(BossTeleportRoutine(targets, excludedTopRows, excludedBottomRows, _roundLifecycleToken)));
    }

    IEnumerator BossTeleportRoutine(List<Vector2Int> targets, int excludedTopRows, int excludedBottomRows, int roundToken)
    {
        if (targets == null || targets.Count == 0 || !gameBoard || !IsRoundActionTokenCurrent(roundToken))
            yield break;

        float warningSeconds = Mathf.Max(0.1f, _castleData ? _castleData.bossTeleportWarningSeconds : 2f);
        float toggle = (_castleData != null) ? Mathf.Max(0.02f, _castleData.bossWarningToggleInterval) : 0.16f;
        Sprite warningSprite = gameBoard.teleportWarningSprite
            ? gameBoard.teleportWarningSprite
            : PickWarningSprite(null);

        PlayBossAbilityWarningSFX();

        if (warningSprite)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                if (gameBoard.InBounds(targets[i]))
                {
                    gameBoard.FlashRotatingWarningAtCell(
                        targets[i],
                        warningSprite,
                        warningSeconds,
                        toggle,
                        0.8f,
                        bossTeleportWarningRotationDegreesPerSecond);
                }
            }
        }

        yield return new WaitForSeconds(warningSeconds);

        if (!IsRoundActionTokenCurrent(roundToken) || !gameBoard)
            yield break;

        for (int i = 0; i < targets.Count; i++)
        {
            Vector2Int source = targets[i];
            gameBoard.TryTeleportMonsterToRandomDestination(
                source,
                excludedTopRows,
                excludedBottomRows,
                requireNonCompletingDestination: true,
                out _,
                playSfx: true);
        }
    }

    void Boss_ZipPad()
    {
        if (_castleData == null || gameBoard == null) return;

        if (!gameBoard.TryGetPreferredZipPadBossSpawnCell(
            _castleData.bossZipPadExcludedTopRows,
            _castleData.bossZipPadExcludedBottomRows,
            out var cell))
            return;

        if (!gameBoard.SetFloorEffect(cell, Board.FloorEffectType.ZipPad, 0f, 1f, -1))
            return;

        PlayZipPadSpawnSFX();
    }

    void PlayZipPadSpawnSFX()
    {
        if (AudioManager.I && zipPadSpawnSFX)
        {
            AudioManager.I.PlaySFX(zipPadSpawnSFX, zipPadSpawnSFXVolume, pitch: 1f, jitter: false);
            return;
        }

        PlayBossAbilityWarningSFX();
    }

    void ShuffleVectorCells(List<Vector2Int> cells)
    {
        if (cells == null) return;

        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }
    }

    void Boss_SpecialSiphon()
    {
        if (_castleData == null) return;
        if (!CanBossAbilityCurrentlyResolve(CastleData.BossAbilityKind.SpecialSiphon)) return;

        StopSpecialSiphonChannel(forceDestroyParticles: false);
        _specialSiphonCR = StartCoroutine(SpecialSiphonRoutine(_roundLifecycleToken));
    }

    IEnumerator SpecialSiphonRoutine(int roundToken)
    {
        _specialSiphonActive = true;
        if (enemyCastleUI)
            enemyCastleUI.StartBossChannelAttackSprite();
        PlaySpecialSiphonLoopSFX();
        StartSpecialSiphonParticles();

        while (IsRoundActionTokenCurrent(roundToken) && specialGauge > 0.001f)
        {
            float drainPerSecond = GetSpecialSiphonGaugeDrainPerSecond();
            if (drainPerSecond > 0f)
            {
                float nextGauge = Mathf.Max(0f, specialGauge - drainPerSecond * Time.deltaTime);
                if (Mathf.Abs(nextGauge - specialGauge) > 0.0001f)
                    SetSpecialGaugeImmediate(nextGauge, playGaugeFullSFX: false);
            }

            UpdateSpecialSiphonLoopSFXVolume();
            yield return null;
        }

        _specialSiphonCR = null;
        StopSpecialSiphonChannel(
            forceDestroyParticles: !IsRoundActionTokenCurrent(roundToken),
            stopRoutine: false);
    }

    float GetSpecialSiphonGaugeDrainPerSecond()
    {
        if (!_castleData)
            return 0f;

        float percent = Mathf.Clamp01(_castleData.bossSpecialSiphonGaugeDrainPercentPerSecond);
        return Mathf.Max(0f, specialGaugeMax * percent);
    }

    void StopSpecialSiphonChannel(bool forceDestroyParticles, bool stopRoutine = true)
    {
        if (stopRoutine && _specialSiphonCR != null)
        {
            StopCoroutine(_specialSiphonCR);
            _specialSiphonCR = null;
        }

        _specialSiphonActive = false;
        StopSpecialSiphonLoopSFX();
        if (enemyCastleUI)
            enemyCastleUI.StopBossChannelAttackSprite();
        StopSpecialSiphonParticles(forceDestroyParticles);
    }

    void PlaySpecialSiphonLoopSFX()
    {
        if (!specialSiphonLoopSFX)
        {
            PlayBossAbilityWarningSFX();
            return;
        }

        AudioSource source = EnsureSpecialSiphonAudioSource();
        if (!source) return;

        if (source.isPlaying && source.clip == specialSiphonLoopSFX)
            return;

        source.Stop();
        source.clip = specialSiphonLoopSFX;
        source.loop = true;
        source.pitch = 1f;
        source.spatialBlend = 0f;
        UpdateSpecialSiphonLoopSFXVolume();
        source.Play();
    }

    AudioSource EnsureSpecialSiphonAudioSource()
    {
        if (_specialSiphonAudioSource)
            return _specialSiphonAudioSource;

        _specialSiphonAudioSource = gameObject.AddComponent<AudioSource>();
        _specialSiphonAudioSource.playOnAwake = false;
        _specialSiphonAudioSource.loop = true;
        _specialSiphonAudioSource.spatialBlend = 0f;

        if (AudioManager.I && AudioManager.I.sfxGroup)
            _specialSiphonAudioSource.outputAudioMixerGroup = AudioManager.I.sfxGroup;

        return _specialSiphonAudioSource;
    }

    void UpdateSpecialSiphonLoopSFXVolume()
    {
        if (!_specialSiphonAudioSource)
            return;

        float volume = Mathf.Clamp01(specialSiphonLoopSFXVolume);
        if (AudioManager.I)
            volume *= AudioManager.I.masterVolume * AudioManager.I.sfxVolume;

        _specialSiphonAudioSource.volume = volume;
    }

    void StopSpecialSiphonLoopSFX()
    {
        if (!_specialSiphonAudioSource)
            return;

        _specialSiphonAudioSource.Stop();
        _specialSiphonAudioSource.clip = null;
        _specialSiphonAudioSource.pitch = 1f;
    }

    void StartSpecialSiphonParticles()
    {
        if (!specialSiphonParticlePrefab)
            return;

        RectTransform targetRect = GetSpecialSiphonParticleTargetRect();
        Slider sourceSlider = specialGaugeSlider ? specialGaugeSlider : specialSlider;
        RectTransform sourceFallbackRect = specialGaugeFillImage
            ? specialGaugeFillImage.rectTransform
            : (sourceSlider ? sourceSlider.transform as RectTransform : null);

        if (!targetRect || (!sourceSlider && !sourceFallbackRect))
            return;

        if (!_specialSiphonParticleInstance)
        {
            _specialSiphonParticleInstance = Instantiate(specialSiphonParticlePrefab);
            _specialSiphonParticleInstance.name = "SpecialSiphon_ParticleSystem_Runtime";
            _specialSiphonParticleInstance.transform.localScale *= Mathf.Max(0.001f, specialSiphonParticleWorldScale);
            _specialSiphonParticles = _specialSiphonParticleInstance.GetComponent<SpecialSiphonParticleController>();
            if (!_specialSiphonParticles)
                _specialSiphonParticles = _specialSiphonParticleInstance.AddComponent<SpecialSiphonParticleController>();
        }
        else if (!_specialSiphonParticles)
        {
            _specialSiphonParticles = _specialSiphonParticleInstance.GetComponent<SpecialSiphonParticleController>();
            if (!_specialSiphonParticles)
                _specialSiphonParticles = _specialSiphonParticleInstance.AddComponent<SpecialSiphonParticleController>();
        }

        if (!_specialSiphonParticles)
            return;

        _specialSiphonParticles.Configure(
            sourceSlider,
            sourceFallbackRect,
            targetRect,
            Camera.main,
            specialSiphonParticleSpeed,
            specialSiphonParticleArrivalRadius,
            specialSiphonParticleSortingOrder,
            specialSiphonParticlePopSFXClips,
            specialSiphonParticlePopSFXVolume,
            GetSpecialSiphonOverlayVisibilityBlockers());

        _specialSiphonParticles.Begin();
    }

    GameObject[] GetSpecialSiphonOverlayVisibilityBlockers()
    {
        return pausePanel ? new[] { pausePanel } : null;
    }

    void StopSpecialSiphonParticles(bool forceDestroy)
    {
        if (!_specialSiphonParticleInstance)
            return;

        if (forceDestroy)
        {
            if (_specialSiphonParticles)
                _specialSiphonParticles.ForceDestroy();
            else
                Destroy(_specialSiphonParticleInstance);

            _specialSiphonParticles = null;
            _specialSiphonParticleInstance = null;
            return;
        }

        if (_specialSiphonParticles)
            _specialSiphonParticles.StopEmittingAndDrain();
    }

    RectTransform GetSpecialSiphonParticleTargetRect()
    {
        if (!enemyCastleUI)
            return null;

        if (enemyCastleUI.bossOverlayImage && enemyCastleUI.bossOverlayImage.enabled)
            return enemyCastleUI.bossOverlayImage.rectTransform;

        return enemyCastleUI.castleImage ? enemyCastleUI.castleImage.rectTransform : null;
    }

    void CacheBossAbilityEffectDefaults()
    {
        if (bossGravityIncreasedImage)
        {
            _bossAbilityEffectDefaultSprite = bossGravityIncreasedImage.sprite;
            _bossAbilityEffectDefaultColor = bossGravityIncreasedImage.color;
            _bossAbilityEffectDefaultScale = bossGravityIncreasedImage.transform.localScale;
            _bossAbilityEffectDefaultRotation = bossGravityIncreasedImage.transform.localRotation;

            if (!bossForcedDuplicationSprite)
                bossForcedDuplicationSprite = _bossAbilityEffectDefaultSprite;
        }

        if (duplicateCountText)
        {
            _duplicateCountDefaultColor = duplicateCountText.color;
            _duplicateCountDefaultScale = duplicateCountText.transform.localScale;
        }
    }

    Sprite GetBossGravityEffectSprite()
    {
        if (bossGravityIncreasedSprite)
            return bossGravityIncreasedSprite;

        return _bossAbilityEffectDefaultSprite;
    }

    Sprite GetForcedDuplicationEffectSprite()
    {
        if (bossForcedDuplicationSprite)
            return bossForcedDuplicationSprite;

        return _bossAbilityEffectDefaultSprite;
    }

    void RefreshBossAbilityEffectVisual()
    {
        if (!bossGravityIncreasedImage)
        {
            _bossAbilityEffectOwner = BossAbilityEffectOwner.None;
            return;
        }

        BossAbilityEffectOwner owner = BossAbilityEffectOwner.None;
        Sprite sprite = null;

        if (IsForcedDuplicationActive)
        {
            owner = BossAbilityEffectOwner.ForcedDuplication;
            sprite = GetForcedDuplicationEffectSprite();
        }
        else if (_bossGravityVisualActive)
        {
            owner = BossAbilityEffectOwner.GravityBoost;
            sprite = GetBossGravityEffectSprite();
        }

        BossAbilityEffectOwner previousOwner = _bossAbilityEffectOwner;
        _bossAbilityEffectOwner = owner;

        if (owner == BossAbilityEffectOwner.None)
        {
            bossGravityIncreasedImage.enabled = true;
            ResetBossAbilityEffectTransform();
            SetBossAbilityEffectAlpha(1f);
            bossGravityIncreasedImage.gameObject.SetActive(false);
            return;
        }

        if (previousOwner != owner)
            ResetBossAbilityEffectTransform();

        if (sprite)
            bossGravityIncreasedImage.sprite = sprite;

        bossGravityIncreasedImage.enabled = true;
        bossGravityIncreasedImage.gameObject.SetActive(true);
        bossGravityIncreasedImage.transform.localScale = _bossAbilityEffectDefaultScale;
        SetBossAbilityEffectAlpha(1f);

        if (owner != BossAbilityEffectOwner.ForcedDuplication)
            bossGravityIncreasedImage.transform.localRotation = _bossAbilityEffectDefaultRotation;
    }

    void ResetBossAbilityEffectTransform()
    {
        if (!bossGravityIncreasedImage)
            return;

        bossGravityIncreasedImage.transform.localScale = _bossAbilityEffectDefaultScale;
        bossGravityIncreasedImage.transform.localRotation = _bossAbilityEffectDefaultRotation;
    }

    void UpdateForcedDuplicationEffectRotation(float deltaTime)
    {
        if (!bossGravityIncreasedImage || deltaTime <= 0f)
            return;

        if (_bossAbilityEffectOwner != BossAbilityEffectOwner.ForcedDuplication || !IsForcedDuplicationActive)
            return;

        if (!bossGravityIncreasedImage.gameObject.activeInHierarchy || !bossGravityIncreasedImage.enabled)
            return;

        float spin = Mathf.Max(0f, duplicateEffectRotationDegreesPerSecond);
        if (spin <= 0f)
            return;

        bossGravityIncreasedImage.transform.Rotate(0f, 0f, -spin * deltaTime);
    }

    void ShowForcedDuplicationCountPulse()
    {
        if (_bossForcedDuplicationRemaining <= 0)
        {
            ClearForcedDuplicationEffect();
            return;
        }

        RefreshBossAbilityEffectVisual();
        SetDuplicateCountVisible(true);

        if (duplicateCountText)
            duplicateCountText.text = _bossForcedDuplicationRemaining.ToString();

        if (_bossForcedDuplicationPulseCR != null)
            StopCoroutine(_bossForcedDuplicationPulseCR);

        _bossForcedDuplicationPulseCR = StartCoroutine(ForcedDuplicationPulseCo());
    }

    IEnumerator ForcedDuplicationPulseCo()
    {
        float duration = Mathf.Max(0.05f, duplicatePulseSeconds);
        float scaleTarget = Mathf.Max(1f, duplicatePulseScale);
        float t = 0f;

        if (bossGravityIncreasedImage && _bossAbilityEffectOwner == BossAbilityEffectOwner.ForcedDuplication)
        {
            bossGravityIncreasedImage.enabled = true;
            bossGravityIncreasedImage.gameObject.SetActive(true);
            bossGravityIncreasedImage.transform.localScale = _bossAbilityEffectDefaultScale;
            SetBossAbilityEffectAlpha(1f);
        }

        if (duplicateCountText)
        {
            duplicateCountText.gameObject.SetActive(true);
            duplicateCountText.transform.localScale = _duplicateCountDefaultScale;
            SetDuplicateCountAlpha(1f);
        }

        while (t < duration)
        {
            float k = Mathf.Clamp01(t / duration);
            float eased = Mathf.SmoothStep(0f, 1f, k);
            float alpha = Mathf.Lerp(1f, 0f, eased);
            Vector3 textScale = _duplicateCountDefaultScale * Mathf.Lerp(1f, scaleTarget, eased);

            if (duplicateCountText)
            {
                duplicateCountText.transform.localScale = textScale;
                SetDuplicateCountAlpha(alpha);
            }

            t += Time.deltaTime;
            yield return null;
        }

        if (duplicateCountText)
        {
            duplicateCountText.transform.localScale = _duplicateCountDefaultScale;
            SetDuplicateCountAlpha(0f);
            if (_bossForcedDuplicationRemaining <= 0)
                duplicateCountText.gameObject.SetActive(false);
        }

        _bossForcedDuplicationPulseCR = null;
    }

    void ClearForcedDuplicationEffect()
    {
        _bossForcedDuplicationRemaining = 0;
        _bossForcedDuplicationPiece = null;

        if (_bossForcedDuplicationPulseCR != null)
        {
            StopCoroutine(_bossForcedDuplicationPulseCR);
            _bossForcedDuplicationPulseCR = null;
        }

        SetDuplicateCountVisible(false);
        RefreshBossAbilityEffectVisual();
    }

    void ResetForcedDuplicationEffect()
    {
        ClearForcedDuplicationEffect();
    }

    void SetDuplicateCountVisible(bool visible)
    {
        if (!duplicateCountText)
            return;

        duplicateCountText.gameObject.SetActive(visible);
        duplicateCountText.transform.localScale = _duplicateCountDefaultScale;
        SetDuplicateCountAlpha(visible ? 1f : 0f);
    }

    void SetBossAbilityEffectAlpha(float alpha)
    {
        if (!bossGravityIncreasedImage)
            return;

        var color = _bossAbilityEffectDefaultColor;
        color.a *= Mathf.Clamp01(alpha);
        bossGravityIncreasedImage.color = color;
    }

    void SetDuplicateCountAlpha(float alpha)
    {
        if (!duplicateCountText)
            return;

        var color = _duplicateCountDefaultColor;
        color.a *= Mathf.Clamp01(alpha);
        duplicateCountText.color = color;
    }

    void Boss_GravityBoost()
    {
        if (_castleData == null) return;

        PlayBossAbilityWarningSFX();

        if (_bossGravityCR != null) StopCoroutine(_bossGravityCR);
        _bossGravityCR = StartCoroutine(BossGravityRoutine(_castleData.bossGravityBonusMult, _castleData.bossGravityDuration));
    }

    IEnumerator BossGravityRoutine(float bonusMult, float seconds)
    {
        float delta = Mathf.Max(0f, bonusMult);
        float dur = Mathf.Max(0.05f, seconds);

        _savedBossGravityEndsAt = Time.time + dur;

        _bossGravityBonusActive += delta;
        SetBossGravityVisualsActive(true); // Turn on UI cues

        // Start blinking shortly before the effect ends
        if (_bossGravityBlinkCR != null) StopCoroutine(_bossGravityBlinkCR);
        _bossGravityBlinkCR = StartCoroutine(BossGravityBlinkCo(dur));

        yield return new WaitForSeconds(dur);

        _bossGravityBonusActive -= delta;

        if (_bossGravityBonusActive < 0f) _bossGravityBonusActive = 0f;

        SetBossGravityVisualsActive(false); // Turn off UI cues

        _bossGravityCR = null;
    }

    void ResetBossGravityVisuals()
    {
        _bossGravityVisualActive = false;

        if (_bossGravityBlinkCR != null)
        {
            StopCoroutine(_bossGravityBlinkCR);
            _bossGravityBlinkCR = null;
        }

        RefreshBossAbilityEffectVisual();

        RefreshGravityTextColor();
    }

    void SetBossGravityVisualsActive(bool active)
    {
        if (active)
        {
            _bossGravityVisualActive = true;

            RefreshBossAbilityEffectVisual();
        }
        else
        {
            ResetBossGravityVisuals();
            return;
        }

        RefreshGravityTextColor();
    }

    IEnumerator BossGravityBlinkCo(float totalSeconds)
    {
        float lead = Mathf.Max(0f, bossGravityBlinkLeadSeconds);
        float wait = Mathf.Max(0f, totalSeconds - lead);

        // Wait until lead time begins
        if (wait > 0f)
            yield return new WaitForSeconds(wait);

        // Blink for the final lead seconds
        float t = 0f;
        while (t < lead)
        {
            if (bossGravityIncreasedImage && _bossAbilityEffectOwner == BossAbilityEffectOwner.GravityBoost)
                bossGravityIncreasedImage.enabled = !bossGravityIncreasedImage.enabled;

            yield return new WaitForSeconds(Mathf.Max(0.05f, bossGravityBlinkIntervalSeconds));
            t += bossGravityBlinkIntervalSeconds;
        }

        // Ensure it's on right up until the routine ends
        if (bossGravityIncreasedImage && _bossAbilityEffectOwner == BossAbilityEffectOwner.GravityBoost)
        {
            bossGravityIncreasedImage.enabled = true;
            bossGravityIncreasedImage.gameObject.SetActive(true);
        }
    }
}
