using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A brief receipt above the closed curtain. All timing is independent of gameplay time.
public sealed class MarathonCastleSummaryUI : MonoBehaviour
{
    CanvasGroup group;
    RectTransform panel;
    MarathonSummaryEmbers embers;
    Image frame;
    TMP_FontAsset font;
    readonly List<CanvasGroup> rows = new List<CanvasGroup>();
    readonly List<TMP_Text> labels = new List<TMP_Text>();
    readonly List<TMP_Text> levelUps = new List<TMP_Text>();
    readonly List<int> celebratedLevels = new List<int>();
    readonly List<Image> portraits = new List<Image>();
    IReadOnlyList<RewardLine> shownLines;
    float presentationElapsed, rollSeconds;
    bool presenting;
    bool paused;
    public sealed class RewardLine
    {
        public string text, unitName;
        public Sprite portrait;
        public Color roleColor;
        public float beforeXp, afterXp;
        public bool IsXp => !string.IsNullOrEmpty(unitName);
        public int Level(float total) => Mathf.Min(100, 1 + Mathf.FloorToInt(total / 100f));
        public string Format(float total, bool levelUpSpace = false)
        {
            if (!IsXp) return text;
            float into = total - (Level(total) - 1) * 100;
            string space = levelUpSpace ? "<space=3.5em>" : "";
            return TetrabeastsLocalization.LocalizeFormat(
                "<color=#{0}>{1}</color>   <color=#FFFFFF>+{2:0.#}</color>    <color=#BD5CFF>XP:</color> <color=#FFFFFF><mspace=0.35em>{3:0.0}/100</mspace>   (Lv. {4}){5}</color>",
                ColorUtility.ToHtmlStringRGB(roleColor), TetrabeastsLocalization.LocalizeText(unitName), afterXp-beforeXp, into, Level(total), space);
        }
    }

