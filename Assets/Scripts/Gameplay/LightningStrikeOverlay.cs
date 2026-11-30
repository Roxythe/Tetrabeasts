using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Cosmetic only: a failed strike must never interrupt the board's lightning resolution.
public sealed class LightningStrikeOverlay : MonoBehaviour
{
    sealed class Playback
    {
        public AnimationClip clip;
        public GameObject target;
        public float rate;
    }

    readonly List<Playback> playback = new List<Playback>();
    float elapsed, duration;
    Board owner;

    public static void Play(Board board, int column)
    {
        try
        {
            var assets = GameplayPresentationAssets.Load();
            var parent = board ? board.GetComponentInParent<Canvas>() : null;
            if (!parent || !board.gridRoot || !assets || assets.lightningStrikes == null || assets.lightningStrikes.Length == 0) return;
            var prefab = assets.lightningStrikes[UnityEngine.Random.Range(0, assets.lightningStrikes.Length)];
            if (!prefab) return;
            var game = FindFirstObjectByType<GameController>();
            Create(board, parent.rootCanvas, prefab, column, game ? game.pausePanel : null);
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

            var rect = (RectTransform)instance.transform;
            // Retain authored size, scale and vertical placement; center only on the struck column.
            Vector3 world = rect.position;
            world.x = board.gridRoot.TransformPoint(board.CellToAnchoredPos(new Vector2Int(column, 0))).x;
            rect.position = world;
            rect.SetAsLastSibling();
            foreach (var graphic in instance.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;

            var lifetime = instance.AddComponent<LightningStrikeOverlay>();
            lifetime.owner = board;
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
            {
                if (!animator.runtimeAnimatorController) { animator.enabled = false; continue; }
                animator.Rebind(); animator.Update(0);
                var state = animator.GetCurrentAnimatorStateInfo(0);
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                if (clips.Length == 0) { animator.enabled = false; continue; }
                var clip = clips[0].clip;
                float rate = Mathf.Max(.01f, Mathf.Abs(animator.speed * state.speed * state.speedMultiplier));
                lifetime.playback.Add(new Playback { clip = clip, target = animator.gameObject, rate = rate });
                lifetime.duration = Mathf.Max(lifetime.duration, clip.length / rate);
                // Authored clips loop in previews. Sample only one cycle here, with the
                // same clock as cleanup, so they cannot wrap or advance during pause.
                animator.enabled = false;
                clip.SampleAnimation(animator.gameObject, 0);
            }
            lifetime.duration = Mathf.Max(.1f, lifetime.duration);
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

    void Update() => Advance(Time.deltaTime);

    void Advance(float delta)
    {
        if (!owner || !owner.isActiveAndEnabled) { Remove(gameObject); return; }
        elapsed += Mathf.Max(0, delta);
        if (elapsed >= duration) { Remove(gameObject); return; }
        foreach (var item in playback)
            if (item.target)
                item.clip.SampleAnimation(item.target, Mathf.Min(elapsed * item.rate, Mathf.Max(0, item.clip.length - .0001f)));
    }

    static void Remove(GameObject instance)
    {
        if (!instance) return;
        instance.SetActive(false);
        if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance);
    }
}
