// Figma "Toggle" (states Off, Off Hover, On, On Hover), one sprite per state,
// with the library's hover / press scale. Clicking flips it.
// Look only (task #188): nothing reads the value yet.

using UnityEngine;

public class SettingsToggle : SettingsControlLook
{
    [SerializeField] private bool isOn = true;

    [SerializeField] private Sprite offSprite;
    [SerializeField] private Sprite offHoverSprite;
    [SerializeField] private Sprite onSprite;
    [SerializeField] private Sprite onHoverSprite;

    public bool IsOn => isOn;

    protected override void Clicked() => isOn = !isOn;

    protected override void ApplyState()
    {
        if (fill != null)
            fill.sprite = isOn ? (Hovered ? onHoverSprite : onSprite) : (Hovered ? offHoverSprite : offSprite);
    }

    // The sprites carry the colours.
    protected override void GetColors(out Color fillColor, out Color borderColor)
    {
        fillColor = Color.white;
        borderColor = Color.clear;
    }
}
