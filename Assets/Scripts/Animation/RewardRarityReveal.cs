using UnityEngine;

// Plays the confirmation of a chosen reward card, scaled by rarity.
// The caller owns the unscaled clock: call Sample each frame, then Release.
// The live reward panels play it for the third option, through RewardConfirmation.
public sealed class RewardRarityReveal : MonoBehaviour
{
    int tier;
    RewardRevealArt.Style style;
    RectTransform root, card, panel;
    Transform cardParent;
    int cardSibling;
    Vector2 cardPosition, panelPosition, start;
    Vector3 cardScale, baseScale;
    CanvasGroup group;
    RewardRevealGraphic back, front;
    Color main, upper, lower;
    float hitTime;
    AudioSource chimes, impact, music;
    AudioClip chime, build, pop, land, heavy, fanfare;
    int chimesPlayed;
    bool started, landed, released, inPlace;

    public float Duration => style.Total;
    public Vector2 Shake => RewardRevealArt.Shake(tier, hitTime);

    /// <param name="host">Full-size panel root; the reveal is drawn on top of it.</param>
    /// <param name="shaken">Content behind the reveal that takes the screen shake. Null if the caller applies Shake itself.</param>
    /// <param name="inPlace">Keep the card in its slot and the panel lit, to play beside other cards.</param>
    public static RewardRarityReveal Create(RectTransform card, RectTransform host, RectTransform shaken, Color buff, Color debuff, int buffTier, int debuffTier, bool inPlace = false)
    {
        var go = new GameObject("Rarity reveal", typeof(RectTransform), typeof(RewardRarityReveal));
        var reveal = go.GetComponent<RewardRarityReveal>();
        reveal.inPlace = inPlace;
        reveal.Begin(card, host, shaken, buff, debuff, buffTier, debuffTier);
        return reveal;
    }

    void Begin(RectTransform target, RectTransform host, RectTransform shaken, Color buff, Color debuff, int buffTier, int debuffTier)
    {
        tier = Mathf.Clamp(Mathf.Max(buffTier, debuffTier), 0, 4);
        style = RewardRevealArt.For(tier);
        main = buffTier >= debuffTier ? buff : debuff;
        upper = buff;
        lower = debuff;

        root = (RectTransform)transform;
        root.SetParent(host, false);
        Stretch(root);
        root.SetAsLastSibling();

        card = target;
        cardParent = card.parent;
        cardSibling = card.GetSiblingIndex();
        cardPosition = card.anchoredPosition;
        cardScale = card.localScale;
        panel = shaken;
        if (panel) panelPosition = panel.anchoredPosition;

        back = Layer("Behind card", mesh => RewardRevealArt.Back(mesh, tier, hitTime, root.rect, CardRect(), main, upper, lower, !inPlace));
        // The card sits between the two layers, clear of the dimmed panel.
        card.SetParent(root, true);
        start = card.anchoredPosition;
        baseScale = card.localScale;
        front = Layer("Over card", mesh => RewardRevealArt.Front(mesh, tier, hitTime, root.rect, CardRect(), main, upper, lower, !inPlace));
        group = card.GetComponent<CanvasGroup>();

        var assets = GameModeAssets.Load();
        chimes = Source();
        impact = Source();
        music = Source(); // separate, so the impact's pitch does not bend the fanfare
        if (assets)
        {
            pop = assets.squadFireworkSfx;
            if (tier == 4) fanfare = assets.commanderLevelUpSfx;
        }
        land = RewardVariantImpact.Sfx("RevealHit");
        // These two windups are too short for separate notes, so each has one clip that flows through the hit.
        // Its length is tied to the style's windup.
        if (tier == 1 || tier == 2) build = RewardVariantImpact.Sfx(tier == 1 ? "RevealBuildUncommon" : "RevealBuildRare");
        if (tier >= 3) heavy = RewardVariantImpact.Sfx("Heavy");
        chime = Chime();
        Sample(0);
    }

