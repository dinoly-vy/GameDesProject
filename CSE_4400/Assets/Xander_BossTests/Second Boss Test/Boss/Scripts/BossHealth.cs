using System;
using UnityEngine;

public class BossHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;

    public int Current { get; private set; }
    public int Max => maxHealth;
    public bool IsDead => Current <= 0;

    public event Action<int> Damaged;
    public event Action Died;

    private void Awake()
    {
        Current = maxHealth;
    }

    public bool TakeDamage(int amount)
    {
        if (IsDead || amount <= 0) return false;

        Current = Mathf.Max(0, Current - amount);

        if (IsDead)
        {
            Died?.Invoke();
        }
        else
        {
            Damaged?.Invoke(amount);
        }

        return true;
    }

    public void ResetHealth()
    {
        Current = maxHealth;
    }
}