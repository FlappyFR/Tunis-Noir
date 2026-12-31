using UnityEngine;

/// <summary>Les yeux d'un chat brillent dans les phares ou la lampe du téléphone, quand il regarde la lumière (docs/LUMIERE.md, partie 10). À poser sur sa tête, l'avant vers son museau. Aucun chat n'existe encore.</summary>
public class YeuxDeChat : MonoBehaviour
{
    public const float Portee = 25f;
    public float ecart = 0.035f;
    public bool Brillent { get; private set; }

    private void LateUpdate()
    {
        Brillent = false;
        var j = JoueurDansLaRue.Lire(); if (!j.existe || !OeilDuJoueur.Pres(transform.position, 40f)) return;
        Vector3 de, sens; var f = FeuxVehicule.DuJoueur;
        if (f != null && f.AuVolant && f.Phares) (de, sens) = (f.transform.TransformPoint(0f, 0.7f, 2f), f.transform.forward);
        else if (j.racine.TryGetComponent<Lampe>(out var l) && l.Lumiere != null && l.Lumiere.isActiveAndEnabled) (de, sens) = (l.Lumiere.transform.position, l.Lumiere.transform.forward);
        else return;
        Vector3 d = de - transform.position; float m = d.magnitude;
        if (m > Portee || Vector3.Angle(sens, -d) > 28f || Vector3.Angle(transform.forward, d) > 40f || Physics.Raycast(transform.position + transform.forward * 0.1f, d / m, m - 0.5f, ~0 & ~(1 << 2), QueryTriggerInteraction.Ignore)) return;
        Brillent = true; var c = new Color(0.55f, 1f, 0.45f) * (1.4f * (1f - m / Portee));
        for (int i = -1; i <= 1; i += 2) HalosFeux.Ajouter(transform.position + transform.right * (i * ecart), d / m, c, 0.02f, -1f);
    }
}
