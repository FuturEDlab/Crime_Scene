// One choice in a Settings option row (Day / Night, Teleportation /
// Continuous Movement): Figma "Settings Option Pill", states Default, Hover,
// Selected and Selected Hover, plus the library's Pressed rule.
//
// Clicking selects this pill and deselects the other pills under the same
// parent. Look only (task #188): nothing reads the selection yet.

using TMPro;
using UnityEngine;

public class SettingsOptionPill : SettingsControlLook
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private bool selected;

    [Header("Not selected")]
    [SerializeField] private Color defaultFill;
    [SerializeField] private Color defaultBorder;
    [SerializeField] private Color hoverFill;
    [SerializeField] private Color hoverBorder;
    [SerializeField] private Color pressedFill;
    [SerializeField] private Color pressedBorder;
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private Color labelColor;

    [Header("Selected")]
    [SerializeField] private Color selectedFill;
    [SerializeField] private Color selectedBorder;
    [SerializeField] private Color selectedHoverFill;
    [SerializeField] private Color selectedHoverBorder;
    [SerializeField] private Color selectedPressedFill;
    [SerializeField] private Color selectedPressedBorder;
    [SerializeField] private TMP_FontAsset selectedLabelFont;
    [SerializeField] private Color selectedLabelColor = Color.white;

    public bool Selected => selected;

    public void SetSelected(bool value)
    {
        if (selected == value)
            return;
        selected = value;
        Refresh();
    }

    protected override void Clicked()
    {
        foreach (Transform sibling in transform.parent)
            if (sibling.TryGetComponent(out SettingsOptionPill pill))
                pill.SetSelected(pill == this);
    }

    protected override void ApplyState()
    {
        if (label == null)
            return;
        TMP_FontAsset font = selected ? selectedLabelFont : labelFont;
        if (font != null)
            label.font = font;
        label.color = selected ? selectedLabelColor : labelColor;
    }

    protected override void GetColors(out Color fillColor, out Color borderColor)
    {
        if (selected)
        {
            fillColor = Pressed ? selectedPressedFill : Hovered ? selectedHoverFill : selectedFill;
            borderColor = Pressed ? selectedPressedBorder : Hovered ? selectedHoverBorder : selectedBorder;
        }
        else
        {
            fillColor = Pressed ? pressedFill : Hovered ? hoverFill : defaultFill;
            borderColor = Pressed ? pressedBorder : Hovered ? hoverBorder : defaultBorder;
        }
    }
}
