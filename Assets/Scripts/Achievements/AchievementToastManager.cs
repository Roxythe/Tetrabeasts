using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class AchievementToastManager : MonoBehaviour
{
    public static AchievementToastManager I { get; private set; }

    [Header("Data")]
    public AchievementDatabaseSO database;

    [Header("Toast Prefab")]
    public AchievementToastUI toastPrefab;
    public Transform toastParent; // RectTransform under Canvas (bottom-right)

    [Header("Timing")]
    [Min(0)] public float showSeconds = 3f;
    [Min(0)] public float slideSeconds = 0.3f;

    [Header("Audio")]
    public float unlockSfxVolume = 1f;

    readonly Queue<string> _queue = new();
    bool _processing;
    AchievementToastUI _activeToast;

    void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;

        if (database) database.BuildLookup();
    }

    void OnEnable()
    {
        if (PlayerProgress.I != null)
            PlayerProgress.I.AchievementUnlocked += OnAchievementUnlocked;
        if (_queue.Count > 0 && !_processing) StartCoroutine(ProcessQueue());
    }

    void OnDisable()
    {
        if (PlayerProgress.I != null)
            PlayerProgress.I.AchievementUnlocked -= OnAchievementUnlocked;
        StopAllCoroutines();
        _processing = false;
        if (_activeToast) Destroy(_activeToast.gameObject);
        _activeToast = null;
    }

    void OnAchievementUnlocked(string achievementId)
    {
        if (SteamAchievementService.ShouldUseSteamAchievementNotifications)
            return;

        _queue.Enqueue(achievementId);
        if (!_processing) StartCoroutine(ProcessQueue());
    }

    IEnumerator ProcessQueue()
    {
        _processing = true;

        while (_queue.Count > 0)
        {
            string id = _queue.Dequeue();
            var def = database ? database.Get(id) : null;
            if (def == null) continue;

            // Play SFX
            if (AudioManager.I && AudioManager.I.sfxAchievementUnlocked)
                AudioManager.I.PlayUISFX(AudioManager.I.sfxAchievementUnlocked, unlockSfxVolume);

            // Spawn toast
            var toast = Instantiate(toastPrefab, toastParent);
            _activeToast = toast;
            toast.gameObject.SetActive(true);

            toast.Set(def);

            var cg = toast.GetComponent<CanvasGroup>();
            if (!cg) cg = toast.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.alpha = 1f;
            // The EXP and game-over screens stop gameplay time.
            yield return new WaitForSecondsRealtime(showSeconds);
            if (!toast) continue;
            var rect = (RectTransform)toast.transform;
            var canvas = toast.GetComponentInParent<Canvas>().rootCanvas;
            var bounds = (RectTransform)canvas.transform;
            float top = RectTransformUtility.CalculateRelativeRectTransformBounds(bounds, rect).max.y;
            Vector3 start = rect.localPosition;
            Vector3 offset = rect.parent.InverseTransformVector(bounds.TransformVector(Vector3.down * (top - bounds.rect.yMin + 8f)));
            for (float t = 0; rect && t < slideSeconds; t += Time.unscaledDeltaTime)
            {
                rect.localPosition = start + offset * Mathf.SmoothStep(0f, 1f, t / slideSeconds);
                yield return null;
            }
            if (rect)
            {
                rect.localPosition = start + offset;
                Destroy(toast.gameObject);
            }
            _activeToast = null;
        }

        _processing = false;
    }

    public void DEV_ShowToast(string achievementId)
    {
        if (string.IsNullOrEmpty(achievementId)) return;

        if (database) database.BuildLookup();

        _queue.Enqueue(achievementId);
        if (!_processing) StartCoroutine(ProcessQueue());
    }
}
