using UnityEngine;

/// <summary>Une douille éjectée : tinte une fois en touchant le sol, et disparaît après un moment.</summary>
[AddComponentMenu("")] // ajouté tout seul par EffetsDeTir
public class DouilleAuSol : MonoBehaviour
{
    private const float DureeAuSol = 20f;

    private AudioClip son;
    private float fin;
    private bool aSonne;

    /// <summary>La même douille peut resservir : elle repart de zéro.</summary>
    public void Relancer(AudioClip sonAuSol)
    {
        son = sonAuSol;
        fin = Time.time + DureeAuSol;
        aSonne = false;
    }

    private void Update()
    {
        if (Time.time > fin) gameObject.SetActive(false);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (aSonne) return;
        aSonne = true;
        if (son != null) AudioSource.PlayClipAtPoint(son, transform.position, 0.6f);
    }
}
