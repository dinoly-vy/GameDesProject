using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// The dialogue box at the bottom of the screen (on HUD/DialogueBox). DialogueBox.Play(conversation) stops the knight,
// freezes the game, types each line out letter by letter and waits for F, Space, Enter or a click: a press while a line
// is still typing shows it whole, the next press moves on. After the last line the box fades and the game goes on.
// Based on Evely's Dialogue.cs (typewriter + click to skip / continue), made to work inside the levels.
public class DialogueBox : MonoBehaviour
{
    // True while a conversation is on screen (the pause menu stays shut)
    public static bool IsOpen { get; private set; }

    // Conversations already played this run (by asset name), so playOnce ones don't repeat after a respawn
    private static readonly HashSet<string> seen = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearRun()
    {
        IsOpen = false;
        seen.Clear();
    }

    // Whole box (shade + text), faded in and out together
    [SerializeField] private CanvasGroup group;

    // Speaker's name above the text, and the line itself
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text lineText;

    // Little star that shows once a line is fully typed ("press to continue")
    [SerializeField] private CanvasGroup continueHint;

    // How fast lines type out (letters per second; Evely's scenes used 10)
    [SerializeField] private float lettersPerSecond = 40f;

    // Longest wait for the knight to land and stop before the game freezes (seconds, real time)
    [SerializeField] private float maxSettleTime = 1f;

    // Look only, fixed in code: fade time of the box, the hint's fade and bob, and how lines without a speaker look
    private const float fadeTime = 0.25f, hintFadeTime = 0.2f, hintBobHeight = 5f, hintBobSpeed = 3f;
    private const FontStyles thoughtStyle = FontStyles.Italic;

    private static DialogueBox instance;
    private Vector2 hintRest;

    private void Awake()
    {
        instance = this;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        if (continueHint != null)
        {
            continueHint.alpha = 0f;
            hintRest = ((RectTransform)continueHint.transform).anchoredPosition;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (group != null && group.blocksRaycasts)
        {
            IsOpen = false;
            Time.timeScale = 1f;
        }
    }

    // Play a conversation and wait until it's over. Does nothing if it's empty, already seen (playOnce) or the
    // scene has no HUD with a dialogue box
    public static IEnumerator Play(Conversation conversation)
    {
        if (conversation == null || conversation.lines == null || conversation.lines.Length == 0) yield break;
        if (conversation.playOnce && seen.Contains(conversation.name)) yield break;
        if (IsOpen) yield return new WaitUntil(() => !IsOpen);
        var box = instance != null ? instance : FindFirstObjectByType<DialogueBox>(FindObjectsInactive.Include);
        if (box == null) yield break;

        seen.Add(conversation.name);
        yield return box.Run(conversation);
    }

    // Whether this conversation has been played already this run
    public static bool Seen(Conversation conversation) => conversation != null && seen.Contains(conversation.name);

    private IEnumerator Run(Conversation conversation)
    {
        IsOpen = true;
        var playerObject = GameObject.FindWithTag("Player");
        var player = playerObject != null ? playerObject.GetComponent<PlayerController>() : null;
        var body = playerObject != null ? playerObject.GetComponent<Rigidbody2D>() : null;
        bool wasLocked = player != null && player.InputLocked;

        // Stop the knight and let him land and come to a halt, then freeze everything else
        if (player != null) player.InputLocked = true;
        for (float t = 0f; t < maxSettleTime && player != null; t += Time.unscaledDeltaTime)
        {
            bool still = body == null || !body.simulated || Mathf.Abs(body.linearVelocity.x) < 0.05f;
            if (player.IsGrounded && still) break;
            yield return null;
        }
        Time.timeScale = 0f;
        group.blocksRaycasts = true;

        speakerText.text = string.Empty;
        lineText.text = string.Empty;
        yield return Fade(0f, 1f);

        foreach (var line in conversation.lines)
            yield return ShowLine(line);

        yield return Fade(1f, 0f);
        group.blocksRaycasts = false;
        Time.timeScale = 1f;
        IsOpen = false;

        // Controls come back a frame later, so the press that closed the box can't also jump or swing
        yield return null;
        if (player != null) player.InputLocked = wasLocked;
    }

    private IEnumerator ShowLine(Conversation.Line line)
    {
        bool named = !string.IsNullOrWhiteSpace(line.speaker);
        speakerText.text = named ? line.speaker.Trim() : string.Empty;
        lineText.fontStyle = named ? FontStyles.Normal : thoughtStyle;
        lineText.text = line.text;
        lineText.maxVisibleCharacters = 0;
        lineText.ForceMeshUpdate();
        int total = lineText.textInfo.characterCount;
        SetHint(0f);

        // Type it out; a press shows the rest at once
        float shown = 0f;
        while (shown < total)
        {
            yield return null;
            if (AdvancePressed()) break;
            shown += lettersPerSecond * Time.unscaledDeltaTime;
            lineText.maxVisibleCharacters = Mathf.FloorToInt(shown);
        }
        lineText.maxVisibleCharacters = total;

        // Wait for the next press (from the next frame on, so one press can't skip a whole line)
        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
            yield return null;
            SetHint(Mathf.Clamp01(t / hintFadeTime), t);
            if (AdvancePressed()) break;
        }
        SetHint(0f);
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / fadeTime));
            yield return null;
        }
        group.alpha = to;
    }

    private void SetHint(float alpha, float time = 0f)
    {
        if (continueHint == null) return;
        continueHint.alpha = alpha;
        ((RectTransform)continueHint.transform).anchoredPosition = hintRest + Vector2.up * (Mathf.Sin(time * hintBobSpeed * Mathf.PI) * hintBobHeight);
    }

    private static bool AdvancePressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            return true;
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }
}
