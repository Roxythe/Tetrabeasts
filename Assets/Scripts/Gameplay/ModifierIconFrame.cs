using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class ModifierIconFrame : MaskableGraphic
{
    RawImage backdrop;

    public static void Attach(Image icon, LevelModifierKind kind, Texture2D scenery, Texture2D sceneBackdrops, Texture2D pantry)
    {
        if (!icon) return;
        var frame = icon.GetComponentInChildren<ModifierIconFrame>(true);
        if (!icon.sprite)
        {
            if (frame)
            {
                frame.enabled = false;
                frame.backdrop.enabled = false;
            }
            return;
        }

        icon.preserveAspect = true;
        var slot = icon.rectTransform;
        if (!frame)
        {
            frame = new GameObject("Pixel timber frame", typeof(RectTransform), typeof(ModifierIconFrame))
                .GetComponent<ModifierIconFrame>();
            frame.gameObject.layer = icon.gameObject.layer;
            frame.raycastTarget = false;
            frame.rectTransform.SetParent(slot, false);
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = frame.rectTransform.offsetMax = Vector2.zero;

            // Keep the source Image in place for the reel and detail panel bindings.
            var bg = new GameObject("Modifier backdrop", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            frame.backdrop = bg;
            bg.gameObject.layer = icon.gameObject.layer;
            bg.raycastTarget = false;
            bg.color = new Color(.66f, .65f, .7f);
            var rt = bg.rectTransform;
            rt.SetParent(slot.parent, false);
            rt.SetSiblingIndex(slot.GetSiblingIndex());
            rt.anchorMin = slot.anchorMin;
            rt.anchorMax = slot.anchorMax;
            rt.pivot = slot.pivot;
            rt.anchoredPosition = slot.anchoredPosition;
            rt.sizeDelta = slot.sizeDelta;
            rt.localScale = slot.localScale;
        }

        frame.enabled = true;
        if (kind == LevelModifierKind.LowRations && pantry)
        {
            frame.backdrop.texture = pantry;
            frame.backdrop.uvRect = new Rect(0, 0, 1, 1);
            frame.backdrop.enabled = true;
            return;
        }
        // The six custom scenes are ordered left to right from the top row.
        int cell = kind switch
        {
            LevelModifierKind.ComboGated => 0,
            LevelModifierKind.SoulLink => 1,
            LevelModifierKind.PiercingShot => 2,
            LevelModifierKind.AutoShift => 3,
            LevelModifierKind.VolcanicEruption => 4,
            LevelModifierKind.StormyWeather => 5,
            _ => -1
        };
        bool custom = sceneBackdrops && cell >= 0;
        if (custom) scenery = sceneBackdrops;
        else cell = (int)kind - 1;
        frame.backdrop.texture = scenery;
        frame.backdrop.enabled = scenery && kind != LevelModifierKind.None;
        if (frame.backdrop.enabled)
        {
            int columns = custom ? 3 : 5, rows = custom ? 2 : 6;
            float dx = 3f / scenery.width, dy = 3f / scenery.height;
            frame.backdrop.uvRect = new Rect((cell % columns) / (float)columns + dx,
                1f - (cell / columns + 1) / (float)rows + dy,
                1f / columns - 2 * dx, 1f / rows - 2 * dy);
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        int p = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(r.width, r.height) / 145f));
        Color32 ink = new(35, 19, 23, 255), shadow = new(65, 31, 23, 255);
        Color32 oak = new(130, 65, 35, 255), light = new(196, 114, 55, 255);
        Color32 iron = new(65, 57, 62, 255), steel = new(123, 112, 106, 255);
        Color32 glint = new(207, 182, 145, 255);

        // Use whole pixels for both the large parchment illustration and the small reels.
        void Rail(int inset, int thickness, Color topLeft, Color bottomRight)
        {
            float d = inset * p, t = thickness * p;
            PixelRect.Draw(mesh, r.xMin + d, r.yMin + d, r.width - 2*d, t, bottomRight);
            PixelRect.Draw(mesh, r.xMax - d - t, r.yMin + d, t, r.height - 2*d, bottomRight);
            PixelRect.Draw(mesh, r.xMin + d, r.yMax - d - t, r.width - 2*d, t, topLeft);
            PixelRect.Draw(mesh, r.xMin + d, r.yMin + d, t, r.height - 2*d, topLeft);
        }
        Rail(0, 6, ink, ink);
        Rail(1, 4, oak, shadow);
        Rail(1, 1, light, oak);
        Rail(4, 1, shadow, light);
        Rail(6, 2, new Color32(18, 8, 14, 110), new Color32(18, 8, 14, 65));

        // Mirrored, stepped iron straps with warm brass rivets.
        for (int i = 0; i < 4; i++)
        {
            void Block(int x, int y, int w, int h, Color tint)
            {
                float left = (i & 1) == 0 ? r.xMin + x*p : r.xMax - (x+w)*p;
                float top = i < 2 ? r.yMax - y*p : r.yMin + (y+h)*p;
                PixelRect.Draw(mesh, left, top - h*p, w*p, h*p, tint);
            }
            Block(0, 0, 15, 7, ink);
            Block(0, 0, 7, 15, ink);
            Block(6, 6, 4, 4, ink);
            Block(1, 1, 13, 5, iron);
            Block(1, 1, 5, 13, iron);
            Block(5, 5, 4, 4, iron);
            Block(1, 1, 12, 1, steel);
            Block(1, 1, 1, 12, steel);
            Block(2, 2, 6, 6, steel);
            Block(3, 3, 4, 4, ink);
            Block(4, 4, 2, 2, light);
            Block(4, 4, 1, 1, new Color32(255, 222, 143, 255));
            Block(10, 3, 2, 1, glint);
            Block(3, 10, 1, 2, glint);
        }
    }
}

internal static class PixelRect
{
    public static void Draw(VertexHelper mesh, float x, float y, float width, float height, Color tint)
    {
        int n = mesh.currentVertCount;
        x = Mathf.Round(x);
        y = Mathf.Round(y);
        float right = x + Mathf.Round(width), top = y + Mathf.Round(height);
        mesh.AddVert(new Vector2(x, y), tint, Vector2.zero);
        mesh.AddVert(new Vector2(x, top), tint, Vector2.zero);
        mesh.AddVert(new Vector2(right, top), tint, Vector2.zero);
        mesh.AddVert(new Vector2(right, y), tint, Vector2.zero);
        mesh.AddTriangle(n, n+1, n+2);
        mesh.AddTriangle(n, n+2, n+3);
    }
}