    public static MarathonCastleSummaryUI Create(Canvas parent, TMP_FontAsset font)
    {
        var root = new GameObject("Marathon Castle Clear Summary", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        root.transform.SetParent(parent.transform, false);
        var rect = (RectTransform)root.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
        var canvas = root.GetComponent<Canvas>();
        canvas.overrideSorting = true; canvas.sortingOrder = 32761;
        var view = root.AddComponent<MarathonCastleSummaryUI>();
        view.font = font;
        view.group = root.GetComponent<CanvasGroup>();
        view.group.interactable = view.group.blocksRaycasts = false;
        var card = new GameObject("Summary Panel", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(root.transform, false);
        view.panel = (RectTransform)card.transform;
        view.panel.anchorMin = new Vector2(.12f, .16f); view.panel.anchorMax = new Vector2(.88f, .84f);
        view.panel.sizeDelta = Vector2.zero;
        var image = card.GetComponent<Image>();
        var assets = GameModeAssets.Load();
        if (assets) image.sprite = assets.marathonSummaryBackdrop;
        image.color = image.sprite ? Color.white : new Color(.035f, .025f, .055f, 1f);
        image.raycastTarget = false;
        view.embers = new GameObject("Castle embers", typeof(RectTransform), typeof(MarathonSummaryEmbers))
            .GetComponent<MarathonSummaryEmbers>();
        view.embers.raycastTarget = false;
        var overlay = view.embers.rectTransform;
        overlay.SetParent(view.panel, false);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.sizeDelta = Vector2.zero;
        if (assets && assets.marathonSummaryFrame) view.AddFrame(assets.marathonSummaryFrame);
        root.SetActive(false);
        return view;
    }

    // The rails sit outside the picture so its size and the text layout stay the same.
    void AddFrame(Sprite sprite)
    {
        // Sprite pixels from its edge to the opening, less a few so the lip overlaps the picture.
        Vector2 overhang = new Vector2(118, 121);
        frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        frame.transform.SetParent(panel, false);
        frame.rectTransform.anchorMin = Vector2.zero;
        frame.rectTransform.anchorMax = Vector2.one;
        frame.rectTransform.offsetMin = -overhang;
        frame.rectTransform.offsetMax = overhang;
        frame.sprite = sprite;
        frame.type = Image.Type.Sliced;
        frame.fillCenter = false;
        frame.raycastTarget = false;
    }

    public IEnumerator Show(int completedLevel, IReadOnlyList<RewardLine> lines)
    {
        paused = false;
        foreach (Transform child in panel)
            if (child != embers.transform && (!frame || child != frame.transform)) Destroy(child.gameObject);
        rows.Clear();
        labels.Clear(); levelUps.Clear();
        celebratedLevels.Clear();
        portraits.Clear();
        shownLines = lines; presentationElapsed = 0; rollSeconds = 3.2f;
        group.alpha = 1;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        var title = AddText("Title", TetrabeastsLocalization.LocalizeFormat("Level {0} - Castle Destroyed", completedLevel), .8f, .96f, 56);
        title.color = new Color(1f, .82f, .3f);
        title.alignment = TextAlignmentOptions.Center;
        title.GetComponent<TMPLabelShadow>().Sync();
        float height = .69f / Mathf.Max(1, lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            var text = AddText("Reward " + (i + 1), lines[i].Format(lines[i].beforeXp), .76f - height * (i + 1), .76f - height * i, 42);
            var row = text.transform.parent.gameObject.AddComponent<CanvasGroup>();
            row.alpha = 0;
            rows.Add(row);
            labels.Add(text);
            portraits.Add(null);
            TMP_Text badge = null;
            if (lines[i].IsXp)
            {
                badge = AddText("Level Up " + i, TetrabeastsLocalization.LocalizeText("Level Up!"), .76f - height * (i + 1), .76f - height * i, 34);
                // Share the row fade; position the badge from the rendered XP counter below.
                var badgeHolder = (RectTransform)badge.transform.parent;
                badgeHolder.SetParent(row.transform, false);
                badgeHolder.anchorMin = Vector2.zero; badgeHolder.anchorMax = new Vector2(0, 1);
                badgeHolder.pivot = new Vector2(0, .5f);
                badgeHolder.anchoredPosition = Vector2.zero; badgeHolder.sizeDelta = new Vector2(140, 0);
                badgeHolder.gameObject.SetActive(false);
                rollSeconds = Mathf.Max(rollSeconds, Mathf.Min(5f, 3.2f + .35f * (lines[i].Level(lines[i].afterXp) - lines[i].Level(lines[i].beforeXp))));
            }
            levelUps.Add(badge);
            celebratedLevels.Add(lines[i].Level(lines[i].beforeXp));
        }
        Canvas.ForceUpdateCanvases();
        for (int i = 0; i < lines.Count; i++)
        {
            if (!lines[i].IsXp) continue;
            // Fit once using the widest expected counter; changing digits must not resize the text.
            var label = labels[i];
            if (lines[i].portrait)
            {
                var portrait = new GameObject("Unit portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                portrait.transform.SetParent(rows[i].transform, false);
                portrait.sprite = lines[i].portrait;
                portrait.preserveAspect = true;
                portrait.raycastTarget = false;
                var rt = portrait.rectTransform;
                float size = Mathf.Min(78f, ((RectTransform)rows[i].transform).rect.height * .84f);
                rt.anchorMin = rt.anchorMax = new Vector2(0, .5f);
                rt.sizeDelta = Vector2.one * size;
                rt.anchoredPosition = Vector2.right * (size * .5f);
                var shadow = label.GetComponent<TMPLabelShadow>().shadow;
                label.rectTransform.offsetMin += Vector2.right * (size + 16);
                shadow.rectTransform.offsetMin += Vector2.right * (size + 16);
                portraits[i] = portrait;
            }
            label.text = lines[i].Format((lines[i].Level(lines[i].afterXp) - 1) * 100f + 99.9f, true);
            label.ForceMeshUpdate();
            float fittedSize = label.fontSize;
            label.enableAutoSizing = false; label.fontSize = fittedSize;
        }
        presenting = true;
        AdvancePresentation(0);
        while (paused || presentationElapsed < .4f + rollSeconds + 1.8f) yield return null;
    }

    public void SetPaused(bool value)
    {
        if (!gameObject.activeSelf || paused == value) return;
        paused = value;
        foreach (var effect in GetComponentsInChildren<SquadLevelUpFireworks>())
            effect.SetPaused(value);
    }

    void Update() { if (presenting) AdvancePresentation(Time.unscaledDeltaTime); }
    void OnDisable() { presenting = false; }
    void AdvancePresentation(float delta)
    {
        if (paused) return;
        presentationElapsed += delta;
        embers.Sample(presentationElapsed);
        float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((presentationElapsed - .4f) / rollSeconds));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01(presentationElapsed / .4f));
            var line = shownLines[i];
            if (line.IsXp)
            {
                float total = Mathf.Lerp(line.beforeXp, line.afterXp, progress);
                bool leveled = line.Level(total) > line.Level(line.beforeXp);
                if (leveled && celebratedLevels[i] == line.Level(line.beforeXp) && portraits[i])
                {
                    var fireworks = SquadLevelUpFireworks.Create(portraits[i]);
                    if (fireworks) fireworks.Begin();
                }
                while (celebratedLevels[i] < line.Level(total))
                {
                    celebratedLevels[i]++;
                    if (AudioManager.I && AudioManager.I.sfxLevelUp)
                        AudioManager.I.PlayUISFX(AudioManager.I.sfxLevelUp);
                }
                labels[i].text = line.Format(total, leveled);
                var badge = levelUps[i];
                if (badge && leveled)
                {
                    badge.transform.parent.gameObject.SetActive(true);
                    badge.color = Color.Lerp(new Color(1, .78f, .15f), Color.white, .5f + .5f * Mathf.Sin(presentationElapsed * Mathf.PI * 3f));
                    PositionLevelUp(labels[i], badge);
                    badge.transform.parent.localScale = Vector3.one * (1f + .08f * Mathf.Sin(presentationElapsed * Mathf.PI * 4f));
                    badge.GetComponent<TMPLabelShadow>().Sync();
                }
                labels[i].GetComponent<TMPLabelShadow>().Sync();
            }
        }
    }

