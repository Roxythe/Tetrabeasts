using UnityEngine;

// Both sides use the same non-looping clip. Hold its last frame between passes.
public sealed class BoardBorderReplay : MonoBehaviour
{
    Animator[] sides;
    float restartAt;

    void Awake() => sides = GetComponentsInChildren<Animator>(true);

    void OnEnable() => restartAt = 0f;

    void LateUpdate()
    {
        if (restartAt == 0f)
        {
            if (sides.Length == 0 || !sides[0].isInitialized ||
                sides[0].GetCurrentAnimatorStateInfo(0).normalizedTime < 1f) return;

            restartAt = Time.unscaledTime + Random.Range(1f, 6f);
            return;
        }

        if (Time.unscaledTime < restartAt) return;
        foreach (var side in sides)
            if (side.isActiveAndEnabled) side.Play(0, 0, 0f);
        restartAt = 0f;
    }
}