    public void Sample(float time)
    {
        if (released || !card) return;
        hitTime = RewardRevealArt.HitTime(style, time);
        var pose = RewardRevealArt.CardPose(tier, hitTime, start, inPlace ? start : Vector2.zero);
        Vector2 shake = Shake;
        card.anchoredPosition = pose.position + shake * .35f;
        card.localScale = new Vector3(baseScale.x * pose.scale.x, baseScale.y * pose.scale.y, baseScale.z);
        if (group) group.alpha = pose.alpha;
        if (panel) panel.anchoredPosition = panelPosition + shake;
        back.SetVerticesDirty();
        front.SetVerticesDirty();
        Sounds(time);
    }

    // Puts the card and panel back exactly as they were. Call before hiding the panel.
    public void Release()
    {
        if (released) return;
        released = true;
        if (panel) panel.anchoredPosition = panelPosition;
        if (card)
        {
            card.SetParent(cardParent, false);
            card.SetSiblingIndex(cardSibling);
            card.anchoredPosition = cardPosition;
            card.localScale = cardScale;
            if (group) group.alpha = 1;
        }
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void OnDestroy() { if (chime) Destroy(chime); }

    // Notes climb through the windup, one more per step of rarity.
    void Sounds(float time)
    {
        float volume = SettingsStore.LoadMaster() * SettingsStore.LoadSFX() * (inPlace ? .6f : 1); // quieter beside other cards
        int notes = tier == 0 || build ? 0 : 1 + 2 * tier;
        float climb = style.windup * (tier == 4 ? .74f : .88f); // Legendary holds its breath before the hit.
        if (build && !started)
        {
            started = true;
            chimes.volume = volume;
            chimes.PlayOneShot(build, .42f);
        }
        while (chimesPlayed < notes && time >= climb * chimesPlayed / notes)
        {
            chimes.pitch = Mathf.Pow(2, Scale[chimesPlayed] / 12f);
            chimes.volume = volume * Mathf.Lerp(.16f, .34f, (chimesPlayed + 1f) / notes);
            chimes.clip = chime;
            chimes.Play();
            chimesPlayed++;
        }
        if (landed || time < style.windup) return;
        landed = true;
        if (land)
        {
            impact.volume = volume;
            impact.PlayOneShot(land, .42f + .07f * tier); // at its own pitch, in key with the chimes
            if (heavy) impact.PlayOneShot(heavy, tier == 4 ? .42f : .28f);
        }
        else if (pop)
        {
            impact.pitch = 1.3f - .13f * tier;
            impact.volume = volume;
            impact.PlayOneShot(pop, .3f + .09f * tier);
        }
        if (fanfare) music.PlayOneShot(fanfare, volume * .5f);
    }

    // Major pentatonic, in semitones.
    static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19 };

    static AudioClip Chime()
    {
        const int rate = 44100, length = rate / 4;
        var data = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;
            float envelope = Mathf.Min(1, t * 400) * Mathf.Exp(-16 * t) * Mathf.Clamp01((.25f - t) * 40);
            data[i] = envelope * (.6f * Mathf.Sin(2 * Mathf.PI * 523.25f * t) + .3f * Mathf.Sin(2 * Mathf.PI * 1046.5f * t));
        }
        var clip = AudioClip.Create("Reveal chime", length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioSource Source()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.ignoreListenerPause = true;
        if (AudioManager.I) source.outputAudioMixerGroup = AudioManager.I.sfxGroup;
        return source;
    }

    Rect CardRect()
    {
        Vector2 size = Vector2.Scale(card.rect.size, card.localScale);
        return new Rect(card.anchoredPosition - size * .5f, size);
    }

    RewardRevealGraphic Layer(string title, System.Action<UnityEngine.UI.VertexHelper> paint)
    {
        var layer = new GameObject(title, typeof(RectTransform), typeof(RewardRevealGraphic)).GetComponent<RewardRevealGraphic>();
        layer.rectTransform.SetParent(root, false);
        Stretch(layer.rectTransform);
        layer.raycastTarget = false;
        layer.paint = paint;
        return layer;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
