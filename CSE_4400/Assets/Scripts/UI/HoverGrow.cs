using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Button hover (or keyboard selection): grows a little and fades in a glow over a fraction of a second.
public class HoverGrow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private float hoverScale = 1.08f;

    // Seconds to go fully in or out
    [SerializeField] private float duration = 0.12f;

    // Soft highlight behind the button
    [SerializeField] private Graphic glow;
    [SerializeField] private float glowAlpha = 0.75f;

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
