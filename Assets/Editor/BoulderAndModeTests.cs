#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class BoulderAndModeTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private | BindingFlags.Public).SetValue(target, value);
    static object Get(object target, string name) => target.GetType().GetField(name, Private | BindingFlags.Public).GetValue(target);
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    GameObject controllerRoot, canvasRoot;
    readonly List<Object> temporary = new();

    [Test]
    public void BoulderSoundsThinOutDuringBurstsAndRecoverAfterSilence()
    {
        var root = new GameObject("Boulder mix test");
        root.SetActive(false);
        try
        {
            var boulders = root.AddComponent<BoulderController>();
            (float gain, float duration) Mix(float time, int count) =>
                ((float, float))Call(boulders, "MixImpact", time, count, 8f);
            Call(boulders, "QueueImpact", .4f);
            Assert.AreEqual(0, Get(boulders, "impactCount"));
            Call(boulders, "QueueImpact", 2f);
            Call(boulders, "QueueImpact", 8f);
            Assert.AreEqual(8f, Get(boulders, "strongestImpact"));
            var single = Mix(0, 1);
            Assert.AreEqual(1.1f, single.gain, .001f);
            Assert.AreEqual(0f, Mix(.05f, 4).gain);
            var burst = Mix(.2f, 3);
            Assert.AreEqual(.65f, burst.gain, .001f);
            Assert.Less(burst.duration, single.duration);
            Assert.AreEqual(0f, Mix(.4f, 1).gain);
            Assert.AreEqual(single, Mix(2.5f, 1));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void AssetsBossPoolsAndSavedModeReferencesAreValid()
    {
        var config = GameModeAssets.Load();
        Assert.IsNotNull(config);
        Assert.IsNotNull(config.boulderSprite);
        Assert.IsNotNull(config.boulderImpactSfx);
        Assert.AreEqual(3, config.boulderImpactAlternates.Length);
        Assert.IsTrue(config.boulderImpactAlternates.All(clip => clip && clip.preloadAudioData));
        Assert.IsNotNull(config.modeMenuPrefab.closeButton);
        Assert.AreEqual(3, config.marathonRewardPrefab.choices.Length);
        Assert.IsNotNull(config.marathonGaugePrefab.gauge.fillRect.GetComponent<Image>().material);
        Assert.AreEqual(14, config.standardLevelCount);
        var db = AssetDatabase.LoadAssetAtPath<LevelModifierDatabaseSO>("Assets/ScriptableObjects/LevelModifier/Database/LevelModifier_Database.asset");
        var modifier = db.BuildPool().Find(m => m.kind == LevelModifierKind.BouldersAway);
        Assert.IsNotNull(modifier.icon);
        foreach (var guid in AssetDatabase.FindAssets("t:CastleData", new[] { "Assets/ScriptableObjects/Castle" }))
        {
            var castle = AssetDatabase.LoadAssetAtPath<CastleData>(AssetDatabase.GUIDToAssetPath(guid));
            if (castle.isBossLevel && castle.useBossAbilityOptionPool)
                Assert.IsTrue(castle.bossAbilityOptions.Any(o => o.kind == CastleData.BossAbilityKind.RocksForEveryone), castle.name);
        }
        var save = new TempRunSaveStore.SaveData { gameMode = RunGameMode.Chaos, marathonDamage = 235f, chaosModifierNames = new List<string> { "Inversion", "DrFeelGood" } };
        var restored = JsonUtility.FromJson<TempRunSaveStore.SaveData>(JsonUtility.ToJson(save));
        Assert.AreEqual(save.gameMode, restored.gameMode);
        CollectionAssert.AreEqual(save.chaosModifierNames, restored.chaosModifierNames);
        Assert.AreEqual(235f, restored.marathonDamage);
        Assert.AreEqual(RunGameMode.Standard, JsonUtility.FromJson<TempRunSaveStore.SaveData>("{\"version\":1}").gameMode);
    }

    [Test]
    public void CommanderRarityGainIncreasesEveryFourLevelUps()
    {
        float expected = 0;
        Assert.AreEqual(expected, GameController.CommanderRarityBonusFor(0));
        for (int completed = 0; completed < 40; completed++)
        {
            expected += 3 + completed / 4;
            Assert.AreEqual(expected, GameController.CommanderRarityBonusFor(completed + 1));
        }
    }

    [Test]
    public void RewardPairsAlwaysMatchRarityAndDamageThresholdGrows()
    {
        var buffs = new List<RunModifierSO>(); var debuffs = new List<RunModifierSO>();
        for (int i = 0; i < 5; i++)
        {
            var buff = ScriptableObject.CreateInstance<RunModifier>(); buff.rarity = (RunModRarity)i; buff.stat = RunModStat.MonsterDamageMult; buffs.Add(buff); temporary.Add(buff);
            var debuff = ScriptableObject.CreateInstance<RunModifier>(); debuff.rarity = (RunModRarity)i; debuff.stat = RunModStat.MonsterMaxHpMult; buff.stat = RunModStat.MonsterDamageMult; debuffs.Add(debuff); temporary.Add(debuff);
        }
        for (int i = 0; i < 100; i++)
        {
            var choices = MarathonRewardUI.RollPairs(buffs.ToArray(), debuffs.ToArray());
            Assert.AreEqual(3, choices.Length);
            Assert.AreEqual(3, choices.Distinct().Count(), "Pairs must be unique even when buffs repeat.");
            foreach (var pair in choices) Assert.LessOrEqual(Mathf.Abs((int)MarathonRewardUI.Rarity(pair.buff) - (int)MarathonRewardUI.Rarity(pair.debuff)), 1);
        }
        var state = Random.state;
        try
        {
            var good = buffs.ToArray();
            var bad = debuffs.ToArray();
            int SumTiers(float luck, float misfortune, bool checkBuff)
            {
                Random.InitState(1842);
                int sum = 0;
                for (int i = 0; i < 256; i++)
                {
                    var pair = MarathonRewardUI.RollPairs(good, bad, luck, misfortune)[0];
                    sum += (int)MarathonRewardUI.Rarity(checkBuff ? pair.buff : pair.debuff);
                }
                return sum;
            }
            Assert.Greater(SumTiers(200, 0, true), SumTiers(0, 0, true));
            Assert.Greater(SumTiers(0, 200, false), SumTiers(0, 0, false));
        }
        finally { Random.state = state; }
        for (int i = 1; i < 150; i++) Assert.Greater(GameController.RequiredMarathonDamage(i, 500, 1.18f), GameController.RequiredMarathonDamage(i - 1, 500, 1.18f));
        Assert.IsFalse(float.IsInfinity(GameController.RequiredMarathonDamage(10000, 500, 1.18f)));
    }

    [UnityTest]
    public IEnumerator BouldersRespectTargetsContactsCapacityPauseAndCleanup()
    {
        yield return new EnterPlayMode();
        GameModeStore.Current = RunGameMode.Standard;
        controllerRoot = new GameObject("Boulder tests"); controllerRoot.SetActive(false);
        var gc = controllerRoot.AddComponent<GameController>();
        var modifiers = controllerRoot.AddComponent<LevelModifierController>(); gc.levelModifierController = modifiers;
        var boulders = controllerRoot.AddComponent<BoulderController>();
        canvasRoot = new GameObject("Test canvas", typeof(RectTransform), typeof(Canvas));
        var boardObject = new GameObject("Board", typeof(RectTransform)); boardObject.transform.SetParent(canvasRoot.transform, false);
        ((RectTransform)boardObject.transform).sizeDelta = new Vector2(400, 640);
        var board = boardObject.AddComponent<Board>(); board.width = 10; board.height = 16; board.animateTetrominoBackgrounds = false;
        board.RecomputeCellMetrics(); gc.gameBoard = board;
        Set(board, "_gc", gc); Set(boulders, "gc", gc); Set(boulders, "board", board);
        boulders.boulderSprite = GameModeAssets.Load().boulderSprite;
        for (int i = 0; i < 12; i++) Call(boulders, "WarmDebrisPool");
        var effectsRoot = (RectTransform)Get(boulders, "effectsRoot");
        Assert.AreEqual(96, effectsRoot.childCount);
        for (int i = 0; i < 40; i++) Call(boulders, "Burst", new Vector2(5, 8), Vector2.up);
        Assert.AreEqual(96, effectsRoot.childCount, "Dense impacts reuse a bounded pool without new UI objects.");
        foreach (var image in effectsRoot.GetComponentsInChildren<Image>())
        {
            Assert.AreSame(boulders.boulderSprite, image.sprite);
            Assert.That(image.rectTransform.sizeDelta.x, Is.InRange(3f, 5.5f));
            Assert.IsNull(image.GetComponent<Outline>());
        }
        boulders.Clear();
        Set(modifiers, "_gc", gc); Set(modifiers, "board", board);
        var monster = ScriptableObject.CreateInstance<MonsterData>(); temporary.Add(monster); monster.maxHealth = 100;
        var cell = new Vector2Int(4, 5);
        board.Place(cell, board.InstantiateTileUI(Color.white)); board.SetMonsterAt(cell, new Board.MonsterInstance(monster));
        var instances = (Dictionary<Vector2Int, Board.MonsterInstance>)Get(board, "monsters");
        var instance = instances[cell]; instance.hp = instance.maxHp = 100; instances[cell] = instance;
        Call(boulders, "Spawn", 4.5f);
        var rocks = (IList)Get(boulders, "rocks"); var rock = rocks[0];
        Set(rock, "position", new Vector2(4.5f, 6.43f)); Set(rock, "velocity", new Vector2(0, -6)); Set(rock, "bounces", 5);
        Call(boulders, "Simulate", 0.01f);
        board.TryGetMonster(cell, out instance); Assert.That(instance.hp, Is.InRange(72f, 77f));
        float hpAfterHit = instance.hp;
        Assert.AreEqual(4, Get(rock, "bounces"));
        Assert.Greater(((Vector2)Get(rock, "velocity")).y, 0);
        Call(boulders, "Simulate", 0.001f);
        board.TryGetMonster(cell, out instance); Assert.AreEqual(hpAfterHit, instance.hp, 0.001f, "Sustained contact must not repeatedly damage.");
        Assert.AreEqual(4, Get(rock, "bounces"));
        Set(board, "tilesImmune", true);
        Assert.IsFalse(board.StrikeWithBoulder(cell), "Immune targets must not consume a damaging bounce.");
        ((HashSet<Vector2Int>)Get(rock, "contacts")).Clear();
        Set(rock, "position", new Vector2(4.5f, 6.43f)); Set(rock, "velocity", new Vector2(0, -6));
        Call(boulders, "Simulate", 0.01f);
        Assert.AreEqual(4, Get(rock, "bounces"));
        Set(board, "tilesImmune", false);
        instance.hp = 0; instances[cell] = instance; Assert.IsFalse(board.IsBoulderTarget(cell));
        var stone = new Vector2Int(0, 0); Assert.IsTrue(board.TrySpawnStoneObstacle(stone, 3));
        Assert.IsTrue(board.StrikeWithBoulder(stone)); Assert.IsTrue(board.HasObstacle(stone));
        Assert.IsTrue(board.StrikeWithBoulder(stone)); Assert.IsTrue(board.HasObstacle(stone));
        Set(rock, "position", new Vector2(0.5f, 1.43f)); Set(rock, "velocity", new Vector2(0, -6));
        Call(boulders, "Simulate", 0.01f);
        Assert.IsFalse(board.HasObstacle(stone)); Assert.AreEqual(3, Get(rock, "bounces"));
        board.SetCraterCell(new Vector2Int(1, 1), true); Assert.IsFalse(board.IsBoulderTarget(new Vector2Int(1, 1)));
        boulders.Clear();
        for (int i = 0; i < 5; i++) Call(boulders, "Spawn", 1f + i * 1.5f);
        Assert.AreEqual(4, boulders.ActiveCount);
        foreach (var spawned in rocks) Assert.That((int)Get(spawned, "bounces"), Is.InRange(5, 7));
        var modifier = ScriptableObject.CreateInstance<LevelModifierSO>(); temporary.Add(modifier); modifier.kind = LevelModifierKind.BouldersAway;
        Set(modifiers, "<ActiveModifier>k__BackingField", modifier);
        Set(boulders, "countdown", 2f); Call(boulders, "Update"); Assert.AreEqual(2f, Get(boulders, "countdown"));
        Set(gc, "isPaused", true); var position = (Vector2)Get(rocks[0], "position"); Call(boulders, "Update"); Assert.AreEqual(position, Get(rocks[0], "position")); Set(gc, "isPaused", false);
        // Head-on collisions exchange momentum without consuming damaging bounces.
        boulders.Clear(); Call(boulders, "Spawn", 3f); Call(boulders, "Spawn", 3.8f);
        var a = rocks[0]; var b = rocks[1];
        Set(a, "position", new Vector2(3f, 10f)); Set(b, "position", new Vector2(3.8f, 10f));
        Set(a, "velocity", Vector2.right * 2); Set(b, "velocity", Vector2.left * 2); Set(a, "bounces", 5); Set(b, "bounces", 5);
        Call(boulders, "Simulate", 0.001f);
        Assert.Less(((Vector2)Get(a, "velocity")).x, 0); Assert.Greater(((Vector2)Get(b, "velocity")).x, 0);
        Assert.AreEqual(5, Get(a, "bounces")); Assert.AreEqual(5, Get(b, "bounces"));
        Set(a, "bounces", 1); Set(a, "position", new Vector2(0.42f, 10f)); Set(a, "velocity", Vector2.left * 2);
        Call(boulders, "Simulate", 0.01f); Assert.AreEqual(2, boulders.ActiveCount);
        Assert.AreEqual(1, Get(a, "bounces")); Assert.Greater(((Vector2)Get(a, "velocity")).x, 0);
        Set(a, "position", new Vector2(9.58f, 10f)); Set(a, "velocity", Vector2.right * 2);
        Call(boulders, "Simulate", 0.01f);
        Assert.AreEqual(1, Get(a, "bounces")); Assert.Less(((Vector2)Get(a, "velocity")).x, 0);
        // One final damaging hit destroys the boulder, even if the target survives.
        instance.hp = 100; instances[cell] = instance;
        Set(a, "position", new Vector2(4.5f, 6.43f)); Set(a, "velocity", Vector2.down * 6);
        Call(boulders, "Simulate", 0.01f); Assert.AreEqual(1, boulders.ActiveCount);
        var atlas = (Texture2D)Get(boulders, "pebbleAtlas");
        var fragments = effectsRoot.GetComponentsInChildren<Image>().Where(image => image.sprite && image.sprite.texture == atlas).ToArray();
        Assert.AreEqual(21, fragments.Length, "The final impact must release chipped stone fragments.");
        Assert.AreEqual(FilterMode.Point, atlas.filterMode);
        Assert.AreEqual(5, fragments.Select(image => image.sprite).Distinct().Count());
        Assert.IsTrue(fragments.All(image => image.color.r == image.color.g && image.color.g == image.color.b && !image.raycastTarget));
        // Crossing the board's bottom does not bounce or destroy a still-visible rock.
        canvasRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas.ForceUpdateCanvases();
        board.gridRoot.position = new Vector3(Screen.width * 0.5f, Screen.height + 640, 0);
        Set(b, "position", new Vector2(3, 0.01f)); Set(b, "velocity", Vector2.down * 6);
        Call(boulders, "Simulate", 0.01f);
        Assert.Less(((Vector2)Get(b, "position")).y, 0);
        Assert.Less(((Vector2)Get(b, "velocity")).y, 0);
        Assert.AreEqual(1, boulders.ActiveCount); Assert.AreEqual(5, Get(b, "bounces"));
        Set(b, "position", new Vector2(3, -1000));
        Call(boulders, "Simulate", 0.01f); Assert.AreEqual(0, boulders.ActiveCount);
        boulders.Clear(); Assert.AreEqual(0, boulders.ActiveCount);
        for (int trial = 0; trial < 20; trial++)
        {
            Call(boulders, "SpawnModifierWave");
            Assert.That(boulders.ActiveCount, Is.InRange(1, 3));
            for (int i = 0; i < rocks.Count; i++)
            for (int j = i + 1; j < rocks.Count; j++)
                Assert.Greater(Vector2.Distance((Vector2)Get(rocks[i], "position"), (Vector2)Get(rocks[j], "position")), .84f);
            Call(boulders, "SpawnModifierWave");
            Assert.LessOrEqual(boulders.ActiveCount, 4);
            boulders.Clear();
        }
        Assert.AreEqual(0f, Get(boulders, "modifierElapsed"));
        Set(modifiers, "<ActiveModifier>k__BackingField", null); Set(boulders, "countdown", -1f); Call(boulders, "Update"); Assert.AreEqual(0, boulders.ActiveCount, "Ordinary rounds never spawn boulders.");
        boulders.RequestBossVolley(); Call(boulders, "Update"); Assert.AreEqual(3, boulders.ActiveCount);
        Assert.Greater(Vector2.Distance((Vector2)Get(rocks[0], "position"), (Vector2)Get(rocks[1], "position")), 0.84f);
        boulders.Clear();
        Object.Destroy(controllerRoot); Object.Destroy(canvasRoot); controllerRoot = canvasRoot = null;
        yield return null;
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator LaterMarathonLevelsAddEnvironmentWithoutReplacingExistingCells()
    {
        yield return new EnterPlayMode();
        GameModeStore.Current = RunGameMode.Marathon;
        controllerRoot = new GameObject("Marathon environment test"); controllerRoot.SetActive(false);
        var gc = controllerRoot.AddComponent<GameController>();
        gc.piece = controllerRoot.AddComponent<Piece>();
        var activeCells = (List<Vector2Int>)Get(gc.piece, "cells");
        activeCells.Add(new Vector2Int(1, 0));
        activeCells.Add(new Vector2Int(2, 0));
        canvasRoot = new GameObject("Environment test canvas", typeof(RectTransform), typeof(Canvas));
        var boardObject = new GameObject("Board", typeof(RectTransform));
        boardObject.transform.SetParent(canvasRoot.transform, false);
        ((RectTransform)boardObject.transform).sizeDelta = new Vector2(400, 640);
        var board = boardObject.AddComponent<Board>();
        board.width = 10; board.height = 16; board.animateTetrominoBackgrounds = false;
        board.RecomputeCellMetrics(); gc.gameBoard = board; Set(board, "_gc", gc);
        var obstacles = controllerRoot.AddComponent<ObstacleManager>();
        obstacles.Initialize(gc, board);
        obstacles.stoneBaseCount = 2; obstacles.stonePerLevel = 0;
        obstacles.poisonBaseCount = 1;
        var oldCell = new Vector2Int(0, 0);
        Assert.IsTrue(board.TrySpawnStoneObstacle(oldCell));
        for (int level = 2; level <= 3; level++)
        {
            var before = board.CaptureMarathonBoard();
            obstacles.OnLevelStart(level);
            var after = board.CaptureMarathonBoard();
            Assert.AreEqual(before.tiles.Count + 2, after.tiles.Count);
            Assert.AreEqual(before.floors.Count + 1, after.floors.Count);
            Assert.IsTrue(board.HasObstacle(oldCell), "Level-up must retain existing obstacles.");
            foreach (var cell in activeCells) Assert.IsFalse(board.HasObstacle(cell), "New stones must avoid the falling piece.");
        }
        Cleanup();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ChaosRetainsIndependentEffectsAndMarathonCarriesDamageIntoPausedChoice()
    {
        yield return new EnterPlayMode();
        controllerRoot = new GameObject("Mode tests"); controllerRoot.SetActive(false);
        var gc = controllerRoot.AddComponent<GameController>();
        var controller = controllerRoot.AddComponent<LevelModifierController>(); gc.levelModifierController = controller;
        Set(controller, "_gc", gc);
        // Presentation is tested via prefab references; isolate gameplay from scene UI.
        Set(controller, "isChaosEffect", true);
        var history = (List<LevelModifierSO>)Get(controller, "chaosModifiers");
        foreach (var kind in new[] { LevelModifierKind.DoubleDamage, LevelModifierKind.Inversion, LevelModifierKind.DrFeelGood, LevelModifierKind.NoSpecialPieces })
        {
            var modifier = ScriptableObject.CreateInstance<LevelModifierSO>(); temporary.Add(modifier);
            modifier.kind = kind; modifier.name = kind.ToString(); modifier.receivedDamageMultiplier = 2f;
            history.Add(modifier);
        }
        GameModeStore.Current = RunGameMode.Standard;
        Set(gc, "_starDifficulty", 2);
        float standardConversion = (float)Call(gc, "GetRunEndXpConversionFraction", false);
        GameModeStore.Current = RunGameMode.Chaos;
        Assert.AreEqual(standardConversion + 0.20f, (float)Call(gc, "GetRunEndXpConversionFraction", false), 0.001f);
        Call(controller, "RebuildChaosEffects");
        Assert.IsTrue(controller.InvertsPieceControls);
        Assert.IsTrue(controller.BlocksSpecialPieceSpawns);
        Assert.IsNotNull(controller.GetModifier(LevelModifierKind.DrFeelGood));
        Assert.AreEqual(20f, controller.ModifyIncomingDamage(Vector2Int.zero, null, 10f, Board.DamageSource.BossAbility));
        var saved = controller.CaptureChaosModifiers();
        var oldEffects = ((List<LevelModifierController>)Get(controller, "chaosEffects")).ToArray();
        Set(controller, "_hallucinationElapsed", 180f);
        Set(controller, "_hallucinationBaseDiameter", 8f);
        Set(controller, "_rearAmbushRowsSpawnedThisLevel", 20);
        foreach (var effect in oldEffects) Set(effect, "_hallucinationElapsed", 180f);
        controller.EndNewModifierEffects(); Assert.IsFalse(controller.InvertsPieceControls);
        Call(controller, "RebuildChaosEffects");
        CollectionAssert.AreEqual(saved, controller.CaptureChaosModifiers());
        Assert.IsTrue(controller.InvertsPieceControls, "Earlier modifiers resume on the next level.");
        Assert.AreEqual(0f, Get(controller, "_hallucinationElapsed"));
        Assert.AreEqual(0f, Get(controller, "_hallucinationBaseDiameter"));
        Assert.AreEqual(0, Get(controller, "_rearAmbushRowsSpawnedThisLevel"));
        foreach (var effect in (List<LevelModifierController>)Get(controller, "chaosEffects"))
        {
            Assert.IsFalse(oldEffects.Contains(effect), "Retained modifiers get fresh level instances.");
            Assert.AreEqual(0f, Get(effect, "_hallucinationElapsed"));
        }
        controller.ResetRunState(); Assert.IsFalse(controller.HasModifier(LevelModifierKind.DoubleDamage));
        Assert.AreEqual(0, controller.ChaosModifiers.Count);

        GameModeStore.Current = RunGameMode.Marathon;
        var castles = new List<CastleData>();
        for (int i = 0; i < 7; i++)
        {
            castles.Add(AssetDatabase.LoadAssetAtPath<CastleData>("Assets/ScriptableObjects/Castle/TestCastle " + i + ".asset"));
            castles.Add(AssetDatabase.LoadAssetAtPath<CastleData>("Assets/ScriptableObjects/Castle/TestBossLevel " + i + ".asset"));
        }
        gc.castlesByLevel = castles.ToArray();
        var finalBoss = AssetDatabase.LoadAssetAtPath<CastleData>("Assets/ScriptableObjects/Castle/FinalSurvivalBoss.asset");
        Set(gc, "postFinalSurvivalCastle", finalBoss);
        Assert.AreEqual(castles[1], Call(gc, "ResolveMarathonCastle", 2));
        Assert.AreEqual(castles[3], Call(gc, "ResolveMarathonCastle", 5));
        Assert.AreEqual(finalBoss, Call(gc, "ResolveMarathonCastle", 23));
        Assert.AreEqual(castles[0], Call(gc, "ResolveMarathonCastle", 24));
        Assert.AreEqual(castles[1], Call(gc, "ResolveMarathonCastle", 98));
        Assert.AreEqual(finalBoss, Call(gc, "ResolveMarathonCastle", 47));
        Assert.Greater(GameController.RequiredMarathonDamage(24, 500, 1.18f), GameController.RequiredMarathonDamage(23, 500, 1.18f));
        var config = GameModeAssets.Load(); Set(gc, "modeAssets", config);
        canvasRoot = new GameObject("Mode test canvas", typeof(RectTransform), typeof(Canvas));
        var reward = Object.Instantiate(config.marathonRewardPrefab, canvasRoot.transform); reward.gameObject.SetActive(false);
        Set(gc, "marathonRewards", reward);
        var buffs = new List<RunModifierSO>(); var debuffs = new List<RunModifierSO>();
        for (int i = 0; i < 3; i++)
        {
            var buff = ScriptableObject.CreateInstance<RunModifier>(); temporary.Add(buff); buff.displayName = "Buff " + i; buff.stat = RunModStat.MonsterDamageMult; buffs.Add(buff);
            var debuff = ScriptableObject.CreateInstance<RunModifier>(); temporary.Add(debuff); debuff.displayName = "Debuff " + i; debuff.stat = RunModStat.MonsterMaxHpMult; debuffs.Add(debuff);
        }
        Set(gc, "buffPool", buffs.ToArray()); Set(gc, "debuffPool", debuffs.ToArray());
        gc.fallbackMonsters = new MonsterData[0];
        Set(gc, "marathonDamage", config.marathonStartingDamage + 125f);
        float initialLuck = gc.EffectiveLuckForStats, initialMisfortune = gc.CurrentMisfortune;
        var levelUp = (IEnumerator)Call(gc, "MarathonLevelUp");
        Assert.IsTrue(levelUp.MoveNext());
        if (levelUp.Current is IEnumerator announcement)
        {
            yield return announcement;
            Assert.IsTrue(levelUp.MoveNext());
        }
        Assert.AreEqual(initialLuck + 3, gc.EffectiveLuckForStats);
        Assert.AreEqual(initialMisfortune + 3, gc.CurrentMisfortune);
        Assert.AreEqual(1, gc.CurrentLevel);
        Assert.AreEqual(125f, gc.MarathonDamage, 0.001f);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsTrue(gc.IsGameplaySuspended);
        Assert.IsTrue(reward.gameObject.activeSelf);
        Assert.IsFalse(reward.confirmButton.interactable);
        reward.choices[1].onClick.Invoke(); Assert.IsTrue(reward.confirmButton.interactable);
        // Do not confirm: that path intentionally writes the user's resumable run.
        Call(gc, "ResetModeProgress");
        Assert.AreEqual(initialLuck, gc.EffectiveLuckForStats);
        Assert.AreEqual(initialMisfortune, gc.CurrentMisfortune);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(0f, gc.MarathonDamage);
        Assert.IsFalse(reward.gameObject.activeSelf);
        Object.Destroy(controllerRoot); Object.Destroy(canvasRoot); controllerRoot = canvasRoot = null;
        yield return null;
        yield return new ExitPlayMode();
    }

    [TearDown]
    public void Cleanup()
    {
        GameModeStore.Current = RunGameMode.Standard; Time.timeScale = 1f;
        if (controllerRoot) Object.DestroyImmediate(controllerRoot);
        if (canvasRoot) Object.DestroyImmediate(canvasRoot);
        foreach (var obj in temporary) if (obj) Object.DestroyImmediate(obj);
        temporary.Clear();
    }
}
#endif
