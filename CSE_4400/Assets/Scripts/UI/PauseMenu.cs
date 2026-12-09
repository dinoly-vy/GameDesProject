using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Pause menu: Esc freezes the game and opens a list on the left (Resume, Options, Return to Main Menu, Exit to Desktop).
// Options lists categories (only Video so far: VideoSettings on its page), each on its own page.
// A highlight slides to whichever entry is selected (mouse hover, W/S or the arrow keys); Enter or a click picks it.
public class PauseMenu : MonoBehaviour
{
    // True while the menu is open and for one frame after it closes, so the press that closed it can't also swing the sword.
    // PlayerController treats it like InputLocked
    public static bool BlocksInput { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearBlock() => BlocksInput = false;

    // Whole menu (dim + entries), faded in together
    [SerializeField] private CanvasGroup group;

    // The pages: the main list, Options (a list of categories), and Options > Video
    [SerializeField] private CanvasGroup mainPage;
    [SerializeField] private CanvasGroup optionsPage;
    [SerializeField] private CanvasGroup videoPage;

    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private Button optionsBackButton;
    [SerializeField] private Button videoButton;
    [SerializeField] private Button videoBackButton;

    // The Video page's rows (display mode, resolution)
    [SerializeField] private VideoSettings video;

    // Bracket + glow that sits behind the selected entry
    [SerializeField] private RectTransform highlight;

    // Scene "Return to Main Menu" loads (it must be in File > Build Settings)
    [SerializeField] private string mainMenuScene = "MainMenu";

    // Look only, fixed in code: seconds to fade in/out, how fast the highlight slides to the selected entry, and the
    // text colour of the selected and the other entries
    private const float fadeTime = 0.15f, highlightSpeed = 22f;
    private static readonly Color selectedText = Color.white, idleText = new Color(1f, 1f, 1f, 0.7f);

    private Button[] mainButtons, optionsButtons, videoButtons, pageButtons;
    private Button selected;
    private bool paused, leaving;
    private Health playerHealth;
    private AbilityPopup abilityPopup;

    private void Awake()
    {
        mainButtons = new[] { resumeButton, optionsButton, mainMenuButton, exitButton };
        optionsButtons = new[] { videoButton, optionsBackButton };
        videoButtons = new[] { video.DisplayButton, video.ResolutionButton, videoBackButton };
        pageButtons = mainButtons;
        selected = resumeButton;

        resumeButton.onClick.AddListener(Resume);
        optionsButton.onClick.AddListener(() => ShowPage(optionsButtons, videoButton));
        optionsBackButton.onClick.AddListener(() => ShowPage(mainButtons, optionsButton));
        videoButton.onClick.AddListener(() => { video.Refresh(); ShowPage(videoButtons, video.DisplayButton); });
        videoBackButton.onClick.AddListener(() => ShowPage(optionsButtons, videoButton));
        mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        exitButton.onClick.AddListener(ExitToDesktop);
        Wire(mainButtons);
        Wire(optionsButtons);
        Wire(videoButtons);

        var player = GameObject.FindWithTag("Player");
        if (player != null) playerHealth = player.GetComponent<Health>();
        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null) abilityPopup = canvas.GetComponentInChildren<AbilityPopup>(true);

        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
        SetPage(mainPage, true);
        SetPage(optionsPage, false);
        SetPage(videoPage, false);
    }

    // Up/down moves through one page's entries (wrapping round), and the mouse selects whatever it passes over
    private void Wire(Button[] buttons)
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

    private void Update()
    {
        // Esc: open, step back one page, or close
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !leaving)
        {
            if (!paused) { if (CanPause()) Pause(); }
            else if (pageButtons == videoButtons) ShowPage(optionsButtons, videoButton);
            else if (pageButtons == optionsButtons) ShowPage(mainButtons, optionsButton);
            else Resume();
        }

        // Real time everywhere here: game time stands still while paused
        group.alpha = Mathf.MoveTowards(group.alpha, paused ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
        if (!paused) return;

        // Follow whatever the keys or the mouse selected; a click on empty space selects nothing, so put it back
        var events = EventSystem.current;
        if (events != null && !leaving)
        {
            Button now = null;
            foreach (var button in pageButtons)
                if (button.gameObject == events.currentSelectedGameObject) now = button;
            if (now != null) selected = now;
            else events.SetSelectedGameObject(selected.gameObject);
        }

        highlight.position = Vector3.Lerp(highlight.position, selected.transform.position, 1f - Mathf.Exp(-highlightSpeed * Time.unscaledDeltaTime));
        TintLabels(mainButtons);
        TintLabels(optionsButtons);
        TintLabels(videoButtons);
    }

    // Not over the death screen, the "Power Absorbed" popup or a rest spot's menu
    private bool CanPause()
    {
        if (playerHealth != null && playerHealth.IsDead) return false;
        if (RestMenu.BlocksPause || DialogueBox.IsOpen) return false;
        return abilityPopup == null || !abilityPopup.IsOpen;
    }

    private void Pause()
    {
        paused = true;
        BlocksInput = true;
        Time.timeScale = 0f;
        group.interactable = group.blocksRaycasts = true;
        ShowPage(mainButtons, resumeButton);
    }

    private void Resume()
    {
        paused = false;
        Time.timeScale = 1f;
        group.interactable = group.blocksRaycasts = false;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        StartCoroutine(Unblock());
    }

    // The player's controls come back a frame after the menu closes
    private IEnumerator Unblock()
    {
        yield return null;
        if (!paused) BlocksInput = false;
    }

    // Switch to a page and put the highlight straight on one of its entries
    private void ShowPage(Button[] buttons, Button select)
    {
        pageButtons = buttons;
        SetPage(mainPage, buttons == mainButtons);
        SetPage(optionsPage, buttons == optionsButtons);
        SetPage(videoPage, buttons == videoButtons);
        Select(select);
        highlight.position = select.transform.position;
    }

    private void Select(Button button)
    {
        if (!paused || leaving) return;
        selected = button;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
    }

    private static void SetPage(CanvasGroup page, bool shown)
    {
        page.alpha = shown ? 1f : 0f;
        page.interactable = page.blocksRaycasts = shown;
    }

    private void TintLabels(Button[] buttons)
    {
        foreach (var button in buttons)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = button == selected ? selectedText : idleText;
        }
    }

    // Fade to black with the game still frozen, then load the title screen (OnDestroy starts time again)
    private void ReturnToMainMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(mainMenuScene))
        {
            Debug.LogWarning($"PauseMenu: scene '{mainMenuScene}' is not in File > Build Settings, so it can't be loaded.");
            return;
        }
        leaving = true;
        group.interactable = false;
        SceneFader.LoadScene(mainMenuScene);
    }

    private void ExitToDesktop()
    {
#if UNITY_EDITOR
        // Application.Quit does nothing in the Editor, so stop Play mode instead
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Leaving the scene while paused (main menu, or anything else that loads one): time runs again
    private void OnDestroy()
    {
        if (paused) Time.timeScale = 1f;
        BlocksInput = false;
    }
}
