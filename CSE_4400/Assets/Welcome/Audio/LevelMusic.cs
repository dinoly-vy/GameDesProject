using UnityEngine;

public class LevelMusic : MonoBehaviour
{
    [Header("Level Music")]
    [SerializeField] private AudioClip levelMusic;

    private void Start()
    {
        if (SoundManager.instance != null)
        {
            SoundManager.instance.PlayMusic(levelMusic);
        }
    }
}
