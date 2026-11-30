using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// A place to sit down: while the player stands in its trigger, "Press F to rest" fades in and F sits him down.
// Moving, jumping, rolling, attacking or healing stands him back up.
[RequireComponent(typeof(Collider2D))]
public class RestSpot : MonoBehaviour
{
    // The "Press F to rest" text (world-space TextMeshPro)
    [SerializeField] private TMP_Text prompt;

    // Sitting down here fills health back up
    [SerializeField] private bool restoreHealth;

    // Sitting down here refills the heal charges
    [SerializeField] private bool refillHealCharges;

    // Look only, fixed in code
    private const float promptFadeSpeed = 4f;

    private PlayerController player;
    private float promptAlpha;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        if (prompt != null) prompt.alpha = 0f;
    }

    // Remember the player while he's inside the area
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player")) player = other.GetComponent<PlayerController>();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (player != null && other.gameObject == player.gameObject) player = null;
    }

    // Show the prompt while he can sit, and sit him down on F
    private void Update()
    {
        bool canRest = player != null && player.CanRest;
        promptAlpha = Mathf.MoveTowards(promptAlpha, canRest ? 1f : 0f, promptFadeSpeed * Time.deltaTime);
        if (prompt != null) prompt.alpha = promptAlpha;

        if (canRest && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            player.Rest();
            if (restoreHealth && player.TryGetComponent(out Health health)) health.Heal(health.Max);
            if (refillHealCharges) player.RefillHealCharges();
        }
    }
}
