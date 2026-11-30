using System.Collections.Generic;
using UnityEngine;

// While the camera's target is inside this area the view can't go lower than `bottom`
// (e.g. a hole that leads to another scene: the player drops out of view instead of the camera following him down).
public class CameraLimit : MonoBehaviour
{
    // World-space area, and the lowest world y the view may show while the target is in it
    [SerializeField] private Rect area;
    [SerializeField] private float bottom;

    private static readonly List<CameraLimit> active = new List<CameraLimit>();

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    // Lowest the view may show for a target at this spot
    public static float BottomFor(Vector2 target)
    {
        float lowest = float.NegativeInfinity;
        foreach (var limit in active)
            if (limit.area.Contains(target)) lowest = Mathf.Max(lowest, limit.bottom);
        return lowest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
        Gizmos.DrawWireCube(area.center, area.size);
        Gizmos.DrawLine(new Vector3(area.xMin - 10f, bottom), new Vector3(area.xMax + 10f, bottom));
    }
}
