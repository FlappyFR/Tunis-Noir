using UnityEngine;

/// <summary>Le bord d'un obstacle ou d'un vide, mesuré dans le décor.</summary>
public struct Bord
{
    public bool trouve;
    /// <summary>Sur l'arête, en face du personnage.</summary>
    public Vector3 point;
    /// <summary>Horizontale, perpendiculaire à l'arête : du mur vers le vide.</summary>
    public Vector3 normale;
    /// <summary>Hauteur de l'arête au-dessus des pieds (négative : l'arête est plus bas).</summary>
    public float hauteur;
    /// <summary>Profondeur du dessus, en mètres (1,5 au maximum).</summary>
    public float epaisseur;
    /// <summary>Profondeur du vide devant l'arête (vide seulement).</summary>
    public float vide;
    /// <summary>Il y a la place de se tenir debout, ou seulement accroupi, sur le dessus.</summary>
    public bool debout, accroupi;
    /// <summary>De l'autre côté d'un obstacle mince : sol où il retombe, et place pour lui.</summary>
    public Vector3 derriere;
    public bool placeDerriere;
    /// <summary>De l'eau à moins de 1 m sous l'arête.</summary>
    public bool eau;
    /// <summary>Hauteur de cette eau dans le monde.</summary>
    public float surface;
    public Collider objet;
    /// <summary>Le long de l'arête, vers la droite d'un personnage qui regarde le mur.</summary>
    public Vector3 Droite => Vector3.Cross(Vector3.up, -normale);
}

