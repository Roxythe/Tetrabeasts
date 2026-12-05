#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class CombatPresentationValidation
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
    static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Private).Invoke(target, args);
    static void Check(bool ok, string reason) { if (!ok) throw new Exception(reason); }

    [MenuItem("Tetrabeasts/Validate Combat Presentation Performance")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Run outside Play mode.");
        var scene = EditorSceneManager.NewPreviewScene();
        var random = UnityEngine.Random.state;
        try
        {
            var canvas = new GameObject("Combat validation", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            SceneManager.MoveGameObjectToScene(canvas.gameObject, scene);
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920, 1080);
            var board = new GameObject("Board", typeof(RectTransform), typeof(Board)).GetComponent<Board>();
            board.transform.SetParent(canvas.transform, false);
            ((RectTransform)board.transform).sizeDelta = new Vector2(480, 720);
            board.width = 10; board.height = 16;
            Call(board, "Awake"); board.RecomputeCellMetrics(); Call(board, "DrawGridOverlay");
            for (int i = 0; i < 100; i++)
            {
                var tile = board.InstantiateTileUI(Color.red);
                board.Place(new Vector2Int(i % 10, i / 10), tile);
            }
            var maintain = (Action)Delegate.CreateDelegate(typeof(Action), board, typeof(Board).GetMethod("MaintainBoardVfxLayering", Private));
            maintain();
            var lines = (List<Transform>)Get(board, "gridLineVisuals");
            Check(lines.Count == 28, "All horizontal and vertical lines must be cached.");
            for (int i = 0; i < lines.Count; i++) Check(lines[i].GetSiblingIndex() == board.gridRoot.childCount - lines.Count + i, "Grid must remain above newly added tiles.");
            // Compare the prior per-frame grid traversal/reordering with the maintained path.
            Action oldGridPass = () =>
            {
                var found = new List<Transform>();
                for (int i = 0; i < board.gridRoot.childCount; i++)
                {
                    var child = board.gridRoot.GetChild(i);
                    if (child && child.name.StartsWith("GridLine_", StringComparison.Ordinal)) found.Add(child);
                }
                foreach (var line in found) line.SetAsLastSibling();
            };
            (double ms, long bytes) Measure(Action action)
            {
                action();
                var clock = new Stopwatch();
                // Unity's Mono runtime can return a constant zero from the .NET
                // allocation counter. Collect actual Unity allocation samples.
                using var allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc", 100000,
                    ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
                clock.Start(); for (int i = 0; i < 500; i++) action(); clock.Stop();
                allocations.Stop();
                long bytes = allocations.Valid ? 0 : -1;
                for (int i = 0; i < allocations.Count; i++) bytes += allocations.GetSample(i).Value;
                return (clock.Elapsed.TotalMilliseconds, bytes);
            }
            var previous = Measure(oldGridPass); var current = Measure(maintain);
            UnityEngine.Debug.Log($"Grid benchmark: old {previous.ms:F2}ms / {previous.bytes} bytes; new {current.ms:F2}ms / {current.bytes} bytes over 500 passes.");
            if (previous.bytes > 0 && current.bytes >= 0)
                Check(current.bytes < previous.bytes, "Grid maintenance should reduce recurring traversal/list/string allocations.");
            else
                UnityEngine.Debug.LogWarning("Allocation samples unavailable in this editor; allocation comparison was not validated.");

            var sampleMonster = ScriptableObject.CreateInstance<MonsterData>();
            sampleMonster.name = "CombatPresentationValidation_SkinLookup";
            (double ms, long bytes) skinBefore, skinAfter;
            try
            {
                var skinLookup = (Func<MonsterData, int>)Delegate.CreateDelegate(typeof(Func<MonsterData, int>), board,
                    typeof(Board).GetMethod("GetMonsterSkinForFrame", Private));
                int expectedSkin = MonsterSkinStore.GetValidSelected(sampleMonster);
                Check(skinLookup(sampleMonster) == expectedSkin, "Cached lookup must preserve the selected valid skin.");
                skinBefore = Measure(() => { for (int i = 0; i < 100; i++) MonsterSkinStore.GetValidSelected(sampleMonster); });
                skinAfter = Measure(() => { for (int i = 0; i < 100; i++) skinLookup(sampleMonster); });
                if (skinBefore.bytes > 0 && skinAfter.bytes >= 0)
                    Check(skinAfter.bytes < skinBefore.bytes, "Crowded-board skin queries must reduce recurring preference-key allocations.");
                Set(board, "portraitSkinCacheFrame", -1);
                Check(skinLookup(sampleMonster) == expectedSkin, "A new frame must revalidate the cached selection.");
            }
            finally { Object.DestroyImmediate(sampleMonster); }

            // Idle pulse frames must leave layout alone, while later row clears
            // still light up and follow their tile's current position.
            var pulseTarget = new GameObject("Pulse target", typeof(RectTransform), typeof(Image));
            pulseTarget.transform.SetParent(canvas.transform, false);
            var pulse = pulseTarget.AddComponent<TetrominoBackgroundPulse>();
            pulse.Configure(Color.blue, false, 3, 1, .2f, .08f, 1.18f, .2f, .2f, .5f, 1, .42f, 1.22f, true, 0);
            var pulseImage = (Image)Get(pulse, "pulseImage");
            var glowImage = (Image)Get(pulse, "glowImage");
            var beforePosition = pulseImage.rectTransform.anchoredPosition;
            ((RectTransform)pulseTarget.transform).anchoredPosition = new Vector2(70, 90);
            for (int i = 0; i < 100; i++) pulse.Advance(.016f);
            Check(!pulseImage.enabled && !glowImage.enabled && pulseImage.rectTransform.anchoredPosition == beforePosition,
                "Invisible pulses must not keep updating their layout.");
            pulse.PlayRowClearPulse(0, .1f, .1f, 1, .1f, 1.2f); pulse.Advance(.05f);
            Check(pulseImage.enabled && glowImage.enabled && pulseImage.rectTransform.anchoredPosition == new Vector2(70, 90),
                "Visible row-clear pulses must resume and track the tile's new position.");
            pulse.Advance(1);
            Check(!pulseImage.enabled && !glowImage.enabled, "Finished row-clear pulses must hide both layers.");

            var damage = canvas.gameObject.AddComponent<FloatingDamageText>();
            damage.EnableManualHelpPreview(); damage.SetFallbackRoot(board.gridRoot);
            var popupRoot = (RectTransform)Get(damage, "textRoot");
            Check(popupRoot.GetComponent<Canvas>() && !popupRoot.GetComponent<Canvas>().overrideSorting, "Damage numbers need an isolated batch without overriding UI ordering.");
            var tileRoot = board.gridRoot.GetChild(0) as RectTransform;
            int popupCount = popupRoot.childCount;
            for (int i = 0; i < 12; i++) damage.ShowUnitDamage(tileRoot, i + 1, FloatingDamageText.DamageKind.Poison, false, Board.DamageSource.FloorPoison);
            Check(((IList)Get(damage, "activePopups")).Count == 1, "Repeated damage from one unit/source must replace its old number.");
            damage.ShowUnitDamage(tileRoot, 4, FloatingDamageText.DamageKind.Fire, false, Board.DamageSource.FloorBurn);
            damage.Show(tileRoot, 3, FloatingDamageText.DamageKind.Heal, false);
            Check(((IList)Get(damage, "activePopups")).Count == 3 && popupRoot.childCount == popupCount, "Different sources/heals stay independent and reuse prewarmed objects.");
            var text = popupRoot.GetComponentsInChildren<TextMeshProUGUI>().First();
            Color vertexColor = text.color;
            damage.AdvanceHelpPreview(.25f);
            Check(text.color == vertexColor && text.canvasRenderer.GetAlpha() < 1 && text.canvasRenderer.GetAlpha() > 0, "Fading must use renderer opacity without changing TMP vertex data.");
            damage.AdvanceHelpPreview(2);
            damage.AdvanceHelpPreview(0);
            Check(((IList)Get(damage, "activePopups")).Count == 0, "Damage text must return to its pool after fading.");

            var logRoot = new GameObject("Log", typeof(RectTransform), typeof(ScrollRect));
            logRoot.SetActive(false); logRoot.transform.SetParent(canvas.transform, false);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            content.SetParent(logRoot.transform, false); content.sizeDelta = new Vector2(400, 600);
            var template = new GameObject("Template", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(BattleLogAutoFitLine)).GetComponent<TextMeshProUGUI>();
            template.transform.SetParent(content, false); template.gameObject.SetActive(false);
            var log = logRoot.AddComponent<BattleLogUI>();
            Set(log, "scrollRect", logRoot.GetComponent<ScrollRect>()); Set(log, "contentRoot", content);
            Set(log, "linePrefab", template); Set(log, "visualRoot", logRoot);
            logRoot.GetComponent<ScrollRect>().content = content;
            log.enabled = false; logRoot.SetActive(true);
            var warmup = log.Prewarm(); while (warmup.MoveNext()) { }
            int lineCount = content.childCount;
            for (int i = 0; i < 120; i++) Call(log, "AddLine", "Event " + i);
            Check(((Queue<string>)Get(log, "_buffer")).Count == 80 && ((Queue<TMP_Text>)Get(log, "_active")).Count == 0,
                "Burst data must record immediately without building visual rows during damage callbacks.");
            var render = (IEnumerator)Call(log, "RefreshLayoutNextFrame");
            int lastCount = 0;
            while (render.MoveNext())
            {
                int next = ((Queue<TMP_Text>)Get(log, "_active")).Count;
                Check(next - lastCount <= 4, "Log rendering must be bounded to four new rows per batch.");
                lastCount = next;
            }
            var active = (Queue<TMP_Text>)Get(log, "_active");
            Check(active.Count == 80 && active.Peek().text == "Event 40" && active.Last().text == "Event 119", "Log must retain the most recent 80 entries in order.");
            Check(content.childCount == lineCount, "A full burst must reuse prewarmed log rows without instantiating more.");
            // Exercise ordered/coalesced writes only in an isolated test directory.
            string writeDirectory = Path.Combine("Logs", "ProgressWriterValidation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(writeDirectory);
            try
            {
                string path = Path.Combine(writeDirectory, "progress.json");
                var writer = new BackgroundTextFileWriter();
                for (int i = 0; i < 100; i++) writer.Enqueue(path, "{\"version\":" + i + "}");
                writer.Flush();
                Check(File.ReadAllText(path) == "{\"version\":99}", "Flush must persist the newest complete progress snapshot.");
                Check(writer.TryTakeCompletion(out var error) && error == null, "Background save must report successful completion.");
                writer.Enqueue(path, "{\"version\":100}"); writer.Flush();
                Check(File.ReadAllText(path) == "{\"version\":100}" && !File.Exists(path + ".writing"), "Later saves must replace the complete file without stale snapshots or temporary files.");
            }
            finally { Directory.Delete(writeDirectory, true); }
            string allocationReport = previous.bytes > 0 && current.bytes >= 0
                ? $"Allocated bytes: previous {previous.bytes:N0}; updated {current.bytes:N0}."
                : "Allocation measurement unavailable; allocation comparison not validated.";
            string report = $"PASS: grid ordering, idle/active row-clear pulse behavior, numeric popup reuse/source isolation/renderer fade, batched battle log ordering and bounded pool, skin cache refresh, ordered background progress writes.\n500 grid passes / 100 tiles: previous {previous.ms:F2} ms; updated {current.ms:F2} ms. {allocationReport}\n50,000 same-frame skin queries: previous {skinBefore.ms:F2} ms / {skinBefore.bytes:N0} bytes; updated {skinAfter.ms:F2} ms / {skinAfter.bytes:N0} bytes.\nThis is a focused editor benchmark, not a full gameplay frame-rate measurement.\n";
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/CombatPresentation-validation.txt", report);
            UnityEngine.Debug.Log(report);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            UnityEngine.Random.state = random;
        }
    }
}
#endif
