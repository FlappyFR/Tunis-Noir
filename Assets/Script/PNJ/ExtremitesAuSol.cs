using UnityEngine;

/// <summary>
/// À terre, les pieds et les mains plient au lieu de passer sous le sol : la cheville ou le poignet tourne juste assez.
/// Sert pendant la chute animée, au sol et au relevé. Quand le corps est physique, seules les mains en ont besoin (elles n'ont pas de collider).
/// </summary>
[DefaultExecutionOrder(63)] // après l'IK et AdoucirMembres
[RequireComponent(typeof(CorpsPNJ))]
[DisallowMultipleComponent]
public class ExtremitesAuSol : MonoBehaviour
{
    [Tooltip("Angle maximum de la cheville et du poignet, en degrés.")] [SerializeField] private float angleMaximum = 75f;
    [Tooltip("Hauteur du bout du pied et du bout des doigts au-dessus du sol, en mètres.")] [SerializeField] private Vector2 hauteur = new Vector2(0.022f, 0.028f);

    private CorpsPNJ corps;
    private readonly Quaternion[] depart = new Quaternion[2];
    private bool retenu;

    private void Awake() => corps = GetComponent<CorpsPNJ>();

    private void LateUpdate()
    {
        if (corps.Debout || !corps.Proche || !corps.Squelette.Valide) { retenu = false; return; }
        var s = corps.Squelette;
        bool physique = corps.Ragdoll.IsRagdoll;
        if (!physique) ReleverLaTete(s);
        for (int c = 0; c < 2; c++)
        {
            var bras = s.Bras[c];
            // La physique ne remet pas cet os en place : on repart toujours de la pose du début
            if (physique) { if (!retenu) depart[c] = bras.bas.localRotation; else bras.bas.localRotation = depart[c]; }
            var jambe = s.Jambes[c];
            if (!physique)
            {
                // Une animation raccordée à une pose au sol peut passer dessous : coude, poignet, genou et cheville restent au-dessus
                Relever(bras.haut.parent, bras.haut, 0.045f); // l'épaule
                Relever(bras.haut, bras.milieu, 0.062f);
                Relever(bras.milieu, bras.bas, 0.04f);
                Relever(jambe.haut, jambe.milieu, 0.07f);
                Relever(jambe.milieu, jambe.bas, 0.085f);
                if (jambe.pointe != null) Corriger(jambe, true);
            }
            else if (jambe.pointe != null && corps.Ragdoll.TempsDePhysique < 0.35f) Corriger(jambe, true); // le relais : les jambes reviennent dans leurs limites
            if (bras.pointe != null) { Corriger(bras, false); ReleverLePouce(s, c); PlierContreLeMur(bras); }
        }
        if (!corps.EnChute && !physique) SEcarterDuMur(s); else ecarte = 0f; // couché, ou en train de se relever
        // en dernier : relever un coude peut l'approcher du mur
        retenu = physique;
    }

    // La main posée sur la tranche : elle roule un peu, et le pouce ne s'enfonce pas dans le sol
    private void ReleverLePouce(Squelette s, int c)
    {
        if (pouces[c] == null) pouces[c] = s.Animator.GetBoneTransform(c == 0 ? HumanBodyBones.LeftThumbDistal : HumanBodyBones.RightThumbDistal);
        var m = s.Bras[c];
        if (pouces[c] == null) return;
        Vector3 a = m.bas.position, p = pouces[c].position, axe = (m.pointe.position - a).normalized, pied = a + axe * Vector3.Dot(p - a, axe), d = p - pied;
        float l = d.magnitude;
        if (l < 0.015f || !corps.Sol(new Vector3(p.x, Mathf.Max(p.y, a.y), p.z), out float y, out _) || y - a.y > 0.4f || p.y >= y + 0.018f) return;
        // Des deux façons de rouler, celle qui remonte le pouce
        float angle = 0f, mieux = p.y;
        for (int i = -8; i <= 8; i++)
        {
            float h = pied.y + (Quaternion.AngleAxis(i * 10f, axe) * d).y;
            if (h >= y + 0.018f ? mieux < y + 0.018f || Mathf.Abs(i * 10f) < Mathf.Abs(angle) : h > mieux) (angle, mieux) = (i * 10f, h);
        }
        m.bas.rotation = Quaternion.AngleAxis(angle, axe) * m.bas.rotation;
    }
    private readonly Transform[] pouces = new Transform[2];

    // Une main lancée contre un mur : le poignet plie et les doigts glissent dessus, au lieu d'y entrer
    private void PlierContreLeMur(Squelette.Membre m)
    {
        Vector3 a = m.bas.position, d = m.pointe.position - a;
        float l = d.magnitude + 0.05f; // les doigts dépassent de leur dernier os
        if (l < 0.08f) return;
        d.Normalize();
        // Le rayon part de l'avant-bras : le poignet peut déjà toucher
        Vector3 de = Vector3.MoveTowards(a, m.milieu.position, 0.12f);
        if (!corps.Moteur.Rayon(de, (a + d * l - de).normalized, Vector3.Distance(de, a + d * l) + 0.02f, out var mur) || Mathf.Abs(mur.normal.y) > 0.5f) return;
        float k = Mathf.Clamp((Vector3.Dot(a - mur.point, mur.normal) - 0.02f) / l, -0.6f, 1f);
        if (-Vector3.Dot(d, mur.normal) <= k) return;
        Vector3 long_ = Vector3.ProjectOnPlane(d, mur.normal);
        if (long_.sqrMagnitude < 0.001f) long_ = Vector3.up;
        Quaternion r = Quaternion.FromToRotation(d, long_.normalized * Mathf.Sqrt(1f - k * k) - mur.normal * k);
        m.bas.rotation = Quaternion.RotateTowards(Quaternion.identity, r, angleMaximum) * m.bas.rotation;
    }

