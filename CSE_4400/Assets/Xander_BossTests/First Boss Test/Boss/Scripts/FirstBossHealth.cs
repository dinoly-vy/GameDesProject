using UnityEngine;
using UnityEngine.UI;   

public class FirstBossHealth : MonoBehaviour
{
    public float maxHealth = 500f;

    public Image healthBarFill;

    public BossTest bossTest;
    private float currentHealth;
    private bool phaseTwoStarted = false;
    private bool phaseThreeStarted = false;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float damage)
    {
        currentHealth -= damage;
        healthBarFill.fillAmount = currentHealth / maxHealth;
        Debug.Log("Boss Health: " + currentHealth);
        if (currentHealth <= maxHealth * 0.75f && !phaseTwoStarted)
        {
            phaseTwoStarted = true;
            Debug.Log("Phase 2 Started!");
            bossTest.StartPhaseTwo();
        }

        if (currentHealth <= maxHealth * 0.50f && !phaseThreeStarted)
        {
            phaseThreeStarted = true;
            Debug.Log("Phase 3 Started!");
            bossTest.StartPhaseThree();
        }
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Debug.Log("Boss Defeated");
        }
    }
    void Update()
    {
        
    }
}
