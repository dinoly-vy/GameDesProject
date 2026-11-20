using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Button hover (or keyboard selection): grows a little and fades in a glow over a fraction of a second.
public class HoverGrow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{

    // Soft highlight behind the button
    [SerializeField] private Graphic glow;

    // Look only, fixed in code: how much bigger it gets, seconds to grow, and the glow's strength when selected
    private const float hoverScale = 1.08f, duration = 0.12f, glowAlpha = 0.75f;

    private bool hovered, selected;
    private float t;

    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;

    private void OnDisable()
    {
        hovered = selected = false;
        t = 0f;
        Apply();
    }

    private void Update()
    {
        t = Mathf.MoveTowards(t, hovered || selected ? 1f : 0f, Time.unscaledDeltaTime / duration);
        Apply();
    }

    private void Apply()
    {
        float k = Mathf.SmoothStep(0f, 1f, t);
        transform.localScale = Vector3.one * Mathf.Lerp(1f, hoverScale, k);
        if (glow != null)
        {
            var c = glow.color;
            c.a = glowAlpha * k;
            glow.color = c;
        }
    }
}
