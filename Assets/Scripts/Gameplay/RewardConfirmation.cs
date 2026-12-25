using UnityEngine;
using Style = RewardVariantPreview.Style;

// Plays the confirmation of a reward choice on the live panels. The chosen card's place in the
// list picks the animation: first Rune Gate, second Fireworks, third Rarity Reveal.
// The other cards burn away. The panel owns the unscaled clock: call Sample until Duration, then Release.
public sealed class RewardConfirmation
{
    const float BurnSeconds = 1.2f;
    const float GatherSeconds = .4f;

    public struct Look
    {
        public Color buff, debuff;
        public int buffTier, debuffTier;
        public int Tier => Mathf.Max(buffTier, debuffTier);
    }

    // Parts of the panel that take the camera kick.
    struct Shaken
    {
        public RectTransform rect;
        public Vector2 position;
        public Vector3 scale;
        public Quaternion rotation;
    }

    readonly RectTransform card, field;
    readonly RectTransform[] cards;
    readonly Shaken[] shaken;
    readonly MarathonRewardEffect[] burning;
    readonly RewardRevealGraphic dimmer;

    // Rune Gate and Fireworks play in a holder of their own, so the card and its light move together.
    readonly RectTransform holder;
    readonly Vector2 slot, gather;
    readonly int sibling;
    readonly Vector3 cardScale;
    readonly RewardVariantImpact impact;
    readonly RewardVariantPreview[] layers;
    readonly MarathonRewardEffect fireworks;
    readonly Transform soundRoot;

    readonly RewardRarityReveal reveal;
    float dim;
    bool released;

    public float Duration { get; }

