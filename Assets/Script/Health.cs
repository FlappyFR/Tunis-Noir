using System;
using UnityEngine;

/// <summary>
/// Points de vie. Utilisable sur n'importe quel personnage (passants, et plus tard le joueur).
/// Les autres scripts appellent TakeDamage ; ceux qui veulent réagir écoutent Damaged et Died.
/// </summary>
public class Health : MonoBehaviour
{
    [Tooltip("Points de vie maximum.")]
    [SerializeField] private float maxHealth = 100f;

    public float Max => maxHealth;
    public float Current { get; private set; }
    /// <summary>Vie entre 0 et 1.</summary>
    public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
    public bool IsDead { get; private set; }
    /// <summary>Moment du dernier dégât reçu (Time.time).</summary>
    public float LastDamageTime { get; private set; } = float.NegativeInfinity;

    /// <summary>Appelé à chaque dégât, avec la quantité perdue.</summary>
    public event Action<float> Damaged;
    /// <summary>Appelé une seule fois, quand la vie tombe à 0.</summary>
    public event Action Died;

    private void Awake() => Current = maxHealth;

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;

        Current = Mathf.Max(0f, Current - amount);
        LastDamageTime = Time.time;
        Damaged?.Invoke(amount);

        if (Current <= 0f)
        {
            IsDead = true;
            Died?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;
        Current = Mathf.Min(maxHealth, Current + amount);
    }
}
