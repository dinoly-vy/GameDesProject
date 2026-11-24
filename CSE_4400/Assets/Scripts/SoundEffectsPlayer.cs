using UnityEngine;

public class SoundEffectsPlayer : MonoBehaviour
{
public AudioSource src;
public AudioClip startButtonClick, quitButtonClick;

    
    public void StartButton()
    {
       src.clip = startButtonClick; 
       src.Play();
    }

    public void QuitButton()
    {
        src.clip = quitButtonClick;
        src.Play();
    }
}
