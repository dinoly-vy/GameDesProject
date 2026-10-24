using UnityEngine;

// Editor helper: colours each IK target in the Scene view by how much reach its limb has left.
// Drawing lives in Assets/Editor/IKReachGizmoDrawer.cs, so nothing of this runs in a build.
public class IKReachGizmo : MonoBehaviour
{
    // Art pixels per Unity unit (KnightHD PSD imports at 700), used for the "px spare" numbers
    public float pixelsPerUnit = 700f;

    // Less spare reach than this (in art pixels) counts as the pop zone and turns yellow
    public float warnPixels = 6f;

    // Ring size around each target, in Unity units
    public float ringRadius = 0.025f;

    // Show the "knee 12° | 8 px spare" text next to each target
    public bool showLabels = true;
}
