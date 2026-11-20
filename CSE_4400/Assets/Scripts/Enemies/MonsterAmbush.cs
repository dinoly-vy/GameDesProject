using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// The dead stay buried until the player walks in: a trigger area that raises its child monsters
// out of the ground, one after another. They rise behind the terrain, so the surface hides them.
[RequireComponent(typeof(Collider2D))]
public class MonsterAmbush : MonoBehaviour
{
    // Seconds between each monster starting to rise
    [SerializeField] private float stagger = 0.3f;
    // Seconds one monster takes to climb out
    [SerializeField] private float riseTime = 0.8f;
    // How far under the surface they start
    [SerializeField] private float riseDepth = 1.6f;
    // Sorting order while rising: behind all terrain, in front of the trees
    [SerializeField] private int buriedOrder = -45;

    private bool triggered;

    private void Awake()
    {
        foreach (Transform child in transform) child.gameObject.SetActive(false);
    }

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered || !other.CompareTag("Player")) return;
        triggered = true;
        StartCoroutine(Raise());
    }

    private IEnumerator Raise()
    {
        foreach (Transform child in transform)
        {
            StartCoroutine(Rise(child));
            yield return new WaitForSeconds(stagger);
        }
    }

    // Slides one monster up through the ground, then hands it over to its own script
    private IEnumerator Rise(Transform monster)
    {
        var rb = monster.GetComponent<Rigidbody2D>();
        var brain = monster.GetComponent<MonsterController>();
        var group = monster.GetComponent<SortingGroup>();
        Vector3 end = monster.position;
        Vector3 start = end + Vector3.down * riseDepth;
        int order = group.sortingOrder;

        monster.position = start;
        group.sortingOrder = buriedOrder;
        monster.gameObject.SetActive(true);
        // Awake has run; hold it still until it's out
        brain.enabled = false;
        rb.simulated = false;

        for (float t = 0f; t < riseTime; t += Time.deltaTime)
        {
            monster.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / riseTime));
            yield return null;
        }
        monster.position = end;
        group.sortingOrder = order;
        rb.simulated = true;
        brain.enabled = true;
    }
}
