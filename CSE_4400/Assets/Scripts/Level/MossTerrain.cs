using UnityEngine;

// A resizable mossy block or strip: the sprite is drawn Tiled, and the collider follows its size,
// inset so feet sink into the leafy fringe instead of standing on the leaf tips.
// Resize it in the Scene view with the Rect tool (T) and the collider keeps up.
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class MossTerrain : MonoBehaviour
{
    // How far the solid surface sits inside the drawn edge, in units (left, right, top, bottom)
    [SerializeField] private Vector4 insets = new Vector4(0.33f, 0.29f, 0.26f, 0.39f);

    private SpriteRenderer sr;
    private BoxCollider2D box;
    private Vector2 lastSize;
    private Vector4 lastInsets;

    private void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
        box = GetComponent<BoxCollider2D>();
        Sync();
    }

    private void Update()
    {
        if (sr.size != lastSize || insets != lastInsets) Sync();
    }

    private void Sync()
    {
        lastSize = sr.size;
        lastInsets = insets;
        Vector2 size = sr.size;
        box.size = new Vector2(Mathf.Max(0.1f, size.x - insets.x - insets.y), Mathf.Max(0.1f, size.y - insets.z - insets.w));
        box.offset = new Vector2((insets.x - insets.y) * 0.5f, (insets.w - insets.z) * 0.5f);
    }
}
