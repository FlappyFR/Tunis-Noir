using UnityEngine;

/// <summary>
/// Un mort ou une personne KO ne disparaît jamais sous les yeux du joueur : seulement après 3 minutes, à plus de 40 m et hors de vue
/// (docs/ZONES_DU_CORPS.md, partie 3).
/// </summary>
[RequireComponent(typeof(EtatBlesse))]
[DisallowMultipleComponent]
public class DisparitionDesCorps : MonoBehaviour
{
    [Tooltip("Temps minimum, en secondes. 0 = il reste pour toujours, ou un autre script s'en occupe.")] [SerializeField] private float apres = 180f;
    [Tooltip("Distance minimum du joueur, en mètres.")] [SerializeField] private float loin = 40f;

    public float Apres { get => apres; set => apres = value; }

    private EtatBlesse etat;
    private float depuis = -1f, prochain;
    private static readonly Plane[] champ = new Plane[6];

    private void Awake() => etat = GetComponent<EtatBlesse>();

    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1f;
        if (!etat.HorsDeCombat || apres <= 0f) { depuis = -1f; return; }
        if (depuis < 0f) depuis = Time.time;
        if (Time.time - depuis < apres || !HorsDeVue()) return;
        Destroy(gameObject);
    }

    private bool HorsDeVue()
    {
        var oeil = OeilDuJoueur.Camera;
        if (oeil == null) return true;
        Vector3 p = etat.Corps.Squelette.Bassin.position + Vector3.up * 0.3f, d = p - oeil.transform.position;
        if (d.sqrMagnitude < loin * loin) return false;
        GeometryUtility.CalculateFrustumPlanes(oeil, champ);
        if (!GeometryUtility.TestPlanesAABB(champ, new Bounds(p, new Vector3(2.4f, 1.2f, 2.4f)))) return true;
        // Dans le champ : caché par un mur ?
        return Physics.Raycast(oeil.transform.position, d.normalized, out var t, d.magnitude - 0.6f, ~0, QueryTriggerInteraction.Ignore) && !t.collider.transform.IsChildOf(transform);
    }
}
