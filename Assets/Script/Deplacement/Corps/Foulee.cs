using UnityEngine;

/// <summary>
/// Allonge ou raccourcit les pas selon la vitesse réelle : un marcheur change surtout la longueur de ses pas, un peu leur rythme.
/// Le calcul du rythme est dans AnimationCorps ; ici, on déplace chaque pied par rapport à sa hanche.
/// Appelé par PiedsIK. Désactiver ce composant coupe cette correction.
/// </summary>
[DefaultExecutionOrder(45)] // après la pose, avant l'IK des pieds
[DisallowMultipleComponent]
public class Foulee : MonoBehaviour
{
    private MoteurDeplacement moteur;
    private AnimationCorps animationCorps;
    private Squelette corps;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        animationCorps = GetComponent<AnimationCorps>();
        corps = GetComponent<Squelette>();
    }

    private void Start() { } // montre la case à cocher dans l'inspecteur

    /// <summary>Un pas mal posé : longueur du pas de chaque jambe, 1 = normale (ReactionBalle).</summary>
    public readonly float[] Mal = { 1f, 1f };

    /// <summary>Longueur des pas d'une jambe, avec la petite différence entre gauche et droite.</summary>
    public float Longueur(int cote)
    {
        if (!isActiveAndEnabled) return 1f;
        float asymetrie = corps.Reglages.asymetrie * 0.5f * (cote == 0 ? 1f : -1f);
        return Mathf.Lerp(1f, animationCorps.Foulee * (1f + asymetrie) * Mal[cote], animationCorps.PartEnMarche);
    }

    /// <summary>Déplacement à ajouter au pied que donne l'animation.</summary>
    public Vector3 Decalage(int cote, Vector3 pied)
    {
        float longueur = Longueur(cote);
        if (Mathf.Abs(longueur - 1f) < 0.001f || moteur.VitesseSol < 0.05f) return Vector3.zero;
        Vector3 sens = moteur.Vitesse.normalized;
        return sens * (Vector3.Dot(pied - corps.Jambes[cote].haut.position, sens) * (longueur - 1f));
    }

    private void LateUpdate()
    {
        if (animationCorps.PartEnMarche < 0.05f || !corps.Animator.enabled) return;
        float force = (animationCorps.Foulee - 1f) * animationCorps.PartEnMarche * 0.6f;
        if (Mathf.Abs(force) < 0.01f) return;
        // Le bassin tourne plus quand les pas sont longs ; le torse compense
        Vector3 hanches = Vector3.ProjectOnPlane(corps.Jambes[1].haut.position - corps.Jambes[0].haut.position, Vector3.up);
        float torsion = Mathf.Clamp(Vector3.SignedAngle(transform.right, hanches, Vector3.up) - animationCorps.AngleDesJambes, -20f, 20f) * force;
        corps.Bassin.rotation = Quaternion.AngleAxis(torsion, Vector3.up) * corps.Bassin.rotation;
        foreach (var os in corps.Colonne) os.rotation = Quaternion.AngleAxis(-torsion / corps.Colonne.Length, Vector3.up) * os.rotation;
        // Les bras balancent plus
        foreach (var bras in corps.Bras)
        {
            // Balancement mesuré autour de la verticale du corps, dans le plan avant-arrière
            Vector3 d = transform.InverseTransformDirection(bras.milieu.position - bras.haut.position);
            float angle = Mathf.Atan2(d.z, -d.y) * Mathf.Rad2Deg;
            bras.haut.rotation = Quaternion.AngleAxis(-Mathf.Clamp(angle, -60f, 60f) * force, transform.right) * bras.haut.rotation;
        }
    }
}
