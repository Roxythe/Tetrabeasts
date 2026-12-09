using UnityEngine;

// Short global "ignore menu clicks" window that starts whenever a UI panel opens or closes.
// Stops a fast double click from closing one panel and then hitting whatever menu button
// was sitting underneath it (e.g. close Shop -> accidentally open Select Monster).
public static class UIInputCooldown
{
    public const float DefaultSeconds = 0.5f;

    static float _blockedUntil = -1f;

    // Uses unscaled time so it still works while menus pause the game (timeScale = 0).
    public static bool IsActive => Time.unscaledTime < _blockedUntil;

    public static void Trigger(float seconds = DefaultSeconds)
    {
        if (!Application.isPlaying)
            return;

        _blockedUntil = Mathf.Max(_blockedUntil, Time.unscaledTime + Mathf.Max(0f, seconds));
    }

    public static void Clear()
    {
        _blockedUntil = -1f;
    }

    // Statics survive between play sessions when domain reload is off, and unscaledTime restarts at 0.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        _blockedUntil = -1f;
    }
}
