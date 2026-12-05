using System.Collections;
using UnityEngine;

// Keep gameplay strikes independent of the much larger help-demo art collection.
[CreateAssetMenu(menuName = "Tetrabeasts/Lightning Strike Assets")]
public sealed class LightningStrikeAssets : ScriptableObject
{
    public GameObject[] lightningStrikes;
    public AudioClip[] lightningSounds;
    static LightningStrikeAssets cached;
    public static LightningStrikeAssets Load()
    {
        if (!cached) cached = Resources.Load<LightningStrikeAssets>("LightningStrikeAssets");
        return cached;
    }
    public static IEnumerator Preload()
    {
        if (!cached)
        {
            var request = Resources.LoadAsync<LightningStrikeAssets>("LightningStrikeAssets");
            yield return request;
            cached = request.asset as LightningStrikeAssets;
        }
        if (!cached || cached.lightningSounds == null) yield break;
        foreach (var clip in cached.lightningSounds)
        {
            if (!clip) continue;
            clip.LoadAudioData();
            while (clip && clip.loadState == AudioDataLoadState.Loading) yield return null;
        }
    }
}
