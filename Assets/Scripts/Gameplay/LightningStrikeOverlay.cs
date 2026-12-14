using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Cosmetic only: a failed strike must never interrupt the board's lightning resolution.
public sealed class LightningStrikeOverlay : MonoBehaviour
{
    sealed class Playback
    {
        public Image target;
        public Sprite[] frames;
        public float framesPerSecond;
    }

    readonly List<Playback> playback = new List<Playback>();
    const float FlashSeconds = .035f;
    const float FadeEndSeconds = .16f;
    float elapsed, duration;
    Board owner;
    CanvasGroup opacity;
    bool reusable;

    internal static IEnumerator Prewarm(GameController game)
    {
        var board = game.gameBoard;
        var canvas = board ? board.GetComponentInParent<Canvas>() : null;
        var assets = LightningStrikeAssets.Load();
        if (!canvas || !assets || assets.lightningStrikes == null) yield break;
        game.lightningOverlays = new LightningStrikeOverlay[assets.lightningStrikes.Length];
        for (int i = 0; i < assets.lightningStrikes.Length; i++)
        {
            var prefab = assets.lightningStrikes[i];
            if (!prefab) continue;
            try
            {
                var strike = Create(board, canvas.rootCanvas, prefab, 0, game.pausePanel);
                strike.reusable = true;
                strike.gameObject.SetActive(false);
                game.lightningOverlays[i] = strike;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Could not prepare lightning strike: " + error.Message, board);
            }
            yield return null;
        }
    }

    public static void Play(GameController game, int column)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        game.LastLightningFrame = Time.frameCount;
#endif
        var board = game.gameBoard;
        try
        {
            var assets = LightningStrikeAssets.Load();
            if (!board || !board.gridRoot || !assets || assets.lightningStrikes == null || assets.lightningStrikes.Length == 0) return;
            int index = UnityEngine.Random.Range(0, assets.lightningStrikes.Length);
            var prefab = assets.lightningStrikes[index];
            if (!prefab) return;
            var cached = game.lightningOverlays;
            var strike = cached != null && index < cached.Length ? cached[index] : null;
            if (strike && !strike.gameObject.activeSelf)
                strike.Begin(column);
            else
            {
                // Allow an overlapping strike without resetting the previous animation.
                var parent = board.GetComponentInParent<Canvas>();
                if (!parent) return;
                Create(board, parent.rootCanvas, prefab, column, game.pausePanel);
            }
            if (AudioManager.I && assets.lightningSounds != null && assets.lightningSounds.Length > 0)
                AudioManager.I.PlaySFX(assets.lightningSounds[UnityEngine.Random.Range(0, assets.lightningSounds.Length)]);
        }
        catch (Exception error)
        {
            Debug.LogWarning("Lightning strike presentation could not play; column resolution will continue. " + error.Message, board);
        }
    }

    static LightningStrikeOverlay Create(Board board, Canvas canvas, GameObject prefab, int column, GameObject pausePanel)
    {
        var instance = Instantiate(prefab, canvas.transform, false);
        instance.name = "Lightning special strike";
        try
        {
            // Unity's missing-component objects need its bool check, not the CLR ?? operator.
            var layer = instance.GetComponent<Canvas>();
            if (!layer) layer = instance.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingLayerID = canvas.sortingLayerID;
            layer.sortingOrder = short.MaxValue - 1;
            EnsurePauseLayer(pausePanel, canvas);

            foreach (var graphic in instance.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;

            var lifetime = instance.AddComponent<LightningStrikeOverlay>();
            lifetime.owner = board;
            lifetime.opacity = instance.AddComponent<CanvasGroup>();
            lifetime.opacity.blocksRaycasts = false;
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
            {
                if (!animator.runtimeAnimatorController) { animator.enabled = false; continue; }
                animator.Rebind(); animator.Update(0);
                var state = animator.GetCurrentAnimatorStateInfo(0);
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                if (clips.Length == 0) { animator.enabled = false; continue; }
                var clip = clips[0].clip;
                float rate = Mathf.Max(.01f, Mathf.Abs(animator.speed * state.speed * state.speedMultiplier));
                animator.enabled = false;
                // All three strikes animate only Image.sprite. Cache the authored frames
                // once so the animation system does no binding or sampling during combat.
                var image = animator.GetComponent<Image>();
                if (!image) continue;
                var frames = new Sprite[Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate))];
                for (int i = 0; i < frames.Length; i++)
                {
                    clip.SampleAnimation(animator.gameObject, (i + .5f) / clip.frameRate);
                    frames[i] = image.sprite;
                }
                lifetime.playback.Add(new Playback { target = image, frames = frames, framesPerSecond = rate * clip.frameRate });
                lifetime.duration = Mathf.Max(lifetime.duration, clip.length / rate);
            }
            lifetime.duration = Mathf.Clamp(lifetime.duration, .1f, FadeEndSeconds);
            lifetime.Begin(column);
            return lifetime;
        }
        catch
        {
            Remove(instance);
            throw;
        }
    }

    static void EnsurePauseLayer(GameObject panel, Canvas canvas)
    {
        if (!panel) return;
        var layer = panel.GetComponent<Canvas>();
        if (!layer) layer = panel.AddComponent<Canvas>();
        layer.overrideSorting = true;
        layer.sortingLayerID = canvas.sortingLayerID;
        layer.sortingOrder = short.MaxValue;
        if (!panel.GetComponent<GraphicRaycaster>()) panel.AddComponent<GraphicRaycaster>();
        // Keep this for the scene's lifetime: ending one strike must not demote
        // an open pause menu while another strike is still active.
    }

    void Begin(int column)
    {
        elapsed = 0f;
        opacity.alpha = 1f;
        foreach (var item in playback) item.target.sprite = item.frames[0];
        Vector3 world = transform.position;
        world.x = owner.gridRoot.TransformPoint(owner.CellToAnchoredPos(new Vector2Int(column, 0))).x;
        transform.position = world;
        gameObject.SetActive(true);
    }

    void Update() => Advance(Time.deltaTime);

    void Advance(float delta)
    {
        if (!owner) { Remove(gameObject); return; }
        elapsed += Mathf.Max(0, delta);
        if (!owner.isActiveAndEnabled || elapsed >= duration)
        {
            if (reusable) gameObject.SetActive(false);
            else Remove(gameObject);
            return;
        }
        if (delta <= 0f) return;
        // Leave the initial flash intact, then reveal the descending column spark.
        opacity.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlashSeconds, duration, elapsed));
        foreach (var item in playback)
            if (item.target)
                item.target.sprite = item.frames[Mathf.Min((int)(elapsed * item.framesPerSecond), item.frames.Length - 1)];
    }

    static void Remove(GameObject instance)
    {
        if (!instance) return;
        instance.SetActive(false);
        if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance);
    }
}
