using UnityEngine;

// Main menu button clicks, played through the SoundManager so they carry on while the next scene loads
public class SoundEffectsPlayer : MonoBehaviour
{
    public AudioClip startButtonClick, quitButtonClick;

    public void StartButton()
    {
        if (SoundManager.instance != null) SoundManager.instance.PlaySFX(startButtonClick);
    }

    public void QuitButton()
    {
        if (SoundManager.instance != null) SoundManager.instance.PlaySFX(quitButtonClick);
    }
}