    // Couché tout contre un mur : si la tête, un bras ou un pied y entrait, tout le corps s'en écarte
    private void SEcarterDuMur(Squelette s)
    {
        Ecarter(s.Colonne[^1].position, s.Tete.position + s.Tete.rotation * Quaternion.Inverse(s.ReposTete) * new Vector3(0f, 0.108f, 0.04f), 0.13f);
        for (int c = 0; c < 2; c++)
        {
            if (s.Jambes[c].pointe != null) Ecarter(s.Jambes[c].milieu.position, s.Jambes[c].pointe.position, 0.08f);
            Ecarter(s.Colonne[^1].position, s.Bras[c].milieu.position, 0.07f);
            Ecarter(s.Bras[c].milieu.position, s.Bras[c].bas.position, 0.06f);
        }
    }

    private void Ecarter(Vector3 a, Vector3 bout, float rayon)
    {
        Vector3 v = bout - a;
        float l = v.magnitude;
        if (l < 0.05f || ecarte > 0.8f || !corps.Moteur.Rayon(a, v / l, l + rayon, out var mur) || Mathf.Abs(mur.normal.y) > 0.5f) return;
        float trop = rayon - Vector3.Dot(bout - mur.point, mur.normal);
        if (trop < 0.005f) return;
        trop = Mathf.Min(trop, 0.15f);
        ecarte += trop; // coincé entre deux murs, il ne fait pas des allers-retours sans fin
        Vector3 pas = Vector3.ProjectOnPlane(mur.normal, Vector3.up).normalized * trop;
        // Couché, sa capsule est coupée : on vérifie nous-mêmes qu'il y a la place de l'autre côté
        if (corps.Moteur.Corps.enabled) corps.Moteur.AvancerAuSol(pas);
        else if (!corps.Moteur.Rayon(corps.Squelette.Bassin.position + Vector3.up * 0.05f, mur.normal, 0.2f + trop, out _)) transform.position += pas;
    }
    private float ecarte;

    // Le crâne : le sommet et l'arrière de la tête restent au-dessus du sol
    private void ReleverLaTete(Squelette s)
    {
        Transform pivot = s.Cou != null ? s.Cou : s.Tete;
        const float rayon = 0.125f;
        Vector3 centre = s.Tete.position + s.Tete.rotation * Quaternion.Inverse(s.ReposTete) * new Vector3(0f, 0.108f, 0.04f), d = centre - pivot.position;
        float l = d.magnitude;
        if (l < 0.03f || !corps.Sol(centre, out float y, out _) || centre.y >= y + rayon || y - centre.y > 0.3f) return;
        d /= l;
        float voulu = Mathf.Asin(Mathf.Clamp((y + rayon - pivot.position.y) / l, -1f, 1f)), actuel = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
        Vector3 plat = Vector3.ProjectOnPlane(d, Vector3.up);
        if (plat.sqrMagnitude < 0.0005f) return;
        pivot.rotation = Quaternion.AngleAxis(Mathf.Min(40f, (voulu - actuel) * Mathf.Rad2Deg), Vector3.Cross(plat, Vector3.up).normalized) * pivot.rotation;
    }

    // Tourne cet os juste assez pour que le suivant soit à cette hauteur du sol
    private void Relever(Transform os, Transform suivant, float marge)
    {
        Vector3 a = os.position, d = suivant.position - a;
        float l = d.magnitude;
        if (l < 0.05f || !corps.Sol(new Vector3(suivant.position.x, Mathf.Max(suivant.position.y, a.y), suivant.position.z), out float y, out _) || y - a.y > 0.4f) return;
        if (suivant.position.y >= y + marge) return;
        d /= l;
        float voulu = Mathf.Asin(Mathf.Clamp((y + marge - a.y) / l, -1f, 1f)), actuel = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
        Vector3 plat = Vector3.ProjectOnPlane(d, Vector3.up);
        if (plat.sqrMagnitude < 0.0005f) return;
        os.rotation = Quaternion.AngleAxis((voulu - actuel) * Mathf.Rad2Deg, Vector3.Cross(plat, Vector3.up).normalized) * os.rotation;
    }

    private void Corriger(Squelette.Membre m, bool pied)
    {
        Vector3 a = m.bas.position, d = m.pointe.position - a;
        float long_ = d.magnitude + (pied ? 0.06f : 0.02f), marge = pied ? hauteur.x : hauteur.y;
        if (long_ < 0.03f || a.y - transform.position.y > 1f) return;
        d.Normalize();
        Vector3 bout = a + d * long_;
        if (!corps.Sol(new Vector3(bout.x, Mathf.Max(bout.y, a.y), bout.z), out float y, out _) || y - a.y > 0.4f) return;
        float manque = y + marge - bout.y;
        if (manque <= 0f) return;
        // Le bout remonte à la hauteur du sol en tournant autour de l'articulation
        float voulu = Mathf.Asin(Mathf.Clamp((y + marge - a.y) / long_, -1f, 1f)), actuel = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
        Vector3 plat = Vector3.ProjectOnPlane(d, Vector3.up), axe = Vector3.Cross(plat.sqrMagnitude > 0.002f ? plat : Vector3.ProjectOnPlane(a - m.milieu.position, Vector3.up), Vector3.up).normalized;
        if (axe == Vector3.zero) return;
        m.bas.rotation = Quaternion.AngleAxis(Mathf.Min(angleMaximum, (voulu - actuel) * Mathf.Rad2Deg), axe) * m.bas.rotation;
    }
}
