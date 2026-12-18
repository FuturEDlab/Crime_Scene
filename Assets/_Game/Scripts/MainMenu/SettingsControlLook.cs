// Shared hover / press look for the Settings panel controls, from the Figma
// "Menu & Settings - Component Library":
//   Hover    ray-pointer hover: lighter fill, brighter outline, +2% scale
//   Pressed  trigger held: darker fill, 98% scale
// Transitions take ~120ms with ease-out. Subclasses pick the colours for the
// current state and react to clicks.
//
// Look only (task #188): no control changes a setting yet.

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public abstract class SettingsControlLook : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    IPointerClickHandler // the BNG pointer only sends down/up to click handlers
{
    [SerializeField] protected Image fill;
    [SerializeField] protected Image border;

    [Header("Scale")]
    [SerializeField] private float hoverScale = 1.02f;
    [SerializeField] private float pressedScale = 0.98f;
    [SerializeField] private float transitionTime = 0.12f;

    protected bool Hovered { get; private set; }
    protected bool Pressed { get; private set; }

    private Color fromFill, toFill, fromBorder, toBorder;
    private float fromScale, toScale = 1f;
    private float elapsed;

    // Pointer exit/up never arrive while the panel is hidden, so start clean
    // every time it is shown again.
    protected virtual void OnEnable()
    {
        Hovered = false;
        Pressed = false;
        Refresh(snap: true);
    }

    public void OnPointerEnter(PointerEventData eventData) { Hovered = true; Refresh(); }
    public void OnPointerExit(PointerEventData eventData) { Hovered = false; Refresh(); }
    public void OnPointerDown(PointerEventData eventData) { Pressed = true; Refresh(); }
    public void OnPointerUp(PointerEventData eventData) { Pressed = false; Refresh(); }

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked();
        Refresh();
    }

    protected virtual void Clicked() { }

    // Fill and outline colours for the current state (Hovered, Pressed, ...).
    protected abstract void GetColors(out Color fillColor, out Color borderColor);

    // Instant changes for the current state (label font, sprite, ...).
    protected virtual void ApplyState() { }

    protected void Refresh(bool snap = false)
    {
        ApplyState();
        GetColors(out Color targetFill, out Color targetBorder);

        fromFill = fill != null ? fill.color : targetFill;
        fromBorder = border != null ? border.color : targetBorder;
        fromScale = transform.localScale.x;
        toFill = targetFill;
        toBorder = targetBorder;
        toScale = Pressed ? pressedScale : Hovered ? hoverScale : 1f;
        elapsed = snap ? transitionTime : 0f;
        Apply(snap ? 1f : 0f);
    }

    private void Update()
    {
        if (elapsed >= transitionTime)
            return;

        elapsed += Time.unscaledDeltaTime;
        float t = transitionTime > 0f ? Mathf.Clamp01(elapsed / transitionTime) : 1f;
        Apply(1f - (1f - t) * (1f - t)); // ease-out
    }

    private void Apply(float t)
    {
        if (fill != null)
            fill.color = Color.Lerp(fromFill, toFill, t);
        if (border != null)
            border.color = Color.Lerp(fromBorder, toBorder, t);
        transform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
    }
}