    /// <param name="cards">Every card on show, all centered on the same parent.</param>
    /// <param name="overlay">Full-screen parent for the Rarity Reveal. Must not be one of the shaken parts.</param>
    /// <param name="gather">Where the chosen card drifts for Rune Gate and Fireworks. Null keeps it in its slot.</param>
    public RewardConfirmation(RectTransform[] cards, Look[] looks, int chosen, RectTransform overlay, Vector2? gather, params RectTransform[] shaken)
    {
        this.cards = cards;
        card = cards[chosen];
        field = (RectTransform)card.parent;
        soundRoot = overlay;
        slot = card.anchoredPosition;
        this.gather = gather ?? slot;
        sibling = card.GetSiblingIndex();
        cardScale = card.localScale;
        this.shaken = new Shaken[shaken.Length];
        for (int i = 0; i < shaken.Length; i++)
            this.shaken[i] = new Shaken
            {
                rect = shaken[i], position = shaken[i].anchoredPosition,
                scale = shaken[i].localScale, rotation = shaken[i].localRotation
            };

        burning = new MarathonRewardEffect[cards.Length];
        for (int i = 0; i < cards.Length; i++)
            if (i != chosen)
                burning[i] = MarathonRewardEffect.Create(cards[i], false, looks[i].buff, looks[i].debuff, 0);

        var look = looks[chosen];
        int tier = look.Tier;
        if (chosen >= 2)
        {
            reveal = RewardRarityReveal.Create(card, overlay, null, look.buff, look.debuff, look.buffTier, look.debuffTier);
            Duration = Mathf.Max(BurnSeconds, reveal.Duration);
            return;
        }

        var style = chosen == 0 ? Style.RuneGate : Style.Fireworks;
        holder = new GameObject(style + " confirmation", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(field, false);
        holder.anchoredPosition = slot;
        card.SetParent(holder, false);
        card.anchoredPosition = Vector2.zero;

        // Back layers first, then the card, then everything that passes in front of it.
        var back = RewardVariantPreview.Create(card, style, RewardVariantPreview.Layer.Back, look.buff, look.debuff, tier);
        impact = RewardVariantImpact.Create(holder, Vector2.zero, style, look.buff, look.debuff, tier, 1, card.rect.size);
        RewardVariantPreview main = null;
        if (style == Style.Fireworks) fireworks = MarathonRewardEffect.Create(card, true, look.buff, look.debuff, tier);
        else main = RewardVariantPreview.Create(card, style, RewardVariantPreview.Layer.Main, look.buff, look.debuff, tier);
        var front = RewardVariantPreview.Create(card, style, RewardVariantPreview.Layer.Front, look.buff, look.debuff, tier);
        layers = main ? new[] { back, main, front } : new[] { back, front };
        impact.RaiseFront();
        // Behind every card, over the rest of the panel.
        dimmer = RewardVariantImpact.Layer(field, Vector2.zero, "Impact dim", mesh => RewardVariantImpactArt.Backdrop(mesh, dim));
        dimmer.transform.SetSiblingIndex(FirstCard());
        Duration = Mathf.Max(BurnSeconds, impact.Duration);
    }

    int FirstCard()
    {
        int first = holder.GetSiblingIndex();
        foreach (var other in cards)
            if (other != card) first = Mathf.Min(first, other.GetSiblingIndex());
        return first;
    }

    public void Sample(float time)
    {
        if (released) return;
        foreach (var effect in burning) if (effect) effect.Sample(time);
        if (reveal)
        {
            reveal.Sample(time);
            Move(reveal.Shake, 0, 0);
            return;
        }

        holder.anchoredPosition = Vector2.Lerp(slot, gather, Mathf.SmoothStep(0, 1, time / GatherSeconds));
        impact.Sample(time);
        float clock = Mathf.Min(MarathonRewardEffect.Duration, impact.Now);
        if (fireworks)
        {
            fireworks.Sample(clock);
            // The card swirls in on itself first, so the fireworks step aside until the blast.
            float size = RewardVariantImpactArt.BurstScale(impact.Now);
            if (card.gameObject.activeSelf) fireworks.transform.localScale = card.localScale *= size;
            else fireworks.transform.localScale = cardScale * size;
        }
        foreach (var layer in layers) layer.Sample(clock);
        dim = impact.Dim;
        dimmer.SetVerticesDirty();
        var kick = impact.Camera;
        Move(kick.offset, kick.zoom, kick.turn);
    }

    void Move(Vector2 offset, float zoom, float turn)
    {
        foreach (var part in shaken)
        {
            // Zoom in on the card rather than on the middle of the panel.
            Vector2 focus = holder ? (Vector2)part.rect.InverseTransformPoint(holder.position) : Vector2.zero;
            part.rect.anchoredPosition = part.position + offset - focus * zoom;
            part.rect.localScale = part.scale * (1 + zoom);
            part.rect.localRotation = part.rotation * Quaternion.Euler(0, 0, turn);
        }
    }

    // Puts the cards and panel back as they were, with every card hidden until it is dealt again.
    public void Release()
    {
        if (released) return;
        released = true;
        foreach (var item in cards) if (item) item.gameObject.SetActive(false);
        if (reveal) reveal.Release();
        if (fireworks) fireworks.Release();
        if (layers != null)
            foreach (var layer in layers) if (layer) layer.Release();
        if (impact)
        {
            // The last hit is still ringing out.
            impact.transform.SetParent(soundRoot, false);
            impact.Release();
        }
        foreach (var effect in burning) if (effect) effect.Release();
        if (dimmer) Remove(dimmer.gameObject);
        if (holder)
        {
            if (card)
            {
                card.SetParent(field, false);
                card.SetSiblingIndex(sibling);
                card.anchoredPosition = slot;
            }
            Remove(holder.gameObject);
        }
        foreach (var part in shaken)
        {
            if (!part.rect) continue;
            part.rect.anchoredPosition = part.position;
            part.rect.localScale = part.scale;
            part.rect.localRotation = part.rotation;
        }
    }

    static void Remove(GameObject target)
    {
        // Destroyed at the end of the frame, so keep it from offsetting the cards' order until then.
        target.transform.SetAsLastSibling();
        target.SetActive(false);
        Object.Destroy(target);
    }
}
