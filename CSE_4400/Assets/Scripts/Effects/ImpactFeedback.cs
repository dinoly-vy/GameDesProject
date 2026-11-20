using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Makes a hit feel heavy: freezes the game for a few frames (hit-stop), shakes the camera and flashes the screen white.
// Call ImpactFeedback.Play(...) from anywhere; it creates its own helper object in the scene the first time.
public class ImpactFeedback : MonoBehaviour
{
    private static ImpactFeedback instance;
    private Image flash;
    private Coroutine stopRoutine, flashRoutine;

    // hitStop = real seconds frozen; shake = camera shake strength (world units) for shakeTime real seconds;
    // flashAlpha = how white the screen goes (0 = no flash), fading out over flashTime real seconds
    public static void Play(float hitStop, float shake, float shakeTime, float flashAlpha, float flashTime = 0.15f)
    {
        if (instance == null) instance = new GameObject("Impact Feedback").AddComponent<ImpactFeedback>();
        instance.Run(hitStop, shake, shakeTime, flashAlpha, flashTime);
    }

    private void Run(float hitStop, float shake, float shakeTime, float flashAlpha, float flashTime)
    {
        if (hitStop > 0f)
        {
            if (stopRoutine != null) StopCoroutine(stopRoutine);
            stopRoutine = StartCoroutine(HitStop(hitStop));
        }
        if (shake > 0f) CameraFollow.Shake(shake, shakeTime);
        if (flashAlpha > 0f && MakeFlash())
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash(flashAlpha, flashTime));
        }
    }

    // Freeze time, then give it back (unless the pause menu took over meanwhile)
    private IEnumerator HitStop(float seconds)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(seconds);
        if (Time.timeScale == 0f && !PauseMenu.BlocksInput) Time.timeScale = 1f;
        stopRoutine = null;
    }

    private IEnumerator Flash(float alpha, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            flash.color = new Color(1f, 1f, 1f, alpha * (1f - t / seconds));
            yield return null;
        }
        flash.color = Color.clear;
        flashRoutine = null;
    }

    // A full-screen white image on the HUD canvas, under the bars and menus
    private bool MakeFlash()
    {
        if (flash != null) return true;
        var hud = FindFirstObjectByType<PlayerHUD>();
        var canvas = hud != null ? hud.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
        if (canvas == null) return false;

        var go = new GameObject("Impact Flash", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetSiblingIndex(0);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        flash = go.AddComponent<Image>();
        flash.raycastTarget = false;
        flash.color = Color.clear;
        return true;
    }
}
