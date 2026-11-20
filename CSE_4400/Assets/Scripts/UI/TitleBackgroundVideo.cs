using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// Plays the looping title video on this RawImage; the still picture behind stays visible until the first frame is ready.
[RequireComponent(typeof(RawImage), typeof(VideoPlayer))]
public class TitleBackgroundVideo : MonoBehaviour
{
    // Size of the texture the video is drawn into (match the clip)
    [SerializeField] private Vector2Int textureSize = new Vector2Int(1920, 1080);

    private RawImage image;
    private VideoPlayer player;
    private RenderTexture target;

    private void Awake()
    {
        image = GetComponent<RawImage>();
        player = GetComponent<VideoPlayer>();

        // The video draws into this texture and the RawImage shows it
        target = new RenderTexture(textureSize.x, textureSize.y, 0);
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = target;
        image.texture = target;

        // Hidden until there is a real frame, so no black flash. The RawImage is also unticked in the scene:
        // with no texture yet it would draw plain white over the still picture in Edit mode.
        image.enabled = false;
        player.sendFrameReadyEvents = true;
        player.frameReady += OnFirstFrame;
    }

    private void OnFirstFrame(VideoPlayer source, long frame)
    {
        image.enabled = true;
        player.frameReady -= OnFirstFrame;
        player.sendFrameReadyEvents = false;
    }

    private void OnDestroy()
    {
        if (player != null) player.frameReady -= OnFirstFrame;
        if (target != null) target.Release();
    }
}
