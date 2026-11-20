// DASH TRAIL: commented out on Albert's request (2026-11-19) so it isn't a component; uncomment to bring the
// Reaper's dash afterimages back (also the marked blocks in ReaperBoss.cs).
/*
using UnityEngine;

// An afterimage: a frozen copy of a sprite that fades out and removes itself (the Reaper's dash trail).
[RequireComponent(typeof(SpriteRenderer))]
public class FadingGhost : MonoBehaviour
{
    private SpriteRenderer sr;
    private Color start;
    private float life, age;

    // Copy what `source` shows right now, in `colour`, fading over `seconds`
    public static FadingGhost Spawn(SpriteRenderer source, Color colour, float seconds)
    {
        var go = new GameObject("Ghost");
        go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        go.transform.localScale = source.transform.lossyScale;
        var ghost = go.AddComponent<FadingGhost>();
        ghost.sr.sprite = source.sprite;
        ghost.sr.flipX = source.flipX;
        ghost.sr.sharedMaterial = source.sharedMaterial;
        ghost.sr.sortingLayerID = source.sortingLayerID;
        ghost.sr.sortingOrder = source.sortingOrder - 1;
        ghost.sr.color = ghost.start = colour;
        ghost.life = seconds;
        return ghost;
    }

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        sr.color = new Color(start.r, start.g, start.b, start.a * (1f - age / life));
    }
}
*/
