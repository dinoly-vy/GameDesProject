using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The list on the left while the knight sits at a rest spot (Rest, Save, Exit to Game), built like the pause menu:
// a highlight slides to the selected entry (mouse hover, W/S or the arrow keys); Enter or a click picks it; Esc leaves.
// The game keeps running behind it. A RestSpot opens it with Show() and waits until the player leaves.
public class RestMenu : MonoBehaviour
{
    // True while the menu is open and for one frame after it closes, so the pause menu doesn't open on the same Esc
    public static bool BlocksPause { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearBlock() => BlocksPause = false;

    // Whole menu (shade + entries), faded in together
    [SerializeField] private CanvasGroup group;

    // The entries slide in from the left a little as the menu appears
    [SerializeField] private RectTransform list;

    [SerializeField] private Button restButton;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button exitButton;

    // One line under the list that says what the last choice did ("Rested", "Progress saved")
    [SerializeField] private TMP_Text status;

    // Bracket + glow that sits behind the selected entry
    [SerializeField] private RectTransform highlight;

    // Look only, fixed in code: fade in/out times, how far the list slides in, highlight speed, label colours,
    // and how long the status line stays before fading
    private const float fadeInTime = 0.45f, fadeOutTime = 0.25f, slideDistance = 40f, highlightSpeed = 22f;
    private const float statusHoldTime = 2.2f, statusFadeTime = 0.6f;
    private static readonly Color selectedText = Color.white, idleText = new Color(1f, 1f, 1f, 0.7f);

    private Button[] buttons;
    private Button selected;
    private bool open, leaving;
    private Vector2 listHome;
    private float statusTimer;
    private Func<string> onRest, onSave;

    public bool IsShowing => open;

    private void Awake()
    {
        buttons = new[] { restButton, saveButton, exitButton };
        selected = restButton;
        listHome = list.anchoredPosition;

        restButton.onClick.AddListener(() => ShowStatus(onRest?.Invoke()));
        saveButton.onClick.AddListener(() => ShowStatus(onSave?.Invoke()));
        exitButton.onClick.AddListener(Leave);
        Wire();

        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
        if (status != null) status.alpha = 0f;
    }

    // Up/down moves through the entries (wrapping round), and the mouse selects whatever it passes over
    private void Wire()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length],
            };

            var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            hover.callback.AddListener(_ => Select(button));
            button.gameObject.AddComponent<EventTrigger>().triggers.Add(hover);
        }
    }

    // Open the menu and wait until the player picks Exit to Game (or presses Esc). Each callback returns the status line
    public IEnumerator Show(Func<string> rest, Func<string> save)
    {
        onRest = rest;
        onSave = save;
        open = true;
        leaving = false;
        BlocksPause = true;
        statusTimer = 0f;
        if (status != null) status.alpha = 0f;
        group.interactable = group.blocksRaycasts = true;
        Select(restButton);
        highlight.position = restButton.transform.position;

        // Fade and slide in
        for (float t = 0f; t < fadeInTime; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeInTime);
            group.alpha = k;
            list.anchoredPosition = listHome + Vector2.left * slideDistance * (1f - k);
            yield return null;
        }
        group.alpha = 1f;
        list.anchoredPosition = listHome;

        yield return new WaitUntil(() => leaving);

        // Fade out, then let the pause menu have Esc again a frame later
        group.interactable = group.blocksRaycasts = false;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / fadeOutTime;
            yield return null;
        }
        group.alpha = 0f;
        open = false;
        yield return null;
        BlocksPause = false;
    }

    private void Update()
    {
        if (!open) return;

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Leave();

        // Follow whatever the keys or the mouse selected; a click on empty space selects nothing, so put it back
        var events = EventSystem.current;
        if (events != null && !leaving)
        {
            Button now = null;
            foreach (var button in buttons)
                if (button.gameObject == events.currentSelectedGameObject) now = button;
            if (now != null) selected = now;
            else events.SetSelectedGameObject(selected.gameObject);
        }

        highlight.position = Vector3.Lerp(highlight.position, selected.transform.position, 1f - Mathf.Exp(-highlightSpeed * Time.unscaledDeltaTime));
        foreach (var button in buttons)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = button == selected ? selectedText : idleText;
        }

        // The status line holds, then fades
        if (status != null && statusTimer > 0f)
        {
            statusTimer -= Time.unscaledDeltaTime;
            status.alpha = Mathf.Clamp01(statusTimer / statusFadeTime);
        }
    }

    private void Select(Button button)
    {
        if (!open || leaving) return;
        selected = button;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
    }

    private void ShowStatus(string text)
    {
        if (status == null || string.IsNullOrEmpty(text)) return;
        status.text = text;
        status.alpha = 1f;
        statusTimer = statusHoldTime + statusFadeTime;
    }

    private void Leave()
    {
        if (open) leaving = true;
    }

    private void OnDestroy() => BlocksPause = false;
}