/// <summary>
/// Mesure ce qu'il y a devant le personnage : hauteur, épaisseur et place d'un obstacle, profondeur d'un vide, bord à portée en l'air
/// (docs/DEPLACEMENT.md, partie 4). Ne décide de rien et ne déplace rien.
/// </summary>
[RequireComponent(typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class DetecteurObstacle : MonoBehaviour
{
    [Header("Obstacle devant")]
    [Tooltip("Distance de mesure, en mètres. En sprint, la deuxième valeur.")] [SerializeField] private float portee = 0.8f;
    [SerializeField] private float porteeSprint = 1.5f;
    [Tooltip("Hauteur d'où part le rayon vers le bas.")] [SerializeField] private float hauteurDeMesure = 2.6f;
    [Tooltip("Rien trouvé : deuxième mesure depuis plus haut, pour un mur où il faut poser un pied.")] [SerializeField] private float hauteurDuMur = 3.6f;
    [Tooltip("Angle maximal entre le regard du corps et le mur, en degrés.")] public float angleMaximum = 60f;

    [Header("Vide devant")]
    [Tooltip("Distance devant les pieds où l'on cherche le vide.")] public float distanceDuVide = 0.35f;
    [Tooltip("Vide le plus profond mesuré.")] [SerializeField] private float videMaximum = 40f;

    /// <summary>Dernier obstacle mesuré (panneau de test).</summary>
    public Bord Dernier { get; private set; }
    /// <summary>Dernier vide mesuré (panneau de test).</summary>
    public Bord DernierVide { get; private set; }

    private MoteurDeplacement moteur;
    private static readonly float[] niveaux = { 0.3f, 0.65f, 1f, 1.3f, 1.6f, 1.95f, 2.3f };

    private void Awake() => moteur = GetComponent<MoteurDeplacement>();

    // ------------------------------------------------------------------
    // Obstacle devant les pieds
    // ------------------------------------------------------------------

    /// <summary>Obstacle devant le personnage, dans cette direction. Faux s'il n'y a rien sur quoi grimper.</summary>
    public bool Mesurer(Vector3 direction, out Bord bord) => Mesurer(direction, moteur.VitesseSol > 5f ? porteeSprint : portee, out bord);

    public bool Mesurer(Vector3 direction, float distance, out Bord bord)
    {
        bord = default;
        Dernier = default;
        Vector3 pieds = transform.position;
        // La surface la plus proche, à plusieurs hauteurs
        RaycastHit mur = default;
        float pres = float.PositiveInfinity;
        foreach (float h in niveaux)
        {
            if (h > 0.3f && Mathf.Abs(h - 1f) > 0.01f && Mathf.Abs(h - 1.6f) > 0.01f && pres < float.PositiveInfinity) continue; // hauteurs en plus : seulement pour une barre ou un rebord isolé
            if (!moteur.Rayon(pieds + Vector3.up * h, direction, distance, out var t) || t.distance >= pres || Mathf.Abs(t.normal.y) > 0.5f || !Grimpable(t.collider)) continue;
            pres = t.distance;
            mur = t;
        }
        if (pres == float.PositiveInfinity) return false;
        Vector3 normale = new Vector3(mur.normal.x, 0f, mur.normal.z).normalized;
        if (Vector3.Angle(direction, -normale) > angleMaximum) return false;
        if (!Arete(mur.point, normale, pieds.y, hauteurDeMesure, out bord) && !Arete(mur.point, normale, pieds.y, hauteurDuMur, out bord)) return false;
        bord.objet = mur.collider;
        MesurerLeDessus(ref bord);
        Dernier = bord;
        return true;
    }

    // Trouve l'arête au-dessus d'un point du mur : hauteur par un rayon vers le bas, face exacte par un rayon horizontal
    private bool Arete(Vector3 surLeMur, Vector3 normale, float solY, float maximum, out Bord bord)
    {
        bord = default;
        foreach (float derriere in new[] { 0.2f, 0.06f }) // 20 cm derrière la face ; un rebord étroit : 6 cm
        {
            Vector3 dessus = new Vector3(surLeMur.x, solY + maximum, surLeMur.z) - normale * derriere;
            float bas = surLeMur.y - solY;
            if (!moteur.Rayon(dessus, Vector3.down, maximum - Mathf.Max(0.02f, bas) + 0.05f, out var t) || t.normal.y < 0.7f || !Grimpable(t.collider)) continue;
            if (!Preciser(t.point.y, surLeMur, normale, out bord)) continue;
            bord.hauteur = bord.point.y - solY;
            return true;
        }
        return false;
    }

    // La face juste sous le dessus trouvé, et rien juste au-dessus : c'est un vrai bord
    private bool Preciser(float y, Vector3 surLeMur, Vector3 normale, out Bord bord)
    {
        bord = default;
        Vector3 devant = new Vector3(surLeMur.x, y, surLeMur.z) + normale * 0.5f;
        if (!moteur.Rayon(devant + Vector3.down * 0.03f, -normale, 0.9f, out var face) || Mathf.Abs(face.normal.y) > 0.6f) return false;
        if (moteur.Rayon(devant + Vector3.up * 0.06f, -normale, face.distance + 0.1f, out _)) return false;
        bord.normale = new Vector3(face.normal.x, 0f, face.normal.z).normalized;
        if (Vector3.Angle(bord.normale, normale) > 50f) return false;
        // Hauteur exacte à l'arête, 3 cm derrière la face
        Vector3 arete = new Vector3(face.point.x, y, face.point.z);
        bord.point = moteur.Rayon(arete - bord.normale * 0.03f + Vector3.up * 0.15f, Vector3.down, 0.3f, out var h) ? new Vector3(face.point.x, h.point.y, face.point.z) : arete;
        bord.objet = face.collider;
        return bord.trouve = true;
    }

    private void MesurerLeDessus(ref Bord bord)
    {
        Vector3 vers = -bord.normale;
        // Épaisseur : jusqu'où le dessus reste plat
        bord.epaisseur = 0f;
        for (float d = 0.1f; d <= 1.51f; d += 0.1f)
        {
            if (!moteur.Rayon(bord.point + vers * d + Vector3.up * 0.4f, Vector3.down, 0.75f, out var t) || Mathf.Abs(t.point.y - bord.point.y) > 0.32f) break;
            bord.epaisseur = d;
        }
        if (bord.epaisseur < 0.6f && moteur.Rayon(bord.point + vers * (bord.epaisseur + 0.5f) + Vector3.down * 0.04f, -vers, 0.6f, out var dos))
            bord.epaisseur = Vector3.Dot(dos.point - bord.point, vers); // face arrière exacte
        // Place sur le dessus
        Vector3 dessus = bord.point + vers * 0.36f;
        bord.debout = moteur.PlaceLibre(dessus, moteur.Reglages.hauteurDebout);
        bord.accroupi = bord.debout || moteur.PlaceLibre(dessus, moteur.Reglages.hauteurAccroupi);
        // Derrière un obstacle mince : le sol où il retombe
        if (bord.epaisseur >= 0.6f) return;
        Vector3 loin = bord.point + vers * (bord.epaisseur + 0.5f);
        bord.derriere = loin + Vector3.down * (bord.hauteur + 30f);
        if (moteur.Rayon(loin + Vector3.up * 0.3f, Vector3.down, 30f, out var sol)) bord.derriere = sol.point;
        bord.placeDerriere = moteur.PlaceLibre(new Vector3(loin.x, Mathf.Max(bord.derriere.y, bord.point.y - 1f), loin.z), moteur.Reglages.hauteurAccroupi)
                             && !moteur.Rayon(bord.point + bord.normale * 0.1f + Vector3.up * 0.45f, vers, bord.epaisseur + 0.7f, out _);
    }

    // On ne grimpe pas sur une personne, une porte battante ou un objet qui bougerait
    private static bool Grimpable(Collider c)
    {
        if (c is CharacterController) return false;
        var corps = c.attachedRigidbody;
        if (corps != null && !corps.isKinematic && (corps.mass < 300f || corps.linearVelocity.sqrMagnitude > 0.25f)) return false;
        return corps != null && corps.mass >= 300f || c.GetComponentInParent<Animator>() == null;
    }

    // ------------------------------------------------------------------
    // Vide devant les pieds
    // ------------------------------------------------------------------

    /// <summary>Vide de plus de 35 cm devant les pieds, dans cette direction. Un escalier ou une pente n'en sont pas.</summary>
    public bool MesurerLeVide(Vector3 direction, out Bord bord)
    {
        bord = default;
        DernierVide = default;
        float marche = moteur.Reglages.marcheMaximum;
        Vector3 pieds = transform.position, loin = pieds + direction * distanceDuVide;
        if (moteur.Rayon(loin + Vector3.up * 0.25f, Vector3.down, 0.25f + marche + 0.02f, out _)) return false;
        // Le bord exact : un rayon horizontal, juste sous le sol, revient vers le personnage
        if (!moteur.Rayon(pieds + Vector3.up * 0.3f, Vector3.down, 0.6f, out var sol) && !moteur.Rayon(pieds - direction * 0.2f + Vector3.up * 0.3f, Vector3.down, 0.6f, out sol)) return false;
        RaycastHit face = default;
        bool trouve = false;
        foreach (float sous in new[] { 0.05f, 0.015f })
        {
            Vector3 origine = new Vector3(loin.x, sol.point.y - sous, loin.z) + direction * 0.25f;
            if (!moteur.Rayon(origine, -direction, distanceDuVide + 0.7f, out face)) continue;
            trouve = Mathf.Abs(face.normal.y) < 0.5f;
            break;
        }
        if (!trouve) return false;
        bord.normale = new Vector3(face.normal.x, 0f, face.normal.z).normalized;
        bord.point = new Vector3(face.point.x, sol.point.y, face.point.z);
        if (moteur.Rayon(bord.point - bord.normale * 0.03f + Vector3.up * 0.2f, Vector3.down, 0.4f, out var arete)) bord.point.y = arete.point.y;
        // Juste après l'arête, le sol est-il vraiment plus bas ? (dans un escalier, la marche suivante est tout près)
        Vector3 apres = bord.point + bord.normale * 0.08f + Vector3.up * 0.02f;
        bord.vide = moteur.Rayon(apres, Vector3.down, videMaximum, out var fond) ? bord.point.y - fond.point.y : videMaximum;
        if (bord.vide <= marche + 0.02f) return false;
        // Plus loin aussi : sinon c'est une simple rainure
        Vector3 plusLoin = bord.point + bord.normale * 0.45f + Vector3.up * 0.02f;
        float videLoin = moteur.Rayon(plusLoin, Vector3.down, videMaximum, out var fondLoin) ? bord.point.y - fondLoin.point.y : videMaximum;
        if (videLoin <= marche + 0.02f) return false;
        bord.vide = Mathf.Max(bord.vide, videLoin);
        // L'eau : sous l'eau, un vide ne fait pas tomber ; juste en dessous du bord, il peut s'y laisser glisser
        var eau = ZoneEau.Au(bord.point + bord.normale * 0.5f, 1f);
        if (eau != null && eau.Surface - bord.point.y > 0.5f) return false;
        bord.eau = eau != null && eau.Surface < bord.point.y && eau.Profondeur(bord.point + bord.normale * 0.5f, moteur) > 1.4f;
        if (bord.eau) bord.surface = eau.Surface;
        bord.hauteur = bord.point.y - pieds.y;
        bord.objet = face.collider;
        bord.trouve = true;
        DernierVide = bord;
        return true;
    }

    // ------------------------------------------------------------------
    // Bord à portée, en l'air
    // ------------------------------------------------------------------

    /// <summary>Bord devant le corps en vol, à moins de « distance ». La hauteur est comptée depuis les pieds.</summary>
    public bool MesurerEnLAir(Vector3 direction, float distance, float hauteurMaximum, out Bord bord)
    {
        bord = default;
        Vector3 pieds = transform.position;
        RaycastHit mur = default;
        float pres = float.PositiveInfinity;
        for (float h = 0.03f; h <= hauteurMaximum; h += 0.17f)
            if (moteur.Rayon(pieds + Vector3.up * h, direction, distance, out var t) && t.distance < pres && Mathf.Abs(t.normal.y) < 0.5f && Grimpable(t.collider)) { pres = t.distance; mur = t; }
        if (pres == float.PositiveInfinity) return false;
        Vector3 normale = new Vector3(mur.normal.x, 0f, mur.normal.z).normalized;
        if (Vector3.Angle(direction, -normale) > angleMaximum) return false;
        // Au moins 10 cm de profondeur pour les doigts
        Vector3 dessus = new Vector3(mur.point.x, pieds.y + hauteurMaximum + 0.25f, mur.point.z) - normale * 0.1f;
        if (!moteur.Rayon(dessus, Vector3.down, hauteurMaximum + 0.24f, out var haut) || haut.normal.y < 0.7f || !Grimpable(haut.collider)) return false;
        if (!Preciser(haut.point.y, mur.point, normale, out bord)) return false;
        bord.hauteur = bord.point.y - pieds.y;
        MesurerLeDessus(ref bord);
        return true;
    }

    // ------------------------------------------------------------------
    // Une main sur le bord
    // ------------------------------------------------------------------

    /// <summary>
    /// Place exacte d'une main sur l'arête, à « cote » mètres sur la droite de bord.point. Si le bord est absent ou occupé ici,
    /// la main glisse vers l'intérieur. Faux s'il n'y a rien à tenir.
    /// </summary>
    public bool Main(in Bord bord, float cote, out Vector3 point)
    {
        point = bord.point + bord.Droite * cote;
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = bord.point + bord.Droite * (cote * (1f - i * 0.2f));
            if (!moteur.Rayon(p + bord.normale * 0.3f + Vector3.down * 0.03f, -bord.normale, 0.6f, out var face) || Mathf.Abs(face.normal.y) > 0.6f) continue;
            Vector3 surArete = new Vector3(face.point.x, p.y, face.point.z);
            if (!moteur.Rayon(surArete - bord.normale * 0.03f + Vector3.up * 0.12f, Vector3.down, 0.25f, out var dessus) || dessus.normal.y < 0.6f) continue;
            if (Mathf.Abs(dessus.point.y - bord.point.y) > 0.1f) continue;
            point = new Vector3(face.point.x, dessus.point.y, face.point.z);
            return true;
        }
        return false;
    }

    /// <summary>L'arête continue-t-elle ici (à « cote » mètres sur la droite), et y a-t-il la place d'y passer suspendu ?</summary>
    public bool Suite(in Bord bord, float cote, out Bord ici)
    {
        ici = bord;
        Vector3 p = bord.point + bord.Droite * cote;
        if (!moteur.Rayon(p + bord.normale * 0.35f + Vector3.down * 0.03f, -bord.normale, 0.7f, out var face) || Mathf.Abs(face.normal.y) > 0.5f) return false;
        Vector3 n = new Vector3(face.normal.x, 0f, face.normal.z).normalized;
        if (Vector3.Angle(n, bord.normale) > 40f) return false;
        if (!moteur.Rayon(new Vector3(face.point.x, p.y + 0.15f, face.point.z) - n * 0.04f, Vector3.down, 0.3f, out var dessus) || dessus.normal.y < 0.6f || Mathf.Abs(dessus.point.y - bord.point.y) > 0.08f) return false;
        ici.point = new Vector3(face.point.x, dessus.point.y, face.point.z);
        ici.normale = n;
        MesurerLeDessus(ref ici);
        return true;
    }
}
