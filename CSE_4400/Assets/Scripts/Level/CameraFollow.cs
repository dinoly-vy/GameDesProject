using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    // Object to follow
    [SerializeField] private Transform target;
    // Camera offset from the target
    [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
    // Seconds to catch up to the target
    [SerializeField] private float smoothTime = 0.15f;

    // Scratch memory SmoothDamp needs between frames
    private Vector3 velocity;

    private void LateUpdate()
    {
        // Do nothing if no target is set
        if (target == null) return;

        // Calculate the target position with the offset
        Vector3 desired = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);

        // Smoothly move the camera towards that target position
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
    }
}
