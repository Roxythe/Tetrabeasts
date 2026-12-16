using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Shared by authored panels and the runtime playlist/stats builders.
public static class MenuScrollbar
{
    static Sprite rail, thumb, up, down, grip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= StyleScene;
        SceneManager.sceneLoaded += StyleScene;
    }

    static void StyleScene(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var view in root.GetComponentsInChildren<ScrollRect>(true))
                Apply(view);
    }

    public static void Apply(ScrollRect view)
    {
        var bar = view.verticalScrollbar;
        if (!bar || !bar.handleRect || bar.GetComponentInChildren<MenuScrollArrow>(true) ||
            view.GetComponentInParent<TMPro.TMP_Dropdown>(true) || view.GetComponentInParent<Dropdown>(true))
            return;

        var track = bar.GetComponent<Image>();
        var handle = bar.handleRect;
        var face = handle.GetComponent<Image>();
        if (!track || !face) return;

        EnsureSprites();
        var rect = track.rectTransform;
        // The playlist reserves 22 units but has a narrow, directly parented handle.
        if (handle.parent == rect)
        {
            bar.handleRect = null;
            var container = new GameObject("Sliding Area", typeof(RectTransform)).GetComponent<RectTransform>();
            container.gameObject.layer = rect.gameObject.layer;
            container.SetParent(rect, false);
            handle.SetParent(container, false);
            bar.handleRect = handle;
        }
        if (rect.rect.width < 18 && rect.rect.width > 0)
        {
            float right = rect.offsetMax.x;
            rect.offsetMin = new Vector2(right - 18, rect.offsetMin.y);
        }
        float cap = Mathf.Clamp(rect.rect.width, 18, 24);
        var area = (RectTransform)handle.parent;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(1, cap);
        area.offsetMax = -area.offsetMin;
        handle.sizeDelta = Vector2.zero;
        handle.anchoredPosition = Vector2.zero;

        Skin(track, rail);
        Skin(face, thumb);
        bar.targetGraphic = face;
        bar.transition = Selectable.Transition.ColorTint;
        var colors = ColorBlock.defaultColorBlock;
        colors.normalColor = new Color(.93f, .86f, .77f);
        colors.pressedColor = new Color(.82f, .65f, .5f);
        colors.highlightedColor = Color.white;
        bar.colors = colors;

        var ridges = Child(handle, "Grip", grip);
        ridges.raycastTarget = false;
        ridges.rectTransform.anchorMin = new Vector2(.2f, .32f);
        ridges.rectTransform.anchorMax = new Vector2(.8f, .68f);
        ridges.rectTransform.sizeDelta = Vector2.zero;
        ridges.preserveAspect = true;
        AddArrow(view, rect, cap, true);
        AddArrow(view, rect, cap, false);
    }

    static void Skin(Image image, Sprite art)
    {
        image.overrideSprite = null;
        image.sprite = art;
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        image.color = Color.white;
        image.raycastTarget = true;
    }

    static Image Child(RectTransform parent, string name, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.gameObject.layer = parent.gameObject.layer;
        image.rectTransform.SetParent(parent, false);
        image.sprite = sprite;
        return image;
    }

    static void AddArrow(ScrollRect view, RectTransform parent, float height, bool top)
    {
        var image = Child(parent, top ? "Scroll up" : "Scroll down", top ? up : down);
        var rt = image.rectTransform;
        float y = top ? 1 : 0;
        rt.anchorMin = new Vector2(0, y);
        rt.anchorMax = new Vector2(1, y);
        rt.pivot = new Vector2(.5f, y);
        rt.sizeDelta = new Vector2(0, height);
        image.gameObject.AddComponent<MenuScrollArrow>().Configure(view, image, top ? 1 : -1);
    }

    // Point-filtered pixel tiles. Only the plain middle of each bevel stretches.
    static void EnsureSprites()
    {
        if (rail && thumb && up && down && grip) return;
        rail = Tile(4, "111111111", "154444431", "142111231", "142222231",
            "142222231", "142222231", "143333331", "133333331", "111111111");
        thumb = Tile(5, ".111111111.", "16788888761", "17877777651",
            "16544444541", "15766666531", "15766666531", "15766666531",
            "15444444431", "16777777641", "14555555431", ".111111111.");
        grip = Tile(0, "4444444", "8888888", ".......", "4444444", "8888888",
            ".......", "4444444", "8888888");
        up = Tile(0, ".1111111111.", "168888888861", "187777777751", "177771177651",
            "177711117651", "177111111651", "171111111151", "176666666651",
            "166666666651", "155555555541", "144444444431", ".1111111111.");
        down = Tile(0, ".1111111111.", "168888888861", "187777777751", "177777777651",
            "171111111151", "177111111651", "177711117651", "176661166651",
            "166666666651", "155555555541", "144444444431", ".1111111111.");
    }

    static readonly Color32[] Palette = {
        new(0,0,0,0), new(26,14,20,255), new(49,29,28,255), new(77,42,29,255),
        new(119,63,31,255), new(178,101,37,255), new(225,149,48,255),
        new(255,195,61,255), new(255,233,145,255)
    };

    static Sprite Tile(int border, params string[] rows)
    {
        int w = rows[0].Length, h = rows.Length;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                pixels[y * w + x] = Palette[c == '.' ? 0 : c - '0'];
            }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, w, h), Vector2.one * .5f,
            100, 0, SpriteMeshType.FullRect, Vector4.one * border);
    }
}
