// Figma "Slider" (Narration Volume): states Default, Hover and Dragging.
//   Hover     value fill #0F4ABF, 35% white ring inside the knob
//   Dragging  knob grows to 114px with a 55% white ring; the value follows
//             the pointer along the 810x100 bar
// The bar is laid out in Figma pixels: the knob centre runs from 50 to 760,
// the blue Value ends (square) at the knob centre, the grey Background runs
// from there to the rounded right end.
//
// Look only (task #188): nothing reads the value yet.

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SettingsSlider : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    IPointerClickHandler, // the BNG pointer only sends down/up to click handlers
    IBeginDragHandler, IDragHandler
{
    private const float BarWidth = 810f;
    private const float BarHeight = 100f;
    private const float KnobSize = 100f;
    private const float DraggingKnobSize = 114f;
    private const float MinCenter = KnobSize / 2f;
    private const float MaxCenter = BarWidth - KnobSize / 2f;

    [Range(0f, 1f)]
    [SerializeField] private float value = 0.4577f; // knob centre at 375, as in Figma

    [Header("Parts")]
    [SerializeField] private RectTransform bar;        // 810x100, top-left pivot
    [SerializeField] private Image valueFill;          // rounded left end
    [SerializeField] private Image valueEnd;           // square right end (sibling drawn over Value)
    [SerializeField] private RectTransform background; // rounded right end
    [SerializeField] private RectTransform handle;     // centre pivot
    [SerializeField] private Image ring;

    [Header("Colours")]
    [SerializeField] private Color valueColor = new Color32(0x00, 0x32, 0xA0, 0xFF);
    [SerializeField] private Color valueHoverColor = new Color32(0x0F, 0x4A, 0xBF, 0xFF);
    [SerializeField] private Color ringHoverColor;
    [SerializeField] private Color ringDraggingColor;

    private bool hovered;
    private bool dragging;

    public float Value => value;

    private void OnEnable()
    {
        hovered = false;
        dragging = false;
        Layout();
        ApplyState();
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; ApplyState(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; ApplyState(); }

    public void OnPointerDown(PointerEventData eventData)
    {
        dragging = true;
        MoveTo(eventData);
        ApplyState();
    }

    public void OnPointerUp(PointerEventData eventData) { dragging = false; ApplyState(); }
    public void OnPointerClick(PointerEventData eventData) { }
    public void OnBeginDrag(PointerEventData eventData) { }
    public void OnDrag(PointerEventData eventData) { if (dragging) MoveTo(eventData); }

    private void MoveTo(PointerEventData eventData)
    {
        RaycastResult hit = eventData.pointerCurrentRaycast;
        if (hit.gameObject == null || bar == null)
            return; // pointer is off the canvas: keep the last value

        float x = bar.InverseTransformPoint(hit.worldPosition).x; // from the bar's left edge
        value = Mathf.InverseLerp(MinCenter, MaxCenter, x);
        Layout();
    }

    private void Layout()
    {
        float center = Mathf.Lerp(MinCenter, MaxCenter, value);

        // Value: rounded pill from 0, at least a knob wide so its round end
        // stays under the knob, plus a square end up to the knob centre.
        Place(valueFill.rectTransform, 0f, Mathf.Max(center, KnobSize));
        float endX = Mathf.Max(center - KnobSize / 2f, KnobSize / 2f);
        Place(valueEnd.rectTransform, endX, Mathf.Max(center - endX, 0f));
        valueEnd.enabled = center > endX;

        // Background: its rounded left end hides under the Value's square end.
        float backgroundX = Mathf.Max(center - KnobSize / 2f, 0f);
        Place(background, backgroundX, BarWidth - backgroundX);

        handle.anchoredPosition = new Vector2(center, -BarHeight / 2f);
    }

    // Bar children use top-left anchors and pivots, in Figma pixels.
    private static void Place(RectTransform rect, float x, float width)
    {
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
    }

    private void ApplyState()
    {
        Color fillColor = hovered || dragging ? valueHoverColor : valueColor;
        valueFill.color = fillColor;
        valueEnd.color = fillColor;

        // Scaled, not resized: the knob's sliced circle sprites keep their
        // 50px corners, so a 114px rect would no longer be round.
        float size = dragging ? DraggingKnobSize : KnobSize;
        handle.localScale = Vector3.one * (size / KnobSize);

        if (ring != null)
        {
            ring.enabled = hovered || dragging;
            ring.color = dragging ? ringDraggingColor : ringHoverColor;
        }
    }
}
