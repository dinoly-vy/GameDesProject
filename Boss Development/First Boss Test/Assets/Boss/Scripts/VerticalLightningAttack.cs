using UnityEngine;
using System.Collections;

public class VerticalLightningAttack : MonoBehaviour
{
    public GameObject warningPrefab;
    public GameObject lightningPrefab;

    public Transform warningPoint1;
    public Transform warningPoint2;
    public Transform lightningPoint1;
    public Transform lightningPoint2;

    public float warningTime = 2f;

    public void StartLightningAttack()
    {
        StartCoroutine(LightningStrike());
    }

    IEnumerator LightningStrike()
    {
        bool useFirstPoint = Random.value < 0.5f;

        Transform warningPoint = useFirstPoint
            ? warningPoint1
            : warningPoint2;

        Transform lightningPoint = useFirstPoint
            ? lightningPoint1
            : lightningPoint2;

        GameObject warning = Instantiate(
            warningPrefab,
            warningPoint.position,
            warningPoint.rotation
        );

        yield return new WaitForSeconds(warningTime);

        Destroy(warning);

        GameObject lightning = Instantiate(
            lightningPrefab,
            lightningPoint.position,
            lightningPoint.rotation
        );

        Debug.Log("Vertical lightning spawned at: " + lightningPoint.position);
    }
}