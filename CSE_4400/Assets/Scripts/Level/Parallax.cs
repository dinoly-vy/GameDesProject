using UnityEngine;

// Background layer that trails the camera: 0 = moves with the world, 1 = glued to the camera.
public class Parallax : MonoBehaviour
{
    // How much of the camera's movement this layer follows (farther layers use higher values)
    [SerializeField, Range(0f, 1f)] private float factor = 0.5f;
    // Follow the camera's vertical movement by a different amount (e.g. near 1 so a forest backdrop stays framed)
    [SerializeField] private bool separateVertical;
    [SerializeField, Range(0f, 1f)] private float verticalFactor = 0.9f;

    // The camera's Transform, kept as a live reference so its position is always current
    private Transform cam;

    // Snapshots of where this layer and the camera were when the level started
    private Vector3 startPos, camStart;

    // Find the camera and record both starting positions
    private void Start()
    {
        cam = Camera.main.transform;
        startPos = transform.position;
        camStart = cam.position;
    }

    // After the camera has moved this frame, shift the layer by a fraction of the camera's travel
    private void LateUpdate()
    {
        // How far the camera has moved since the start
        Vector3 delta = cam.position - camStart;

        // Follow that movement by factor on X and Y; Z stays put
        float fy = separateVertical ? verticalFactor : factor;
        transform.position = startPos + new Vector3(delta.x * factor, delta.y * fy, 0f);
    }
}
