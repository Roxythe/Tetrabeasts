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
    }

    readonly List<Playback> playback = new List<Playback>();
    float elapsed;
    Board owner;
    CanvasGroup opacity;
    bool reusable;

    internal static IEnumerator Prewarm(GameController game)
    {
        var board = game.gameBoard;
        var assets = LightningStrikeAssets.Load();
        if (!board || !board.underlayRoot || !assets || assets.lightningStrikes == null) yield break;
        game.lightningOverlays = new LightningStrikeOverlay[assets.lightningStrikes.Length];
        for (int i = 0; i < assets.lightningStrikes.Length; i++)
        {
            var prefab = assets.lightningStrikes[i];
            if (!prefab) continue;
            try
            {
                var strike = Create(board, prefab, 0);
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
            if (!board || !board.gridRoot || !board.underlayRoot || !assets || assets.lightningStrikes == null || assets.lightningStrikes.Length == 0) return;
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
                Create(board, prefab, column);
            }
            if (AudioManager.I && assets.lightningSounds != null && assets.lightningSounds.Length > 0)
                AudioManager.I.PlaySFX(assets.lightningSounds[UnityEngine.Random.Range(0, assets.lightningSounds.Length)]);
        }
        catch (Exception error)
        {
            Debug.LogWarning("Lightning strike presentation could not play; column resolution will continue. " + error.Message, board);
        }
    }

    static LightningStrikeOverlay Create(Board board, GameObject prefab, int column)
    {
        // The flash sits below the pieces. The travelling spark stays on the board overlay.
        var instance = Instantiate(prefab, board.underlayRoot, false);
        instance.name = "Lightning special strike";
        try
        {
            foreach (var graphic in instance.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;

            var lifetime = instance.AddComponent<LightningStrikeOverlay>();
            lifetime.owner = board;
            lifetime.opacity = instance.AddComponent<CanvasGroup>();
            lifetime.opacity.blocksRaycasts = false;
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
            {
                if (!animator.runtimeAnimatorController) { animator.enabled = false; continue; }
                animator.Rebind(); animator.Update(0);
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                if (clips.Length == 0) { animator.enabled = false; continue; }
                var clip = clips[0].clip;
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
                lifetime.playback.Add(new Playback { target = image, frames = frames });
            }
            lifetime.Begin(column);
            return lifetime;
        }
        catch
        {
            Remove(instance);
            throw;
        }
    }

    void Begin(int column)
    {
        elapsed = 0f;
        opacity.alpha = 1f;
        foreach (var item in playback) item.target.sprite = item.frames[0];
        var cell = owner.gridRoot.TransformPoint(owner.CellToAnchoredPos(new Vector2Int(column, 0)));
        var local = transform.localPosition;
        local.x = transform.parent.InverseTransformPoint(cell).x;
        transform.localPosition = local;
        gameObject.SetActive(true);
    }

    void Update() => Advance(Time.deltaTime);

    void Advance(float delta)
    {
        if (!owner) { Remove(gameObject); return; }
        elapsed += Mathf.Max(0, delta);
        if (!owner.isActiveAndEnabled || elapsed >= Board.DeathAndBoltSeconds)
        {
            if (reusable) gameObject.SetActive(false);
            else Remove(gameObject);
            return;
        }
        if (delta <= 0f) return;
        // Leave the initial flash intact, then reveal the descending column spark.
        opacity.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Board.BoltFlashSeconds, Board.DeathAndBoltSeconds, elapsed));
        float progress = elapsed / Board.DeathAndBoltSeconds;
        foreach (var item in playback)
            if (item.target)
                item.target.sprite = item.frames[Mathf.Min((int)(progress * item.frames.Length), item.frames.Length - 1)];
    }

    static void Remove(GameObject instance)
    {
        if (!instance) return;
        instance.SetActive(false);
        if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance);
    }
}
