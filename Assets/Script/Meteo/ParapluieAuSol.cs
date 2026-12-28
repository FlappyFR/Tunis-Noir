using UnityEngine;

/// <summary>Un parapluie par terre : lâché, oublié ou cassé. Ouvert, il se couche sur le bord de sa toile, et un grand vent le pousse. Celui du joueur se ramasse.</summary>
[AddComponentMenu("")]
[RequireComponent(typeof(ModeleParapluie))]
public class ParapluieAuSol : MonoBehaviour
{
    private ModeleParapluie modele;
    private Vector3 vitesse;
    private Quaternion couche;
    private float sol, haut;
    private bool pose;
    public ModeleParapluie Modele => modele;
    /// <summary>Il ne bouge plus (essais).</summary>
    public bool Pose => pose;

    public static ParapluieAuSol Poser(int couleur, Vector3 place, Quaternion sens, Vector3 elan, float ouverture, float retour, float sol)
    {
        var m = ModeleParapluie.Creer(couleur);
        var p = m.gameObject.AddComponent<ParapluieAuSol>();
        p.modele = m; m.Former(ouverture > 0.5f ? 1f : 0f, retour);
        m.transform.SetPositionAndRotation(place, sens);
        p.vitesse = Vector3.ProjectOnPlane(elan, Vector3.up) * 0.5f;
        p.sol = Physics.Raycast(place + Vector3.up * 0.3f, Vector3.down, out var h, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.collider is not CharacterController ? h.point.y : sol;
        // Couché sur le côté : le bord de la toile et le bout du manche touchent le sol
        Vector3 vers = Vector3.ProjectOnPlane(sens * Vector3.up, Vector3.up); vers = vers.sqrMagnitude > 0.001f ? vers.normalized : sens * Vector3.right;
        bool ouvert = m.Ouverture > 0.5f;
        float penche = ouvert ? 58f : 90f;
        p.couche = Quaternion.AngleAxis(penche, Vector3.Cross(Vector3.up, vers)) * Quaternion.Euler(0f, sens.eulerAngles.y, 0f);
        p.haut = ouvert ? 0.10f : 0.022f;
        return p;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector3 p = transform.position;
        bool ouvert = modele.Ouverture > 0.5f;
        if (p.y > sol + haut || !pose)
        {
            // La toile freine sa chute
            vitesse = new Vector3(vitesse.x, Mathf.Max(ouvert ? -1.6f : -9f, vitesse.y - 9.81f * dt), vitesse.z) - new Vector3(vitesse.x, 0f, vitesse.z) * (2f * dt);
            p += vitesse * dt;
            if (p.y <= sol + haut) { p.y = sol + haut; pose = Quaternion.Angle(transform.rotation, couche) < 3f; vitesse.y = 0f; }
            transform.SetPositionAndRotation(p, Quaternion.RotateTowards(transform.rotation, couche, 260f * dt));
            return;
        }
        if (!ouvert || VentMeteo.Force < 35f || !OeilDuJoueur.Pres(p, 40f)) return;
        // Le vent le traîne, jusqu'au premier mur
        Vector3 pas = VentMeteo.Souffle * (0.05f * dt);
        if (Physics.Raycast(p + Vector3.up * 0.25f, pas.normalized, 0.7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        if (!Physics.Raycast(p + pas + Vector3.up * 0.5f, Vector3.down, out var h, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        sol = h.point.y; transform.position = new Vector3(p.x + pas.x, sol + haut, p.z + pas.z);
    }
}
