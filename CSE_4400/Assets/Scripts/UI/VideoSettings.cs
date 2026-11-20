using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Options > Video in the pause menu: display mode and resolution. Click / Enter, or Left / Right (A / D) on a row,
// changes it and applies it at once; Unity remembers both for the next launch. The Editor's Game view ignores them,
// so try them in a build. Sits on the Video page; PauseMenu opens it and calls Refresh().
public class VideoSettings : MonoBehaviour
{
    [SerializeField] private Button displayButton;
    [SerializeField] private Button resolutionButton;

    public Button DisplayButton => displayButton;
    public Button ResolutionButton => resolutionButton;

    // Borderless fullscreen first: switches fastest and plays nicest with a second monitor
    private static readonly FullScreenMode[] Modes =
        { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed };
    private static readonly string[] ModeNames = { "Fullscreen", "Exclusive Fullscreen", "Windowed" };

    private readonly List<Vector2Int> sizes = new List<Vector2Int>();
    private int mode, size;
    private TMP_Text displayLabel, resolutionLabel;

    private void Awake()
    {
        displayLabel = displayButton.GetComponentInChildren<TMP_Text>();
        resolutionLabel = resolutionButton.GetComponentInChildren<TMP_Text>();
        displayButton.onClick.AddListener(() => ChangeMode(1));
        resolutionButton.onClick.AddListener(() => ChangeSize(1));
        Refresh();
    }

    // Read what the game is running at now (the monitor's list of sizes, smallest first)
    public void Refresh()
    {
        sizes.Clear();
        foreach (var r in Screen.resolutions)
        {
            var s = new Vector2Int(r.width, r.height);
            if (s.x >= 1024 && !sizes.Contains(s)) sizes.Add(s);
        }
        var current = new Vector2Int(Screen.width, Screen.height);
        if (!sizes.Contains(current)) sizes.Add(current);
        sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        size = sizes.IndexOf(current);
        mode = Mathf.Max(0, System.Array.IndexOf(Modes, Screen.fullScreenMode));
        UpdateLabels();
    }

    // Left / right on a selected row steps through its choices
    private void Update()
    {
        var kb = Keyboard.current;
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (kb == null || selected == null) return;

        int dir = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ? -1
                : kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame ? 1 : 0;
        if (dir == 0) return;
        if (selected == displayButton.gameObject) ChangeMode(dir);
        else if (selected == resolutionButton.gameObject) ChangeSize(dir);
    }

    private void ChangeMode(int dir)
    {
        mode = (mode + dir + Modes.Length) % Modes.Length;
        Apply();
    }

    private void ChangeSize(int dir)
    {
        size = (size + dir + sizes.Count) % sizes.Count;
        Apply();
    }

    private void Apply()
    {
        Screen.SetResolution(sizes[size].x, sizes[size].y, Modes[mode]);
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        displayLabel.text = "Display: " + ModeNames[mode];
        resolutionLabel.text = "Resolution: " + sizes[size].x + " x " + sizes[size].y;
    }
}
