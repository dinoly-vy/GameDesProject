using UnityEditor;
using UnityEngine;
using UnityEngine.U2D.IK;

// Draws IKReachGizmo's rings (Unity's DrawGizmo pattern: a static drawer kept in an editor script)
public static class IKReachGizmoDrawer
{
    static readonly Color OutOfReach = new Color(1f, 0.25f, 0.2f);
    static readonly Color PopZone = new Color(1f, 0.85f, 0.1f);
    static readonly Color Fine = new Color(0.3f, 1f, 0.4f);

    // No GizmoType.Pickable: clicks pass through, so clicking near a foot never selects the whole knight
    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected)]
    static void Draw(IKReachGizmo gizmo, GizmoType type)
    {
        foreach (var solver in gizmo.GetComponentsInChildren<LimbSolver2D>())
        {
            var chain = solver.GetChain(0);
            if (chain.target == null || chain.effector == null || chain.transforms == null || chain.transforms.Length < 3) continue;

            // Full reach = upper bone + lower bone; compare with the straight line from the root joint to the target
            Vector3 root = chain.transforms[0].position, mid = chain.transforms[1].position, tip = chain.effector.position, target = chain.target.position;
            float reach = Vector3.Distance(root, mid) + Vector3.Distance(mid, tip);
            float spare = (reach - Vector3.Distance(root, target)) * gizmo.pixelsPerUnit;
            float bend = Vector2.Angle(mid - root, tip - mid);

            Color color = spare < 0f ? OutOfReach : spare < gizmo.warnPixels ? PopZone : Fine;
            Handles.color = color;
            Handles.DrawWireDisc(target, Vector3.forward, gizmo.ringRadius, 3f);
            if (spare < 0f) Handles.DrawLine(tip, target, 2f);

            if (!gizmo.showLabels) continue;
            string joint = solver.name.Contains("Arm") ? "elbow" : "knee";
            string text = spare < 0f ? $"OUT of reach by {-spare:F1} px" : $"{joint} {bend:F0}° | {spare:F1} px spare";
            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = color } };
            Handles.Label(target + new Vector3(gizmo.ringRadius * 1.4f, gizmo.ringRadius, 0f), text, style);
        }
    }
}
