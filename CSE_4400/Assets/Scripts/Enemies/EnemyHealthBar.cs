using UnityEngine;

// A small health bar over a regular enemy's head (EnemyDeath adds it; bosses have their own bar). Hidden until the
// enemy is hit; then the red fill drops, a pale chip trails behind it, and the bar fades away a few seconds after the
// last hit (or right after death). Lives in its own object that follows the enemy, so a flipped enemy doesn't mirror it.
public class EnemyHealthBar : MonoBehaviour
{
    // Look only, fixed in code
    private const float height = 0.11f, border = 0.035f, gapAboveHead = 0.3f, minWidth = 0.8f, maxWidth = 1.5f;
    private const float showTime = 2.5f, fadeSpeed = 4f, fillSpeed = 6f, chipDelay = 0.4f, chipSpeed = 1.2f;
    private static readonly Color backColor = new Color(0.04f, 0.03f, 0.05f, 0.85f);
    private static readonly Color chipColor = new Color(1f, 0.88f, 0.72f, 1f);
    private static readonly Color fillColor = new Color(0.78f, 0.13f, 0.12f, 1f);

    private static Sprite pixel;
    private static Material unlit;

    private Health health;
    private Collider2D body;
    private Transform root, fill, chip;
    private SpriteRenderer[] parts;
    private float width, shown = 1f, shownChip = 1f, chipWait, visibleFor, alpha;

    private void Awake()
    {
        health = GetComponent<Health>();
        body = GetComponent<Collider2D>();
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void Start()
    {
        if (pixel == null)
        {
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
        }
        if (unlit == null) unlit = Resources.Load<Material>("EnemyHealthBarUnlit");

        width = Mathf.Clamp(body != null ? body.bounds.size.x * 1.2f : 1f, minWidth, maxWidth);
        var look = GetComponentInChildren<SpriteRenderer>();
        string layer = look != null ? look.sortingLayerName : "Default";
        int order = (look != null ? look.sortingOrder : 0) + 50;

        root = new GameObject(name + " Health Bar").transform;
        var back = Part("Back", backColor, layer, order);
        back.localPosition = new Vector3(-width * 0.5f - border, 0f, 0f);
        back.localScale = new Vector3(width + border * 2f, height + border * 2f, 1f);
        chip = Part("Chip", chipColor, layer, order + 1);
        fill = Part("Fill", fillColor, layer, order + 2);
        chip.localPosition = fill.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
        parts = root.GetComponentsInChildren<SpriteRenderer>();
        SetAlpha(0f);
        Place();
    }

    private Transform Part(string partName, Color color, string layer, int order)
    {
        var sr = new GameObject(partName).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(root, false);
        sr.sprite = pixel;
        if (unlit != null) sr.sharedMaterial = unlit;
        sr.color = color;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr.transform;
    }

    private void OnDamaged(int amount, Vector2 push)
    {
        visibleFor = showTime;
        chipWait = chipDelay;
    }

    private void OnDied()
    {
        // Show the last hit emptying it, then fade
        visibleFor = 0.35f;
        chipWait = 0f;
    }

    private void LateUpdate()
    {
        if (root == null) return;
        float target = health.Max > 0 ? Mathf.Clamp01((float)health.Current / health.Max) : 0f;
        shown = Mathf.MoveTowards(shown, target, fillSpeed * Time.deltaTime);
        if (chipWait > 0f) chipWait -= Time.deltaTime;
        else shownChip = Mathf.MoveTowards(shownChip, shown, chipSpeed * Time.deltaTime);
        if (shownChip < shown) shownChip = shown;

        fill.localScale = new Vector3(width * shown, height, 1f);
        chip.localScale = new Vector3(width * shownChip, height, 1f);

        visibleFor -= Time.deltaTime;
        alpha = Mathf.MoveTowards(alpha, visibleFor > 0f ? 1f : 0f, fadeSpeed * Time.deltaTime);
        SetAlpha(alpha);
        Place();
    }

    private void Place()
    {
        Vector3 at = body != null ? new Vector3(body.bounds.center.x, body.bounds.max.y + gapAboveHead, 0f)
                                  : transform.position + Vector3.up * 1.5f;
        root.position = at;
    }

    private void SetAlpha(float a)
    {
        foreach (var sr in parts)
        {
            var c = sr.color;
            c.a = (sr.transform == fill ? fillColor.a : sr.transform == chip ? chipColor.a : backColor.a) * a;
            sr.color = c;
        }
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }
        if (root != null) Destroy(root.gameObject);
    }
}
