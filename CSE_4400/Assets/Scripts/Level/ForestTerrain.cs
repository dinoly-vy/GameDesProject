using UnityEngine;

// A resizable painted block, column or strip. Two layers: a painted edge frame (this renderer)
// over a soil body (child mesh). Resize with the Rect tool (T): the size snaps to whole units
// so the frame's 1-unit edge pieces never show a seam, and the body and collider follow.
// The soil is mapped in world space, so overlapping blocks show identical soil: a block can be
// buried in another (bottom hidden) without any visible cut.
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class ForestTerrain : MonoBehaviour
{
    public enum Shape { Block, Pillar, Strip }

    [SerializeField] private TerrainTheme theme;
    [SerializeField] private Shape shape = Shape.Block;
    // Which sides show a painted edge (Block only); hidden sides run straight into neighbouring ground
    [SerializeField] private bool top = true;
    [SerializeField] private bool bottom;
    [SerializeField] private bool left = true;
    [SerializeField] private bool right = true;
    // Height may be fractional when the bottom is hidden (lets a block sink a set depth into the ground below)
    [SerializeField] private bool snapHeight = true;

    // Where the painted edges sit inside the sprite, in units (match Tools/ForestTerrain/make_forest_terrain.py)
    private const float SurfaceInset = 34f / 128f, SideInset = 30f / 128f, UndersideInset = 38f / 128f;
    // How far the body stays inside the frame so its straight edges hide under the frame's opaque rim
    private const float BodyTop = 46f / 128f, BodySide = 44f / 128f, BodyBottom = 60f / 128f;
    // The soil texture covers 4 x 4 units
    private const float SoilPeriod = 4f;

    private SpriteRenderer sr;
    private BoxCollider2D box;
    private MeshRenderer body;
    private MeshFilter bodyFilter;
    private Mesh bodyMesh;
    private bool dirty = true;
    private Vector2 lastSize;
    private int lastOrder, lastLayer;

    public TerrainTheme Theme => theme;

    private void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
        box = GetComponent<BoxCollider2D>();
        dirty = true;
        Rebuild();
    }

    private void OnDisable()
    {
        if (bodyMesh != null) DestroyImmediate(bodyMesh);
        bodyMesh = null;
    }

    private void OnValidate() => dirty = true;

    private void Update()
    {
        // Moving the block re-maps the soil so it stays aligned with its neighbours
        if (dirty || transform.hasChanged || sr.size != lastSize || sr.sortingOrder != lastOrder || sr.sortingLayerID != lastLayer)
        {
            transform.hasChanged = false;
            Rebuild();
        }
    }

    // Applies the theme sprite, snaps the size, and lays out the body and collider
    public void Rebuild()
    {
        dirty = false;
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (box == null) box = GetComponent<BoxCollider2D>();
        if (theme == null) return;

        bool t = top, b = bottom, l = left, r = right;
        if (shape == Shape.Pillar) { t = true; b = false; l = true; r = true; }
        if (shape == Shape.Strip) { t = b = l = r = true; }

        sr.sprite = shape == Shape.Block ? theme.Edge(t, b, l, r) : shape == Shape.Pillar ? theme.pillar : theme.strip;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;

        // Whole units, at least big enough for the edges (height stays free when asked and the bottom is hidden)
        Vector2 size = sr.size;
        size.x = Mathf.Round(size.x);
        if (snapHeight || b) size.y = Mathf.Round(size.y);
        size.x = Mathf.Max(size.x, Mathf.Max(1, (l ? 1 : 0) + (r ? 1 : 0)));
        size.y = Mathf.Max(size.y, Mathf.Max(1, (t ? 1 : 0) + (b ? 1 : 0)));
        if (shape == Shape.Pillar) size.x = 1;
        if (shape == Shape.Strip) size.y = 1;
        if (sr.size != size) sr.size = size;

        // Collider: the walkable surface and the drawn sides
        float ct = t ? SurfaceInset : 0, cb = b ? UndersideInset : 0, cl = l ? SideInset : 0, cr = r ? SideInset : 0;
        box.size = new Vector2(size.x - cl - cr, size.y - ct - cb);
        box.offset = new Vector2((cl - cr) * 0.5f, (cb - ct) * 0.5f);

        SyncBody(size, t, b, l, r);
        lastSize = sr.size;
        lastOrder = sr.sortingOrder;
        lastLayer = sr.sortingLayerID;
    }

    // The strip is a single painted piece; blocks and pillars get a soil body under the frame
    private void SyncBody(Vector2 size, bool t, bool b, bool l, bool r)
    {
        FindBody();
        if (shape == Shape.Strip)
        {
            if (body != null) body.gameObject.SetActive(false);
            return;
        }
        if (body == null)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(transform, false);
            bodyFilter = go.AddComponent<MeshFilter>();
            body = go.AddComponent<MeshRenderer>();
        }
        body.gameObject.SetActive(true);
        body.gameObject.layer = gameObject.layer;
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        body.transform.localScale = Vector3.one;
        body.sharedMaterial = theme.soilMaterial;
        body.sortingLayerID = sr.sortingLayerID;
        body.sortingOrder = sr.sortingOrder - 1;

        // Body rectangle inside the frame (local units, pivot at the centre)
        float it = t ? BodyTop : 0, ib = b ? BodyBottom : 0, il = l ? BodySide : 0, ir = r ? BodySide : 0;
        float x0 = -size.x * 0.5f + il, x1 = size.x * 0.5f - ir;
        float y0 = -size.y * 0.5f + ib, y1 = size.y * 0.5f - it;
        if (x1 <= x0 || y1 <= y0) { body.gameObject.SetActive(false); return; }

        if (bodyMesh == null) bodyMesh = new Mesh { name = "ForestSoil", hideFlags = HideFlags.DontSave };
        var verts = new[] { new Vector3(x0, y0), new Vector3(x0, y1), new Vector3(x1, y1), new Vector3(x1, y0) };
        var uvs = new Vector2[4];
        for (int i = 0; i < 4; i++)
        {
            Vector3 w = transform.TransformPoint(verts[i]);
            uvs[i] = new Vector2(w.x / SoilPeriod, w.y / SoilPeriod);
        }
        bodyMesh.Clear();
        bodyMesh.vertices = verts;
        bodyMesh.uv = uvs;
        bodyMesh.colors = new[] { sr.color, sr.color, sr.color, sr.color };
        bodyMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        bodyMesh.RecalculateBounds();
        bodyFilter.sharedMesh = bodyMesh;
    }

    // Picks up the Body child (replacing an old sprite-based one)
    private void FindBody()
    {
        if (body != null && bodyFilter != null) return;
        Transform child = transform.Find("Body");
        if (child == null) return;
        var oldSprite = child.GetComponent<SpriteRenderer>();
        if (oldSprite != null) DestroyImmediate(oldSprite);
        bodyFilter = child.GetComponent<MeshFilter>();
        if (bodyFilter == null) bodyFilter = child.gameObject.AddComponent<MeshFilter>();
        body = child.GetComponent<MeshRenderer>();
        if (body == null) body = child.gameObject.AddComponent<MeshRenderer>();
    }
}