    static void PositionLevelUp(TMP_Text label, TMP_Text badge)
    {
        label.ForceMeshUpdate();
        int lastDigit = label.text.LastIndexOf(')');
        for (int i = 0; i < label.textInfo.characterCount; i++)
        {
            var character = label.textInfo.characterInfo[i];
            if (character.index != lastDigit) continue;
            var holder = (RectTransform)badge.transform.parent;
            var row = (RectTransform)holder.parent;
            Vector3 position = row.InverseTransformPoint(label.transform.TransformPoint(new Vector3(character.xAdvance + 10, 0)));
            holder.anchoredPosition = new Vector2(position.x - row.rect.xMin, 0);
            badge.enableAutoSizing = false; badge.fontSize = label.fontSize * .8f;
            holder.sizeDelta = new Vector2(Mathf.Max(label.fontSize * 3.2f, badge.GetPreferredValues(badge.text).x + 8), 0);
            break;
        }
    }

    TMP_Text AddText(string name, string value, float bottom, float top, float size)
    {
        var holder = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(panel, false);
        holder.anchorMin = new Vector2(.05f, bottom); holder.anchorMax = new Vector2(.95f, top); holder.sizeDelta = Vector2.zero;
        var shadow = new GameObject("Shadow", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        shadow.transform.SetParent(holder, false);
        var obj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(holder, false);
        var text = obj.GetComponent<TextMeshProUGUI>();
        text.font = font; text.text = value; text.color = Color.white;
        text.raycastTarget = false; text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableAutoSizing = true; text.fontSizeMin = 20; text.fontSizeMax = text.fontSize = size;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.sizeDelta = Vector2.zero;
        shadow.rectTransform.anchorMin = Vector2.zero; shadow.rectTransform.anchorMax = Vector2.one;
        shadow.rectTransform.sizeDelta = Vector2.zero; shadow.rectTransform.anchoredPosition = new Vector2(3, -3);
        var link = obj.AddComponent<TMPLabelShadow>(); link.shadow = shadow; link.Sync();
        return text;
    }

    public IEnumerator FadeOut(float duration)
    {
        for (float t = 0; t < duration;)
        {
            if (paused) { yield return null; continue; }
            group.alpha = 1f - Mathf.SmoothStep(0, 1, t / duration);
            yield return null;
            if (!paused) t += Time.unscaledDeltaTime;
        }
        group.alpha = 0;
        gameObject.SetActive(false);
    }
}
