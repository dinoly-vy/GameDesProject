using System.Collections.Generic;
using UnityEngine;

// Ground that follows a line of points (the walkable line, where the feet go): draws a top strip bent
// along it (flats and slopes), the ground below it, and optionally an edge collider on the line.
// The strip is a grass cap over soil, or a whole road texture with a dark band below when there is no body material.
// Edit the points in the Inspector; the mesh and collider rebuild.
[ExecuteAlways]
public class ForestRoad : MonoBehaviour
{
    // The walkable line, in local space, left to right
    [SerializeField] private Vector2[] points = { new Vector2(-5f, 0f), new Vector2(5f, 0f) };
    // Material showing the top strip (texture must repeat horizontally)
    [SerializeField] private Material roadMaterial;
    // World units the strip's texture covers across, and above/below the walkable line
    [SerializeField] private float tileWidth = 15f;
    [SerializeField] private float above = 1.5f;
    [SerializeField] private float below = 2.13f;
    // Ground under the strip: this world-mapped soil if set, else the texture's bottom row
    [SerializeField] private Material bodyMaterial;
    // How far the soil reaches up behind the bottom of the strip, so the strip can fade out over it
    [SerializeField] private float bodyOverlap = 0.45f;
    [SerializeField] private float underDepth = 10f;
    [SerializeField] private int sortingOrder = -3;
    // Off where another collider already makes this stretch solid
    [SerializeField] private bool makeCollider = true;
    // World x ranges (from, to) with no top strip, just soil up to the line: floors of pits
    [SerializeField] private Vector2[] stripGaps;

    // The soil texture covers 4 x 4 units
    private const float SoilPeriod = 4f;

    private MeshRenderer stripRenderer, bodyRenderer;
    private MeshFilter stripFilter, bodyFilter;
    private Mesh stripMesh, bodyMesh;
    private bool dirty = true;

    public Vector2[] Points => points;

    private void OnEnable()
    {
        dirty = true;
        Rebuild();
    }

    private void OnDisable()
    {
        if (stripMesh != null) DestroyImmediate(stripMesh);
        if (bodyMesh != null) DestroyImmediate(bodyMesh);
    }

    private void OnValidate() => dirty = true;

    private void Update()
    {
        if (dirty || transform.hasChanged)
        {
            transform.hasChanged = false;
            Rebuild();
        }
    }

    // Collider + meshes from the points
    public void Rebuild()
    {
        dirty = false;
        if (points == null || points.Length < 2) return;

        var edge = GetComponent<EdgeCollider2D>();
        if (makeCollider)
        {
            if (edge == null) edge = gameObject.AddComponent<EdgeCollider2D>();
            edge.enabled = true;
            edge.points = points;
        }
        else if (edge != null) edge.enabled = false;

        FindPart("Mesh", ref stripFilter, ref stripRenderer);
        stripRenderer.sharedMaterial = roadMaterial;
        stripRenderer.sortingOrder = sortingOrder;

        bool soil = bodyMaterial != null;
        const float vTop = 0.998f, vBottom = 0.002f, vUnder = 0.004f;
        var strip = new QuadList();
        var body = new QuadList();
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector2 a = points[i], b = points[i + 1];
            float ua = WorldX(a) / tileWidth, ub = WorldX(b) / tileWidth;
            bool gap = soil && InStripGap(WorldX((a + b) * 0.5f));
            if (!gap) strip.Add(a, b, above, -below, new Vector2(ua, vTop), new Vector2(ub, vTop), new Vector2(ua, vBottom), new Vector2(ub, vBottom));
            float bottom = -below - underDepth;
            if (!soil)
            {
                strip.Add(a, b, -below, bottom, new Vector2(ua, vUnder), new Vector2(ub, vUnder), new Vector2(ua, vUnder), new Vector2(ub, vUnder));
                continue;
            }
            float top = gap ? 0f : -below + bodyOverlap;
            body.Add(a, b, top, bottom, SoilUV(a, top), SoilUV(b, top), SoilUV(a, bottom), SoilUV(b, bottom));
        }
        strip.Apply(ref stripMesh, "ForestRoadStrip", stripFilter);

        if (soil)
        {
            FindPart("Body", ref bodyFilter, ref bodyRenderer);
            bodyRenderer.gameObject.SetActive(true);
            bodyRenderer.sharedMaterial = bodyMaterial;
            bodyRenderer.sortingOrder = sortingOrder - 1;
            body.Apply(ref bodyMesh, "ForestRoadBody", bodyFilter);
        }
        else if (bodyRenderer != null) bodyRenderer.gameObject.SetActive(false);
    }

    // Height of the walkable line at a world x (flat beyond the ends)
    public float HeightAt(float worldX)
    {
        float x = worldX - transform.position.x;
        if (x <= points[0].x) return points[0].y + transform.position.y;
        for (int i = 0; i < points.Length - 1; i++)
        {
            if (x <= points[i + 1].x)
            {
                float t = Mathf.InverseLerp(points[i].x, points[i + 1].x, x);
                return Mathf.Lerp(points[i].y, points[i + 1].y, t) + transform.position.y;
            }
        }
        return points[points.Length - 1].y + transform.position.y;
    }

    private bool InStripGap(float worldX)
    {
        if (stripGaps == null) return false;
        foreach (Vector2 range in stripGaps)
            if (worldX > range.x && worldX < range.y) return true;
        return false;
    }

    // Textures are mapped by world position so separate pieces line up
    private float WorldX(Vector2 local) => local.x + transform.position.x;
    private Vector2 SoilUV(Vector2 local, float offsetY) => new Vector2(WorldX(local), local.y + offsetY + transform.position.y) / SoilPeriod;

    // Finds or creates a child with a mesh renderer
    private void FindPart(string childName, ref MeshFilter filter, ref MeshRenderer meshRenderer)
    {
        if (meshRenderer != null && filter != null) return;
        Transform child = transform.Find(childName);
        if (child == null)
        {
            child = new GameObject(childName).transform;
            child.SetParent(transform, false);
        }
        filter = child.GetComponent<MeshFilter>();
        if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
        meshRenderer = child.GetComponent<MeshRenderer>();
        if (meshRenderer == null) meshRenderer = child.gameObject.AddComponent<MeshRenderer>();
    }

    // Collects quads along the line, each between two heights relative to it
    private class QuadList
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> tris = new List<int>();

        public void Add(Vector2 a, Vector2 b, float top, float bottom, Vector2 uvTopA, Vector2 uvTopB, Vector2 uvBottomA, Vector2 uvBottomB)
        {
            int o = verts.Count;
            verts.Add(new Vector3(a.x, a.y + top)); uvs.Add(uvTopA);
            verts.Add(new Vector3(b.x, b.y + top)); uvs.Add(uvTopB);
            verts.Add(new Vector3(a.x, a.y + bottom)); uvs.Add(uvBottomA);
            verts.Add(new Vector3(b.x, b.y + bottom)); uvs.Add(uvBottomB);
            tris.AddRange(new[] { o, o + 1, o + 2, o + 2, o + 1, o + 3 });
        }

        public void Apply(ref Mesh mesh, string meshName, MeshFilter filter)
        {
            if (mesh == null) mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            var colors = new Color[verts.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.colors = colors;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
        }
    }
}
