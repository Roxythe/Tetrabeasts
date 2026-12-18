#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit menu action only. Never run validation automatically when a project opens.
public static class LightningSpecialValidation
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

    static Board CreateBoard(Canvas canvas)
    {
        var board = new GameObject("Board", typeof(RectTransform), typeof(Board)).GetComponent<Board>();
        board.transform.SetParent(canvas.transform, false);
        ((RectTransform)board.transform).sizeDelta = new Vector2(480, 720);
        board.width = 8; board.height = 12;
        Call(board, "Awake"); Set(board, "_gc", null); board.RecomputeCellMetrics();
        return board;
    }

    [MenuItem("Tetrabeasts/Validate Lightning Special")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Run outside Play mode.");
        var scene = EditorSceneManager.NewPreviewScene();
        var random = UnityEngine.Random.state;
        IEnumerator cascade = null;
        try
        {
            var canvas = new GameObject("Lightning regression", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            SceneManager.MoveGameObjectToScene(canvas.gameObject, scene);
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920, 1080);
            var board = CreateBoard(canvas);
            var create = typeof(LightningStrikeOverlay).GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic);
            var assets = LightningStrikeAssets.Load();
            Check(assets && assets.lightningStrikes.Length == 3, "All three authored strikes must be available.");
            foreach (var prefab in assets.lightningStrikes)
            {
                Check(!prefab.GetComponent<Canvas>(), "Fixture must exercise a prefab without a Canvas, as in the reported error.");
                var authored = (RectTransform)prefab.transform;
                var strike = (LightningStrikeOverlay)create.Invoke(null, new object[] { board, prefab, 3 });
                var rect = (RectTransform)strike.transform;
                Check(rect.parent == board.underlayRoot && !strike.GetComponent<Canvas>() &&
                    board.underlayRoot.GetSiblingIndex() < board.gridRoot.GetSiblingIndex() &&
                    board.gridRoot.GetSiblingIndex() < board.overlayRoot.GetSiblingIndex(),
                    "Strike must render below the grid and the travelling spark above it.");
                Check(Mathf.Abs(rect.position.x - board.gridRoot.TransformPoint(board.CellToAnchoredPos(new Vector2Int(3, 0))).x) < .01f,
                    "Strike must align to the activated column.");
                Check(rect.sizeDelta == authored.sizeDelta && rect.localScale == authored.localScale && Mathf.Abs(rect.anchoredPosition.y - authored.anchoredPosition.y) < .01f,
                    "Authored size, scale and vertical placement must be preserved.");
                Check(strike.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), "Strike must not consume UI input.");
                Check(((IList)Get(strike, "playback")).Count == 1 && strike.GetComponentsInChildren<Animator>().All(a => !a.enabled),
                    "Only one authored clip should play, without a separately looping Animator.");
                const float duration = 1.02f;
                var fade = strike.GetComponent<CanvasGroup>();
                Check(fade && fade.alpha == 1f, "The strike should flash at full brightness.");
                var firstSprite = strike.GetComponent<Image>().sprite;
                Call(strike, "Advance", duration * .5f);
                Check(fade.alpha > 0 && fade.alpha < 1, "The moving spark should become visible through the fading strike.");
                Check(strike.GetComponent<Image>().sprite != firstSprite, "The selected strike must animate, not freeze on its first sprite.");
                var middleSprite = strike.GetComponent<Image>().sprite;
                for (int i = 0; i < 10; i++) Call(strike, "Advance", 0f);
                Check(strike && strike.GetComponent<Image>().sprite == middleSprite && Mathf.Approximately((float)Get(strike, "elapsed"), duration * .5f),
                    "Pausing must freeze playback and lifetime together.");
                var other = (LightningStrikeOverlay)create.Invoke(null, new object[] { board, prefab, 4 });
                Call(strike, "Advance", duration);
                Check(!strike && other && other.transform.parent == board.underlayRoot,
                    "Completing one strike must leave overlapping strikes behind the grid.");
                Set(other, "reusable", true);
                Call(other, "Advance", duration + .1f);
                Check(!other.gameObject.activeSelf, "Prepared strikes should return to the pool.");
                Call(other, "Begin", 2);
                Check(other.gameObject.activeSelf && other.GetComponent<CanvasGroup>().alpha == 1 && other.GetComponent<Image>().sprite == firstSprite,
                    "Reused strikes must restart at full brightness on their first frame.");
                Object.DestroyImmediate(other.gameObject);
                var cancelled = (LightningStrikeOverlay)create.Invoke(null, new object[] { board, prefab, 3 });
                board.enabled = false; Call(cancelled, "Advance", 0f); board.enabled = true;
                Check(!cancelled, "Leaving the board must clean up an unfinished strike.");
            }

            // Exercise the same cascade/removal on a new board and on a serialized/restored board.
            foreach (bool restored in new[] { false, true })
            {
                Object.DestroyImmediate(board.gameObject);
                board = CreateBoard(canvas);
                var targets = new List<Vector2Int> { new Vector2Int(3, 9), new Vector2Int(3, 5), new Vector2Int(3, 1) };
                var neighbor = new Vector2Int(4, 1);
                foreach (var cell in targets.Concat(new[] { neighbor }))
                {
                    var tile = board.InstantiateTileUI(Color.cyan);
                    tile.anchoredPosition = board.CellToAnchoredPos(cell); board.Place(cell, tile);
                }
                int row = 0;
                foreach (Board.FloorEffectType type in Enum.GetValues(typeof(Board.FloorEffectType)))
                    Check(board.SetFloorEffect(new Vector2Int(3, row++), type, 1, 1, -1), $"Could not place {type}.");
                Check(board.AddBossLightning(new Vector2Int(3, 0), 1, 1, 3), "Boss lightning must overlap a floor effect.");
                Check(board.AddBossLightning(new Vector2Int(3, 11), 1, 1, 3), "Place lightning above impact.");
                board.SetFloorEffect(new Vector2Int(4, 0), Board.FloorEffectType.Spike, 1, 1, -1);
                if (restored)
                {
                    var saved = JsonUtility.FromJson<MarathonMatchSnapshot.BoardState>(JsonUtility.ToJson(board.CaptureMarathonBoard()));
                    // Restore into a fresh board just as a loaded gameplay scene does.
                    Object.DestroyImmediate(board.gameObject);
                    board = CreateBoard(canvas);
                    board.RestoreMarathonBoard(saved, new MatchSnapshotAssets());
                }
                var placed = (Dictionary<Vector2Int, RectTransform>)Get(board, "placed");
                var affected = Enumerable.Range(0, board.height).Select(y => new Vector2Int(3, y)).ToList();
                Check(affected.Count(board.HasFloorEffect) == row + 1, "Missing test floor effects before strike.");
                cascade = (IEnumerator)Call(board, "AnimateSpecialDestruction", SpecialType.Bolt, new Vector2Int(3, 10), targets, affected, new Func<float>(() => .05f));
                for (int i = 0; i < 3; i++) Check(cascade.MoveNext(), "Lightning must animate before resolution.");
                Check(placed[targets[0]].GetComponent<CanvasGroup>().alpha == 1, "The initial flash must precede destruction.");
                for (int i = 0; i < 3; i++) Check(cascade.MoveNext(), "The current must travel down the column.");
                Check(board.GetComponentInChildren<LightningColumnSpark>() && board.IsSpecialAnimating,
                    "Both new and restored boards must show the travelling column border.");
                Check(placed[targets[0]].GetComponent<CanvasGroup>().alpha == 0 && placed[targets[2]].GetComponent<CanvasGroup>().alpha == 1,
                    "Top targets must disintegrate before bottom targets.");
                int steps = 6;
                while (cascade.MoveNext()) Check(++steps <= 21, "The cascade must finish with the strike.");
                Check(steps == 21, "The flash, travelling spark and fade should take 1.02 seconds.");
                ((IDisposable)cascade).Dispose(); cascade = null;
                board.ApplySpecialToEnvironment(affected, SpecialType.Bolt);
                Check(!affected.Any(board.HasFloorEffect), "Lightning must remove all floor effects in the column.");
                board.RemoveCellsAndFall(targets, out var removed, out _, out _, settleImmediately: false);
                Check(removed.Count == targets.Count && targets.All(c => !placed.ContainsKey(c)), "All targeted column tiles must be removed.");
                Check(placed.ContainsKey(neighbor) && board.HasFloorEffect(new Vector2Int(4, 0)),
                    "Lightning must preserve the adjacent column.");
                Check(!board.IsSpecialAnimating && !board.GetComponentInChildren<LightningColumnSpark>(), "Cascade must release its lock and clean up its spark.");
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/LightningSpecial-validation.txt", "PASS: all 3 real prefabs; grid layering; authored placement; frame playback; pause/resume; single-cycle cleanup; overlapping strikes; owner cleanup; new/restored board border cascade, tile/trap removal and adjacent-column preservation.\n");
            Debug.Log("Lightning special validation passed.");
        }
        finally
        {
            (cascade as IDisposable)?.Dispose();
            EditorSceneManager.ClosePreviewScene(scene);
            UnityEngine.Random.state = random;
        }
    }
}
#endif
