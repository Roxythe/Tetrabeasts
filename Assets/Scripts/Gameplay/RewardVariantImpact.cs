using UnityEngine;
using UnityEngine.UI;
using Style = RewardVariantPreview.Style;

// Runs one variant's impact pass: its clock, light layers and sound.
// The caller applies the camera kick and dim, so the gallery can play several at once.
public sealed class RewardVariantImpact : MonoBehaviour
{
    Style style;
    int tier;
    Color upper, lower;
    float clock, live;
    RewardRevealGraphic back, front;
    AudioSource build, strike, weight;
    AudioClip fuse, shell, slashA, slashB;
    float loudness;
    int cues;
    bool lit, building, struck;

    public float Duration => MarathonRewardEffect.Duration + RewardVariantImpactArt.ExtraSeconds(style, tier);
    public RewardVariantImpactArt.Kick Camera => RewardVariantImpactArt.Camera(style, tier, clock, live);
    public float Now => clock;
    public float Dim => RewardVariantImpactArt.Dim(style, tier, clock);

    // Create goes under the cards; call RaiseFront once every other layer exists.
    public static RewardVariantImpact Create(RectTransform content, Vector2 slot, Style style, Color upper, Color lower, int tier, float loudness = 1, Vector2? cardSize = null)
    {
        Vector2 face = cardSize ?? RewardVariantImpactArt.MarathonCard;
        var go = new GameObject(style + " impact", typeof(RectTransform), typeof(RewardVariantImpact));
        var impact = go.GetComponent<RewardVariantImpact>();
        impact.style = style;
        impact.tier = tier;
        impact.upper = upper;
        impact.lower = lower;
        go.transform.SetParent(content, false);
        impact.back = Layer(content, slot, "Impact behind", mesh => RewardVariantImpactArt.Back(mesh, style, tier, impact.clock, impact.live, upper, lower));
        impact.back.transform.SetAsFirstSibling();
        impact.front = Layer(content, slot, "Impact over", mesh => RewardVariantImpactArt.Front(mesh, style, tier, impact.clock, impact.live, upper, lower, face));
        impact.loudness = loudness;
        impact.build = impact.Source(style == Style.RuneGate ? "GateBuild" : style == Style.Fireworks ? "NovaBuild" : null);
        impact.strike = impact.Source(style == Style.RuneGate ? "GateHit" : style == Style.Fireworks ? "NovaHit" : "SlashHit");
        impact.weight = impact.Source("Heavy");
        if (style == Style.Fireworks)
        {
            impact.fuse = Sfx("NovaFuse");
            impact.shell = Sfx("Shell");
        }
        else if (style == Style.TwinSlash)
        {
            impact.slashA = Sfx("SlashA");
            impact.slashB = Sfx("SlashB");
        }
        // Rarer hits land deeper.
        impact.strike.pitch = 1.16f - .06f * tier;
        return impact;
    }

    public void RaiseFront() => front.transform.SetAsLastSibling();

    public static RewardRevealGraphic Layer(Transform parent, Vector2 position, string title, System.Action<VertexHelper> paint)
    {
        var layer = new GameObject(title, typeof(RectTransform), typeof(RewardRevealGraphic)).GetComponent<RewardRevealGraphic>();
        layer.transform.SetParent(parent, false);
        layer.rectTransform.anchoredPosition = position;
        layer.raycastTarget = false;
        layer.paint = paint;
        return layer;
    }

    // Takes real time. The variant's own drawing should then show Now.
    public void Sample(float time)
    {
        live = time;
        clock = RewardVariantImpactArt.Clock(style, tier, time);
        back.SetVerticesDirty();
        front.SetVerticesDirty();
        Sounds(loudness * SettingsStore.LoadMaster() * SettingsStore.LoadSFX());
    }

    void Sounds(float volume)
    {
        float hit = RewardVariantImpactArt.HitSeconds(style, tier);
        if (!lit)
        {
            // Burns from the first frame until the blast cuts it off.
            lit = true;
            if (fuse) weight.PlayOneShot(fuse, volume * (.34f + .04f * tier));
        }
        if (!struck && live < hit && build.clip)
        {
            // The build always ends on the hit, so a short windup joins it partway through, faded in.
            float lead = live - (hit - build.clip.length);
            if (lead >= 0 && !building)
            {
                building = true;
                build.time = Mathf.Min(lead, build.clip.length - .01f);
                build.Play();
            }
            build.volume = volume * (.35f + .11f * tier) * Mathf.Clamp01(live / .1f);
        }
        if (!struck && live >= hit)
        {
            struck = true;
            if (build.clip) build.Stop();
            weight.Stop();
            strike.volume = volume;
            if (strike.clip) strike.PlayOneShot(strike.clip, .42f + .07f * tier);
            if (tier >= 3 && weight.clip) weight.PlayOneShot(weight.clip, volume * (tier == 4 ? .42f : .28f));
        }
        if (style == Style.Fireworks)
        {
            if (cues < RewardVariantImpactArt.Shells(tier) && Cue(cues, RewardVariantImpactArt.ShellTime(cues)) && shell)
            {
                build.pitch = 1 + .12f * (cues % 3 - 1); // the build is over, so its source is free
                build.volume = volume;
                build.PlayOneShot(shell, .45f);
            }
        }
        else if (style == Style.TwinSlash)
        {
            // Each clip rings about a tenth of a second in, right as the blade meets the card.
            build.volume = volume;
            if (Cue(0, .16f) && slashA) build.PlayOneShot(slashA, .5f + .08f * tier);
            if (Cue(1, .48f) && slashB) build.PlayOneShot(slashB, .5f + .08f * tier);
        }
    }

    bool Cue(int index, float at)
    {
        if (cues != index || clock < at) return false;
        cues++;
        return true;
    }

    public void Release()
    {
        Remove(back.gameObject);
        Remove(front.gameObject);
        // Let the tail of the last hit ring out.
        enabled = false;
        Destroy(gameObject, 1.5f);
    }

    static void Remove(GameObject target)
    {
        target.SetActive(false);
        Destroy(target);
    }

    AudioSource Source(string clip)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.ignoreListenerPause = true;
        if (AudioManager.I) source.outputAudioMixerGroup = AudioManager.I.sfxGroup;
        if (clip != null) source.clip = Sfx(clip);
        return source;
    }

    public static AudioClip Sfx(string title) => Resources.Load<AudioClip>("RewardSfx/" + title);
}
