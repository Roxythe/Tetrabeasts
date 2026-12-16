using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MenuScrollArrow : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IPointerEnterHandler, IPointerExitHandler, IDragHandler
{
    ScrollRect view;
    Image face;
    int direction;
    bool held, hovered;
    float repeatAt;

    public void Configure(ScrollRect owner, Image image, int sign)
    {
        view = owner;
        face = image;
        direction = sign;
        Tint();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        held = true;
        repeatAt = Time.unscaledTime + .31f;
        Tint();
        Move(.14f);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        held = false;
        Tint();
    }

    // Keep drag events on the arrow so the track cannot start paging.
    public void OnDrag(PointerEventData e) { }
    public void OnPointerEnter(PointerEventData e) { hovered = true; Tint(); }
    public void OnPointerExit(PointerEventData e) { hovered = false; Tint(); }
    void OnDisable() { held = hovered = false; Tint(); }

    void Tint()
    {
        if (face) face.color = hovered ? (held ? new Color(.8f,.65f,.5f) : Color.white)
            : new Color(.93f,.86f,.77f);
    }

    void Update()
    {
        if (held && hovered && Time.unscaledTime >= repeatAt)
            Move(1.35f * Time.unscaledDeltaTime);
    }

    void Move(float pages)
    {
        if (!view || !view.isActiveAndEnabled || !view.vertical || !view.content ||
            !view.verticalScrollbar || !view.verticalScrollbar.IsInteractable()) return;
        var viewport = view.viewport ? view.viewport : (RectTransform)view.transform;
        float height = viewport.rect.height;
        float range = view.content.rect.height - height;
        if (range <= .01f) return;
        view.StopMovement();
        view.verticalNormalizedPosition = Mathf.Clamp01(view.verticalNormalizedPosition +
            direction * pages * height / range);
    }
}
