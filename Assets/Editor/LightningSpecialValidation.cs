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
            var pause = new GameObject("Pause menu", typeof(RectTransform));
            pause.transform.SetParent(canvas.transform, false);
            pause.SetActive(false);
            var create = typeof(LightningStrikeOverlay).GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic);
            var assets = LightningStrikeAssets.Load();
            Check(assets && assets.lightningStrikes.Length == 3, "All three authored strikes must be available.");
            foreach (var prefab in assets.lightningStrikes)
            {
                Check(!prefab.GetComponent<Canvas>(), "Fixture must exercise a prefab without a Canvas, as in the reported error.");
                var authored = (RectTransform)prefab.transform;
                var strike = (LightningStrikeOverlay)create.Invoke(null, new object[] { board, canvas, prefab, 3, pause });
                var rect = (RectTransform)strike.transform;
                Check(strike.GetComponent<Canvas>() && strike.GetComponent<Canvas>().overrideSorting, "Strike needs a valid override Canvas.");
                Check(Mathf.Abs(rect.position.x - board.gridRoot.TransformPoint(board.CellToAnchoredPos(new Vector2Int(3, 0))).x) < .01f,
                    "Strike must align to the activated column.");
                Check(rect.sizeDelta == authored.sizeDelta && rect.localScale == authored.localScale && Mathf.Abs(rect.anchoredPosition.y - authored.anchoredPosition.y) < .01f,
                    "Authored size, scale and vertical placement must be preserved.");
                Check(pause.GetComponent<Canvas>().sortingOrder > strike.GetComponent<Canvas>().sortingOrder && pause.GetComponent<GraphicRaycaster>(),
                    "Pause menu must render above the strike and remain interactive.");
                Check(strike.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), "Strike must not consume UI input.");
                Check(((IList)Get(strike, "playback")).Count == 1 && strike.GetComponentsInChildren<Animator>().All(a => !a.enabled),
                    "Only one authored clip should play, without a separately looping Animator.");
                float duration = (float)Get(strike, "duration");
                var fade = strike.GetComponent<CanvasGroup>();
                Check(fade && fade.alpha == 1f && duration <= .16f, "The strike should flash at full brightness and clear quickly.");
                var firstSprite = strike.GetComponent<Image>().sprite;
                Call(strike, "Advance", duration * .5f);
                Check(fade.alpha > 0 && fade.alpha < 1, "The moving spark should become visible through the fading strike.");
                Check(strike.GetComponent<Image>().sprite != firstSprite, "The selected strike must animate, not freeze on its first sprite.");
                var middleSprite = strike.GetComponent<Image>().sprite;
                for (int i = 0; i < 10; i++) Call(strike, "Advance", 0f);
                Check(strike && strike.GetComponent<Image>().sprite == middleSprite && Mathf.Approximately((float)Get(strike, "elapsed"), duration * .5f),
                    "Pausing must freeze playback and lifetime together.");
                var other = (LightningStrikeOverlay)create.Invoke(null, new object[] { board, canvas, prefab, 4, pause });
                Call(strike, "Advance", duration);
                Check(!strike && other && pause.GetComponent<Canvas>().sortingOrder > other.GetComponent<Canvas>().sortingOrder,
                    "One completed strike must disappear without lowering the pause menu above another strike.");
                Set(other, "reusable", true);
                Call(other, "Advance", duration + .1f);
                Check(!other.gameObject.activeSelf, "Prepared strikes should return to the pool.");
                Call(other, "Begin", 2);
                Check(other.gameObject.activeSelf && other.GetComponent<CanvasGroup>().alpha == 1 && other.GetComponent<Image>().sprite == firstSprite,
                    "Reused strikes must restart at full brightness on their first frame.");
                Object.DestroyImmediate(other.gameObject);
                var cancelled = (LightningStrikeOverlay)create.Invoke(null, new object[] { board, canvas, prefab, 3, pause });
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
                var trap = new Vector2Int(3, 0);
                board.SetFloorEffect(trap, Board.FloorEffectType.Spike, 1, 1, -1);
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
                var affected = new List<Vector2Int>(targets) { trap };
                cascade = (IEnumerator)Call(board, "AnimateSpecialDestruction", SpecialType.Bolt, new Vector2Int(3, 10), targets, affected, new Func<float>(() => .05f));
                for (int i = 0; i < 3; i++) Check(cascade.MoveNext(), "Lightning must animate before resolution.");
                Check(board.GetComponentInChildren<LightningColumnSpark>() && board.IsSpecialAnimating,
                    "Both new and restored boards must show the travelling column border.");
                Check(placed[targets[0]].GetComponent<CanvasGroup>().alpha == 0 && placed[targets[2]].GetComponent<CanvasGroup>().alpha == 1,
                    "Top targets must disintegrate before bottom targets.");
                for (int i = 0; cascade.MoveNext(); i++) Check(i < 16, "The faster column cascade must finish in under one second.");
                ((IDisposable)cascade).Dispose(); cascade = null;
                // Runtime trap cleanup uses deferred Destroy; preview objects are editor-owned.
                var spike = board.transform.Find("UnderlayRoot/Spike_3_0");
                if (spike) Object.DestroyImmediate(spike.gameObject);
                board.ApplySpecialToEnvironment(affected, SpecialType.Bolt);
                board.RemoveCellsAndFall(targets, out var removed, out _, out _, settleImmediately: false);
                Check(removed.Count == targets.Count && targets.All(c => !placed.ContainsKey(c)), "All targeted column tiles must be removed.");
                Check(placed.ContainsKey(neighbor) && board.HasFloorEffect(new Vector2Int(4, 0)) && !board.HasFloorEffect(trap),
                    "Lightning must clear the struck trap while preserving the adjacent column.");
                Check(!board.IsSpecialAnimating && !board.GetComponentInChildren<LightningColumnSpark>(), "Cascade must release its lock and clean up its spark.");
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/LightningSpecial-validation.txt", "PASS: all 3 real prefabs; missing Canvas; authored placement; frame playback; pause/resume; single-cycle cleanup; overlapping strikes below pause; owner cleanup; new/restored board border cascade, tile/trap removal and adjacent-column preservation.\n");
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
