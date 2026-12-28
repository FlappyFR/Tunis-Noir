using UnityEngine;

/// <summary>Un objet laissé par terre : il s'en va au bout d'une minute, quand le joueur ne le voit pas.</summary>
[AddComponentMenu("")]
public class ObjetOublie : MonoBehaviour
{
    public float apres = 60f;
    private float prochain;
    private void Start() => prochain = Time.time + apres;
    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1f;
        if (!PedestrianSpawner.VuParLeJoueur(transform.position, transform)) Destroy(gameObject);
    }
}
