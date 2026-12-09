using UnityEngine;

// One conversation, saved as an asset (Assets/Dialogue): a list of lines, each with an optional speaker.
// A line with no speaker is a thought, a memory or a voice from nowhere, shown in italics with no name.
// Played by DialogueBox.Play: from a DialogueTrigger in a level, or by a boss before its fight and after its defeat.
[CreateAssetMenu(menuName = "Somberlight/Conversation", fileName = "New Conversation")]
public class Conversation : ScriptableObject
{
    [System.Serializable]
    public class Line
    {
        // Name shown above the text ("Hero", "Thalor"); empty = no name
        public string speaker;

        [TextArea(2, 5)] public string text;
    }

    public Line[] lines = new Line[0];

    // Only the first time in a run (respawning or coming back doesn't repeat it); untick to play it every time
    public bool playOnce = true;
}
