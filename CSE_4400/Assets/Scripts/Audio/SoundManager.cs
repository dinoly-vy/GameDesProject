using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager instance;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource musicSource;

    [Header("2D Sound Effects")]
    public AudioClip jumpSound;
    public AudioClip attack1;
    public AudioClip attack2;
    public AudioClip attack3;
    public AudioClip running;
    public AudioClip jumping;
    public AudioClip landing;
    public AudioClip death;
    public AudioClip mantling_ledge;
    public AudioClip climbing;
    public AudioClip parry;
    public AudioClip parrySuccess;
    public AudioClip rolling;
    public AudioClip takeDamage;
    public AudioClip heal;
    // Add more sound effects as needed

    private void Awake()
    // To ensure only one instance of SoundManager exists 
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void PlaySFX(AudioClip clip)
    {
        if (clip != null && sfxSource != null)
        {
            sfxSource.PlayOneShot(clip);
        }
    }

    public void PlayMusic(AudioClip musicClip)
    {
        if (musicClip == null || musicSource == null) return;
        
            //Make sure to stop any currently playing music before starting a new one
           if(musicSource.clip == musicClip && musicSource.isPlaying) return;    
            
            musicSource.clip = musicClip;
            musicSource.Play();
        
    }

    public void StopMusic()
    {
        if (musicSource != null)
        {
            musicSource.Stop();
        }
    }

}
