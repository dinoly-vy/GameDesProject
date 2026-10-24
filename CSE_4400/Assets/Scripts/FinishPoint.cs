using UnityEngine;

public class FinishPoint : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if(collision.CompareTag("Player"))
        {
            // next level
            Debug.Log(SceneController.instance);
            SceneController.instance.Nextlevel();
    
        }
    }
}
