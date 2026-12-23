#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System;
using System.Collections;
using System.Reflection;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ModifierFeedbackAuthoring
{
    [MenuItem("Tetrabeasts/Validate Reward Layout and Gauge")]
    public static void ValidateRewardLayoutAndGauge()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Validate outside Play mode.");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        void Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, flags).Invoke(target, args);
        var inputField = typeof(UICursorController).GetField("s_targetInputSource", BindingFlags.Static | BindingFlags.NonPublic);
        var previousInput = inputField.GetValue(null);
        var random = UnityEngine.Random.state;
        // URP registers global lights across preview and normal scenes. Suspend the
        // existing globals only while loading the source, then restore them below.
        var lights = Resources.FindObjectsOfTypeAll<UnityEngine.Rendering.Universal.Light2D>()
            .Where(l => l.gameObject.scene.IsValid() && l.enabled && l.lightType == UnityEngine.Rendering.Universal.Light2D.LightType.Global).ToArray();
        Scene source = default;
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var light in lights) light.enabled = false;
            source = EditorSceneManager.OpenPreviewScene("Assets/Scenes/GameplayScene.unity");
            var rewards = source.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RoundRewardUI>(true)).Single();
            foreach (var root in source.GetRootGameObjects()) root.SetActive(false);
            foreach (var light in lights) if (light) light.enabled = true;
            inputField.SetValue(null, UITargetInputSource.MousePointer);
            var canvas = new GameObject("Actual reward layout preview", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            SceneManager.MoveGameObjectToScene(canvas.gameObject, preview);
            var mods = AssetDatabase.FindAssets("t:RunModifier").Select(g => AssetDatabase.LoadAssetAtPath<RunModifier>(AssetDatabase.GUIDToAssetPath(g))).Where(m => m).ToArray();
            for (int kind = 0; kind < 2; kind++)
            {
                var original = (kind == 0 ? rewards.buffContainer : rewards.debuffContainer).GetComponentInParent<ScrollRect>(true);
                var scroll = UnityEngine.Object.Instantiate(original, canvas.transform);
                scroll.gameObject.SetActive(true);
                var rootRect = (RectTransform)scroll.transform;
                rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(.5f, .5f);
                rootRect.anchoredPosition = new Vector2(kind == 0 ? -340 : 340, 0);
                for (int i = scroll.content.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(scroll.content.GetChild(i).gameObject);
                var cards = new RunModOptionButton[3];
                for (int i = 0; i < cards.Length; i++)
                {
                    var tier = new[] { RunModRarity.Common, RunModRarity.Uncommon, RunModRarity.Epic }[i];
                    var mod = mods.First(m => m.isBuff == (kind == 0) && MarathonRewardUI.Rarity(m) == tier);
                    cards[i] = UnityEngine.Object.Instantiate(kind == 0 ? rewards.buffOptionButtonPrefab : rewards.debuffOptionButtonPrefab, scroll.content);
                    Call(cards[i], "Awake");
                    var before = cards[i].backgroundImage.color;
                    cards[i].Bind(mod, _ => { });
                    cards[i].SetSelected(i == 0);
                    if (i == 1) cards[i].OnPointerEnter(null);
                    if (i == 0)
                    {
                        Color.RGBToHSV(before, out _, out float oldSaturation, out float oldValue);
                        Color.RGBToHSV(cards[i].backgroundImage.color, out _, out float saturation, out float value);
                        Check(saturation > oldSaturation && value > oldValue, "Selected background must be brighter and more saturated.");
                    }
                }
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                // Exercise the same peak scale applied by the hover animation, with
                // adjacent selected/hovered cards and the actual authored viewport.
                float previousBottom = float.PositiveInfinity;
                for (int i = 0; i < cards.Length; i++)
                {
                    var pulse = cards[i].GetComponent<UIButtonTargetVisual>();
                    float peak = (float)typeof(UIButtonTargetVisual).GetField("targetPulseScale", flags).GetValue(pulse);
                    Call(pulse, "ApplyTargetPulseScale", peak);
                    var frame = cards[i].transform.Find("Selected Rarity VFX").GetComponent<MarathonSelectionBorder>();
                    typeof(MarathonSelectionBorder).GetField("distance", flags).SetValue(frame, 330f + i * 170f);
                    frame.SetVerticesDirty();
                    var corners = new Vector3[4]; frame.rectTransform.GetWorldCorners(corners);
                    var local = corners.Select(p => scroll.viewport.InverseTransformPoint(p)).ToArray();
                    foreach (var corner in local)
                        Check(scroll.viewport.rect.Contains(new Vector2(corner.x, corner.y)), "Reward border clipped at peak hover scale.");
                    Check(previousBottom - local[1].y >= 8f, "Adjacent reward borders overlap or lack breathing room.");
                    previousBottom = local[0].y;
                    Check(frame.thickness >= 5 && frame.darkTrailLength >= 90, "Selection stroke or shaded wake is too short.");
                }
            }
            foreach (float maximum in new[] { 100f, 250f })
            {
                foreach (float fraction in new[] { .995f, .999f, .999999f })
                {
                    float value = maximum * fraction;
                    Check(GameController.SpecialGaugeDisplayPercent(value, maximum) == 99 && !GameController.IsSpecialGaugeCharged(value, maximum), "Nearly full gauge must not claim to be ready.");
                }
                Check(GameController.SpecialGaugeDisplayPercent(maximum, maximum) == 100 && GameController.IsSpecialGaugeCharged(maximum, maximum), "Full gauge must be ready and display 100%.");
            }
            Check(GameController.SpecialGaugeDisplayPercent(0, 0) == 0 && !GameController.IsSpecialGaugeCharged(0, 0), "Disabled gauge must not be ready.");
            typeof(CastleCelebrationValidation).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { canvas, preview, "Logs/RewardLayout-preview.png" });
            System.IO.File.WriteAllText("Logs/RewardLayout-validation.txt", "PASS: actual scene reward viewports and prefab cards fit at peak hover scale, adjacent borders stay separated, selected colors gain saturation/brightness, extended shaded trails, and gauge percentages match activation at boundary values.");
            Debug.Log("Reward layout and gauge validation passed.");
        }
        finally
        {
            inputField.SetValue(null, previousInput);
            EditorSceneManager.ClosePreviewScene(preview);
            if (source.IsValid()) EditorSceneManager.ClosePreviewScene(source);
            foreach (var light in lights) if (light) light.enabled = true;
            UnityEngine.Random.state = random;
        }
    }

    [MenuItem("Tetrabeasts/Validate Reward and Boulder Feedback")]
    public static void ValidateRewardAndBoulderFeedback()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Validate outside Play mode.");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        void Set(object target, string field, object value) => target.GetType().GetField(field, flags).SetValue(target, value);
        object Call(object target, string method, params object[] arguments) => target.GetType().GetMethod(method, flags,
            null, Array.ConvertAll(arguments, argument => argument.GetType()), null).Invoke(target, arguments);
        var random = UnityEngine.Random.state;
        var scene = EditorSceneManager.NewPreviewScene();
        IList rocks = null;
        try
        {
            var root = new GameObject("Boulder validation", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, scene);
            var gc = root.AddComponent<GameController>();
            var board = root.AddComponent<Board>();
            Call(board, "Awake"); board.width = 10; board.height = 16;
            ((RectTransform)root.transform).sizeDelta = new Vector2(400, 640);
            board.RecomputeCellMetrics(); gc.gameBoard = board;
            var boulders = root.AddComponent<BoulderController>();
            Set(boulders, "gc", gc); Set(boulders, "board", board);
            Call(boulders, "Spawn", 4f);
            rocks = (IList)typeof(BoulderController).GetField("rocks", flags).GetValue(boulders);
            var rock = rocks[0];
            Vector2 Position() => (Vector2)rock.GetType().GetField("position", flags).GetValue(rock);
            // Exercise the actual Update path with a deterministic frame duration.
            foreach (string animation in new[]{"IsSpecialAnimating", "IsEarthquakeAnimating", "IsColumnSettling"})
            {
                Set(board, "<" + animation + ">k__BackingField", true);
                Check(gc.IsGameplaySuspended && !gc.IsRoundMotionSuspended, animation + " must block pieces, not hazards.");
                var before = Position(); Call(boulders, "Tick", .016f);
                Check(Position() != before, "Boulders froze during " + animation);
                Set(board, "<" + animation + ">k__BackingField", false);
            }
            Set(gc, "<LightningResolving>k__BackingField", true);
            Set(board, "<IsSpecialAnimating>k__BackingField", true);
            bool MotionBlocked() => (bool)typeof(GameController).GetProperty("PieceMotionSuspended", flags).GetValue(gc);
            Check(!MotionBlocked() && gc.EnvironmentClearActive && !gc.CanSpawnNewPiece(), "Lightning should allow movement and defer placement.");
            Set(gc, "isPaused", true);
            Check(MotionBlocked(), "Pausing must still stop movement during lightning.");
            Set(gc, "isPaused", false);
            Set(gc, "<LightningResolving>k__BackingField", false);
            Set(board, "<IsSpecialAnimating>k__BackingField", false);
            Set(gc, "_environmentRowClearResolving", true);
            Set(board, "<IsColumnSettling>k__BackingField", true);
            Check(!gc.IsGameplaySuspended, "Boss cascades must allow the active piece to move.");
            Set(board, "<IsColumnSettling>k__BackingField", false);
            Set(rock, "position", new Vector2(.2f, 8)); Set(rock, "velocity", new Vector2(-3, 0));
            Call(boulders, "Tick", .016f);
            Check(((Vector2)rock.GetType().GetField("velocity", flags).GetValue(rock)).x > 0, "Boulders must bounce during row clears.");
            Set(gc, "_environmentRowClearResolving", false);
            foreach (string pause in new[]{"isPaused", "marathonRewardActive", "marathonTransitionActive", "gameOver", "_levelStartBlocked"})
            {
                Set(gc, pause, true); var before = Position(); Call(boulders, "Tick", .016f);
                Check(Position() == before, "Boulders must stop for " + pause); Set(gc, pause, false);
            }
            var config = GameModeAssets.Load();
            Check(config.boulderImpactSfx && config.boulderImpactAlternates.Length == 7, "Expected eight boulder impact clips.");
            var bombard = Modifier("Bombardment");
            Check(bombard.bombardmentImpactAlternates.Length == 8, "Expected eight bombardment impact clips.");
            foreach (var clip in bombard.bombardmentImpactAlternates)
                Check(clip && clip.name.StartsWith("CrumblingRocks_SFX"), "Unexpected old impact clip.");

            var canvasObject = new GameObject("Reward effect preview", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            var canvas = canvasObject.GetComponent<Canvas>();
            for (int tier = 0; tier < 5; tier++)
            {
                var rarity = (RunModRarity)tier; Color tint = MarathonRewardUI.RarityColor(rarity);
                var borderObject = new GameObject("Stretched " + rarity, typeof(RectTransform), typeof(MarathonSelectionBorder));
                borderObject.transform.SetParent(canvas.transform, false);
                var border = borderObject.GetComponent<MarathonSelectionBorder>();
                border.rectTransform.sizeDelta = new Vector2(300, 200);
                border.rectTransform.localScale = new Vector3(2.4f, .65f, 1);
                border.rectTransform.anchoredPosition = new Vector2(-400, 380 - tier * 190);
                border.SetRarities(tint, tint); border.thickness = 4;
                // Static frame measurement on a deliberately nonuniform transform.
                border.pixelsPerSecond = 0;
                using (var mesh = new VertexHelper())
                {
                    Call(border, "OnPopulateMesh", mesh);
                    UIVertex a = default, b = default;
                    mesh.PopulateUIVertex(ref a, 0); mesh.PopulateUIVertex(ref b, 1);
                    float horizontalWidth = border.transform.TransformVector(b.position - a.position).magnitude;
                    int firstVertical = Mathf.CeilToInt(300 / border.pixelLength) * 4;
                    mesh.PopulateUIVertex(ref a, firstVertical); mesh.PopulateUIVertex(ref b, firstVertical + 3);
                    Check(Mathf.Abs(horizontalWidth - border.transform.TransformVector(b.position - a.position).magnitude) < .01f, "Unequal horizontal/vertical border width.");
                }
                border.pixelsPerSecond = 160; Set(border, "distance", tier % 2 == 0 ? 150f : 320f); border.SetVerticesDirty();
                var bright = MarathonSelectionBorder.VibrantTint(tint);
                Color.RGBToHSV(tint, out float hue, out float saturation, out _);
                Color.RGBToHSV(bright, out float brightHue, out _, out _);
                Check(saturation < .01f || Mathf.Abs(hue - brightHue) < .001f, "Trail head changed rarity hue.");
                for (int kind = 0; kind < 2; kind++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RewardIconPreviewAuthoring.Folder + "/" + rarity + (kind == 0 ? "_Buff" : "_Debuff") + "_IconVFX.prefab");
                    var icon = UnityEngine.Object.Instantiate(prefab, canvas.transform);
                    ((RectTransform)icon.transform).anchoredPosition = new Vector2(190 + kind * 270, 380 - tier * 190);
                    var effect = icon.GetComponentInChildren<RewardIconBackdrop>();
                    effect.previewAnimation = true; Call(effect, "Fit"); Set(effect, "clock", 1.3f); effect.SetAllDirty();
                }
            }
            typeof(CastleCelebrationValidation).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[]{canvas, scene, "Logs/RewardBoulderFeedback-preview.png"});
            System.IO.File.WriteAllText("Logs/RewardBoulderFeedback-validation.txt", "PASS: boulders move through all board animation flags, bounce during row clears, freeze for real pauses; eight new audio variants per effect; equal transformed border thickness; rarity-matched highlight hues. Rendered all ten shared icon profiles without modifying them.");
            Debug.Log("Reward and boulder feedback validation passed.");
        }
        finally
        {
            // Preview-scene teardown owns these objects; avoid runtime delayed Destroy.
            rocks?.Clear(); EditorSceneManager.ClosePreviewScene(scene); UnityEngine.Random.state = random;
        }
    }

    public static void Apply()
    {
        const string spritePath = "Assets/Sprites/UI/InversionBoardVFX.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(spritePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        var assets = GameModeAssets.Load();
        var rockClips = new AudioClip[8];
        for (int i = 0; i < rockClips.Length; i++) rockClips[i] = Clip("Boulder-Away/CrumblingRocks_SFX (" + (i + 1) + ")");
        assets.boulderImpactSfx = rockClips[0];
        assets.boulderImpactAlternates = new AudioClip[7];
        System.Array.Copy(rockClips, 1, assets.boulderImpactAlternates, 0, 7);
        EditorUtility.SetDirty(assets);
        var ghost = Modifier("Hallucination");
        ghost.hallucinationSpawnSfx = Clip("GhostSpawn");
        ghost.hallucinationMergeSfx = Clip("GhostMerge");
        ghost.hallucinationDeathSfx = Clip("GhostDestroyed");
        EditorUtility.SetDirty(ghost);
        var inversion = Modifier("Inversion");
        inversion.inversionSfx = Clip("InversionActivate");
        inversion.inversionBoardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        inversion.inversionActiveSeconds = 8f; inversion.inversionRestSeconds = 12f;
        inversion.description = "Trust your instincts? Think again! A swirling curse reverses your controls, then fades just long enough to keep you guessing.";
        EditorUtility.SetDirty(inversion);
        var flip = Modifier("FlipTheBoard"); flip.flipSfx = Clip("BoardFlip");
        flip.flipWarningSprite = ImportWarning("FlipBoardWarning"); EditorUtility.SetDirty(flip);
        var bombard = Modifier("Bombardment"); bombard.bombardmentImpactSfx = rockClips[0];
        bombard.bombardmentImpactAlternates = rockClips;
        bombard.bombardmentWarningSprite = ImportWarning("BombardmentWarning"); EditorUtility.SetDirty(bombard);
        var boulder = Modifier("BouldersAway");
        boulder.description = "Heads up! Bouncing boulders batter your beasts and smash through stone. The longer the battle rages, the harder the rocks rain down!";
        EditorUtility.SetDirty(boulder);
        AssetDatabase.SaveAssets();
        Debug.Log("Modifier feedback sprites, audio and descriptions assigned.");
    }
    static Sprite ImportWarning(string name)
    {
        string path = "Assets/Sprites/UI/" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static LevelModifierSO Modifier(string name) => AssetDatabase.LoadAssetAtPath<LevelModifierSO>("Assets/ScriptableObjects/LevelModifier/" + name + ".asset");
    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/LevelModifier/" + name + ".wav");
}
#endif
