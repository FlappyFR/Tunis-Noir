using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le vrai corps d'une personne pour les balles, découpé en zones (docs/ZONES_DU_CORPS.md, partie 2) : crâne, visage, cou, poitrine, ventre,
/// bassin, épaules, bras, avant-bras, mains, cuisses, genoux, mollets et pieds. Les organes sont trouvés ensuite par Organes.
/// Construit tout seul à partir du squelette. Si des objets ZoneCorps existent déjà dans le modèle, ce sont eux qui servent.
/// Le calcul se fait seulement quand une balle passe tout près : d'abord le corps entier, puis ses zones.
/// </summary>
[RequireComponent(typeof(Squelette))]
[DisallowMultipleComponent]
public class ZonesDuCorps : MonoBehaviour
{
    public static readonly List<ZonesDuCorps> Tous = new List<ZonesDuCorps>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Tous.Clear(); silhouettes.Clear(); }

    /// <summary>Une balle qui touche quelqu'un.</summary>
    public struct Touche
    {
        public ZonesDuCorps corps;
        public float distance;
        public Vector3 point, normale;
        /// <summary>Zone retenue, organes compris. « peau » : la forme par laquelle la balle est entrée.</summary>
        public ZoneDuCorps zone, peau;
        /// <summary>0 = gauche, 1 = droite, -1 = milieu.</summary>
        public int cote;
        public Transform os;
        /// <summary>Un bras ou une main est devant : ce que la balle touche derrière, si elle est assez forte pour traverser. Aucune = rien.</summary>
        public ZoneDuCorps derriere, peauDerriere;
        public int coteDerriere;
        public Transform osDerriere;
        public Vector3 pointDerriere;
        public Vector3 direction;
        /// <summary>L'arme qu'il tient a pris la balle.</summary>
        public bool arme;
    }

    /// <summary>Faux : les balles le traversent sans le toucher (un enfant).</summary>
    public bool Touchable { get => touchable && !(TryGetComponent<FichePNJ>(out var f) && f.Enfant); set => touchable = value; }
    private bool touchable = true;

    /// <summary>L'arme qu'il tient, du bout du canon à la crosse. Null = aucune.</summary>
    public ModeleArme ArmeTenue { get; set; }

    public IReadOnlyList<ZoneCorps> Zones => zones;
    public Squelette Squelette => corps;

    private Squelette corps;
    private Organes organes;
    private readonly List<ZoneCorps> zones = new List<ZoneCorps>(24);

    private void Awake()
    {
        corps = GetComponent<Squelette>();
        if (!TryGetComponent(out organes)) organes = gameObject.AddComponent<Organes>();
        GetComponentsInChildren(true, zones);
        if (zones.Count == 0 && corps.Valide) Construire();
    }


    private void OnEnable() => Tous.Add(this);
    private void OnDisable() => Tous.Remove(this);

    // ------------------------------------------------------------------
    // Construction, en pose T
    // ------------------------------------------------------------------

    private void Construire()
    {
        var f = ReglagesZones.ParDefaut.formes;
        var dos = corps.Colonne;
        Transform haut = dos[dos.Length - 1], cou = corps.Cou != null ? corps.Cou : corps.Tete;
        float epaules = Vector3.Distance(corps.Bras[0].haut.position, corps.Bras[1].haut.position), hanches = Vector3.Distance(corps.Jambes[0].haut.position, corps.Jambes[1].haut.position);
        Vector3 devant = Vector3.forward, enHaut = Vector3.up, droite = Vector3.right;

        // Tête : place par rapport à l'os, dans le repère du personnage debout. Chaque modèle a la sienne : elle est mesurée, dans des limites humaines.
        var silhouette = Mesurer();
        Vector3 decale = Vector3.zero;
        if (silhouette != null && silhouette.arriereDeTete < -0.03f)
        {
            decale.z = Mathf.Clamp(silhouette.arriereDeTete + f.crane.x - (f.crane.z - 0.006f), -0.04f, 0.05f);
            decale.y = Mathf.Clamp(silhouette.sommet - f.crane.x - (f.crane.y + 0.01f), -0.03f, 0.04f);
        }
        Ajouter(ZoneDuCorps.Crane, -1, corps.Tete, decale + new Vector3(0f, f.crane.y - 0.015f, f.crane.z), decale + new Vector3(0f, f.crane.y + 0.012f, f.crane.z - 0.012f), f.crane.x);
        float devantVisage = silhouette != null ? Mathf.Clamp(silhouette.devantDeTete - 0.012f - f.visage.x, f.visage.z - 0.02f, f.visage.z + 0.05f) : f.visage.z;
        Ajouter(ZoneDuCorps.Visage, -1, corps.Tete, new Vector3(0f, f.visage.y - 0.012f, devantVisage), new Vector3(0f, f.visage.y + 0.025f, devantVisage + 0.004f), f.visage.x);
        Vector3 montee = Relatif(cou, corps.Tete.position);
        Ajouter(ZoneDuCorps.Cou, -1, cou, montee * 0.2f, montee * 0.85f, f.cou);

        // Tronc : des capsules couchées, d'un flanc à l'autre. Leur épaisseur vient du modèle : un homme rond a un vrai ventre.
        float demiPoitrine = Mathf.Max(0.02f, epaules * 0.5f - f.poitrine * 0.75f), demiVentre = Mathf.Max(0.02f, epaules * 0.5f - f.ventre * 1.25f), demiBassin = Mathf.Max(0.02f, hanches * 0.5f);
        void Couchee(ZoneDuCorps z, Transform os, float part, float demi, float rayon, float avance)
        {
            if (silhouette != null)
            {
                var (dos1, ventre1, flanc) = silhouette.tronc[Mathf.Clamp(Mathf.RoundToInt(part * (Tranches - 1)), 0, Tranches - 1)];
                if (ventre1 - dos1 > 0.12f && ventre1 - dos1 < 0.6f)
                {
                    rayon = (ventre1 - dos1) * 0.48f;
                    avance = (ventre1 + dos1) * 0.5f;
                    demi = Mathf.Max(0.01f, Mathf.Min(flanc, epaules * 0.46f) - rayon); // au-delà, c'est l'épaule
                }
            }
            // Hauteur sur la ligne bassin → cou, rattachée à l'os qui la porte
            Vector3 p = Vector3.Lerp(corps.Bassin.position, cou.position, part);
            Vector3 l = Relatif(os, p) + devant * avance;
            Ajouter(z, -1, os, l - droite * demi, l + droite * demi, rayon);
        }
        Couchee(ZoneDuCorps.Poumons, haut, 0.83f, demiPoitrine, f.poitrine, 0.02f);
        Couchee(ZoneDuCorps.Poumons, haut, 0.60f, demiPoitrine * 0.95f, f.poitrine, 0.025f);
        Couchee(ZoneDuCorps.Ventre, dos[0], 0.36f, demiVentre, f.ventre, 0.02f);
        Couchee(ZoneDuCorps.Ventre, dos[0], 0.24f, demiVentre, f.ventre, 0.02f);
        Couchee(ZoneDuCorps.Bassin, corps.Bassin, 0.02f, demiBassin, f.bassin, 0f);

        for (int c = 0; c < 2; c++)
        {
            var b = corps.Bras[c];
            Vector3 v = Relatif(b.haut, b.milieu.position);
            Ajouter(ZoneDuCorps.Epaule, c, b.haut, -v * 0.02f, v * 0.12f, f.epaule);
            Ajouter(ZoneDuCorps.Bras, c, b.haut, v * 0.3f, v * 0.92f, f.bras);
            v = Relatif(b.milieu, b.bas.position);
            Ajouter(ZoneDuCorps.AvantBras, c, b.milieu, v * 0.05f, v * 0.9f, f.avantBras);
            v = b.pointe != null ? Relatif(b.bas, b.pointe.position) : v * 0.35f;
            Ajouter(ZoneDuCorps.Main, c, b.bas, v * 0.25f, v * 1.55f, f.main);
            var j = corps.Jambes[c];
            v = Relatif(j.haut, j.milieu.position);
            Ajouter(ZoneDuCorps.Cuisse, c, j.haut, v * 0.12f, v * 0.86f, f.cuisse);
            Ajouter(ZoneDuCorps.Genou, c, j.milieu, devant * 0.01f, devant * 0.01f, f.genou);
            v = Relatif(j.milieu, j.bas.position);
            Ajouter(ZoneDuCorps.Mollet, c, j.milieu, v * 0.15f, v * 0.92f, f.mollet);
            Vector3 talon = Relatif(j.bas, j.bas.TransformPoint(j.talon)) + enHaut * f.pied, pointe = j.pointe != null ? Relatif(j.bas, j.pointe.position) : talon + devant * 0.18f;
            Ajouter(ZoneDuCorps.Pied, c, j.bas, talon, new Vector3(pointe.x, talon.y, pointe.z + 0.02f), f.pied);
        }

        // De l'os vers ce point, dans le repère du personnage debout (x droite, y haut, z devant), quelle que soit la pose du moment
        Vector3 Relatif(Transform os, Vector3 point) => corps.Repos(os) * Quaternion.Inverse(os.rotation) * (point - os.position);
    }

    // La silhouette d'un modèle : pour chaque hauteur entre le bassin et le cou, où sont le dos, le ventre et les flancs (m). Mesurée une fois par modèle.
    private const int Tranches = 21;
    private class Silhouette
    {
        public readonly (float dos, float ventre, float flanc)[] tronc = new (float, float, float)[Tranches];
        public float arriereDeTete, devantDeTete, sommet; // par rapport à l'os de la tête
    }
    private static readonly Dictionary<Mesh, Silhouette> silhouettes = new Dictionary<Mesh, Silhouette>();

    private Silhouette Mesurer()
    {
        SkinnedMeshRenderer peau = null;
        foreach (var r in corps.Animator.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.sharedMesh != null && (peau == null || r.sharedMesh.vertexCount > peau.sharedMesh.vertexCount)) peau = r;
        if (peau == null) return null;
        if (silhouettes.TryGetValue(peau.sharedMesh, out var connue)) return connue;
        var resultat = new Silhouette();
        var s = resultat.tronc;
        var photo = new Mesh();
        var points = new List<Vector3>();
        Transform cou = corps.Cou != null ? corps.Cou : corps.Tete, haut = corps.Colonne[corps.Colonne.Length - 1];
        Vector3 bas = corps.Bassin.position, ligne = cou.position - bas;
        Quaternion debout = Quaternion.Inverse(haut.rotation * Quaternion.Inverse(corps.Repos(haut)));
        float longueur = ligne.magnitude;
        Quaternion tete = corps.Repos(corps.Tete) * Quaternion.Inverse(corps.Tete.rotation);
        foreach (var r in corps.Animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (r.sharedMesh == null) continue;
            r.BakeMesh(photo, true);
            photo.GetVertices(points);
            Matrix4x4 m = r.transform.localToWorldMatrix;
            foreach (var p in points)
            {
                Vector3 w = m.MultiplyPoint3x4(p), t = tete * (w - corps.Tete.position);
                if (t.y > 0.03f && t.y < 0.35f && Mathf.Abs(t.x) < 0.05f && Mathf.Abs(t.z) < 0.2f)
                {
                    resultat.arriereDeTete = Mathf.Min(resultat.arriereDeTete, t.z);
                    resultat.devantDeTete = Mathf.Max(resultat.devantDeTete, t.z);
                    resultat.sommet = Mathf.Max(resultat.sommet, t.y);
                }
                float h = Vector3.Dot(w - bas, ligne) / (longueur * longueur);
                if (h < -0.06f || h > 1.06f) continue;
                // Pas les bras, qui pendent contre le corps
                bool bras = false;
                foreach (var b in corps.Bras) bras |= Distance(w, b.haut.position, b.milieu.position) < 0.085f || Distance(w, b.milieu.position, b.bas.position) < 0.075f || Distance(w, b.bas.position, b.pointe != null ? b.pointe.position + (b.pointe.position - b.bas.position) : b.bas.position) < 0.07f;
                if (bras) continue;
                Vector3 l = debout * (w - bas - ligne * h);
                int k = Mathf.RoundToInt(h * (Tranches - 1));
                for (int i = Mathf.Max(0, k - 1); i <= Mathf.Min(Tranches - 1, k + 1); i++)
                {
                    if (Mathf.Abs(l.x) < 0.09f) { s[i].dos = Mathf.Min(s[i].dos, l.z); s[i].ventre = Mathf.Max(s[i].ventre, l.z); }
                    s[i].flanc = Mathf.Max(s[i].flanc, Mathf.Abs(l.x));
                }
            }
        }
        if (Application.isPlaying) Destroy(photo); else DestroyImmediate(photo);
        silhouettes[peau.sharedMesh] = resultat;
        return resultat;
    }

    private static float Distance(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        return Vector3.Distance(p, a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)));
    }

    private void Ajouter(ZoneDuCorps zone, int cote, Transform os, Vector3 a, Vector3 b, float rayon)
    {
        var o = new GameObject($"Zone {zone}{(cote < 0 ? "" : cote == 0 ? " G" : " D")}") { layer = 2 };
        o.transform.SetParent(os, false);
        Quaternion versOs = os.rotation * Quaternion.Inverse(corps.Repos(os));
        Vector3 axe = b - a;
        o.transform.SetPositionAndRotation(os.position + versOs * ((a + b) * 0.5f), versOs * (axe.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, axe) : Quaternion.identity));
        Vector3 e = o.transform.lossyScale;
        o.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, e.x), 1f / Mathf.Max(0.0001f, e.y), 1f / Mathf.Max(0.0001f, e.z));
        Collider forme;
        if (axe.sqrMagnitude > 1e-6f) { var c = o.AddComponent<CapsuleCollider>(); c.radius = rayon; c.height = axe.magnitude + 2f * rayon; forme = c; }
        else { var s = o.AddComponent<SphereCollider>(); s.radius = rayon; forme = s; }
        forme.isTrigger = true;
        forme.enabled = false; // aucune place dans la physique : une simple forme
        var zc = o.AddComponent<ZoneCorps>();
        (zc.zone, zc.cote, zc.os) = (zone, cote, os);
        zc.Lire();
        zones.Add(zc);
    }

    // ------------------------------------------------------------------
    // Balles
    // ------------------------------------------------------------------

    /// <summary>La première personne traversée par cette balle, sauf « sauf » (le tireur).</summary>
    public static bool Chercher(Vector3 depart, Vector3 direction, float maximum, Transform sauf, out Touche touche)
    {
        touche = default;
        float mieux = maximum;
        direction.Normalize();
        foreach (var c in Tous)
        {
            if (c == null || c.transform == sauf || !c.Touchable || c.zones.Count == 0) continue;
            // Le corps entier d'abord : une boule autour du bassin, bras tendus compris
            Vector3 centre = c.corps.Bassin.position + Vector3.up * 0.1f - depart;
            if (Vector3.Cross(direction, centre).sqrMagnitude > 1.7f || Vector3.Dot(direction, centre) < -1.4f || Vector3.Dot(direction, centre) - 1.4f > mieux) continue;
            if (!c.Analyser(depart, direction, mieux, out var t)) continue;
            mieux = t.distance;
            touche = t;
        }
        return touche.corps != null;
    }

    /// <summary>Ce que cette balle touche sur cette personne.</summary>
    public bool Analyser(Vector3 depart, Vector3 direction, float maximum, out Touche t)
    {
        t = new Touche { cote = -1, coteDerriere = -1, direction = direction };
        float premier = maximum, second = maximum;
        ZoneCorps entree = null, suite = null, gorge = null;
        Vector3 n1 = default;
        float aLaGorge = 0f;
        foreach (var z in zones)
        {
            if (z == null || !z.Traverse(depart, direction, out float d, out Vector3 n)) continue;
            if (CalculImpact.ProtegeLeTorse(z.zone))
            {
                if (d < premier) (premier, entree, n1) = (d, z, n);
            }
            else if (z.zone == ZoneDuCorps.Cou && (gorge == null || d < aLaGorge)) (gorge, aLaGorge) = (z, d);
            if (!CalculImpact.ProtegeLeTorse(z.zone) && d < second) { second = d; suite = z; if (d < premier) (premier, entree, n1) = (d, z, n); }
        }
        // L'arme qu'il tient peut prendre la balle
        if (ArmeTenue != null && ArmeTenue.isActiveAndEnabled)
        {
            Vector3 bouche = ArmeTenue.Bouche.position, crosse = ArmeTenue.Poignee.position;
            if (CorpsTouchable.Traverse(depart, direction, bouche, crosse + (bouche - crosse) * 0.1f, 0.022f, out float d, out Vector3 n) && d < premier)
            {
                t.corps = this;
                Transform tient = ArmeTenue.transform.parent;
                (t.distance, t.point, t.normale, t.arme, t.os) = (d, depart + direction * d, n, true, tient != null ? tient : corps.Bras[1].bas);
                return true;
            }
        }
        if (entree == null) return false;
        // Le tronc est rond : c'est la hauteur de l'entrée qui dit poitrine, ventre ou bassin. Au ras du col, la balle traverse la gorge.
        if (EstLeTronc(entree.zone)) entree = Etage(depart + direction * premier, gorge != null && aLaGorge - premier < 0.12f ? gorge : null, entree);
        if (suite != null && EstLeTronc(suite.zone)) suite = Etage(depart + direction * second, gorge != null && aLaGorge - second < 0.12f ? gorge : null, suite);
        t.corps = this;
        t.distance = premier;
        t.point = depart + direction * premier;
        t.normale = n1;
        t.peau = t.zone = entree.zone;
        t.cote = entree.cote;
        t.os = entree.os;
        if (CalculImpact.ProtegeLeTorse(entree.zone))
        {
            if (suite == null || second - premier > 0.8f) return true;
            t.pointDerriere = depart + direction * second;
            t.peauDerriere = suite.zone;
            t.derriere = organes.Chercher(suite.zone, t.pointDerriere, direction);
            (t.coteDerriere, t.osDerriere) = (suite.cote, suite.os);
            return true;
        }
        t.zone = organes.Chercher(entree.zone, t.point, direction);
        return true;
    }

    private static bool EstLeTronc(ZoneDuCorps z) => z is ZoneDuCorps.Poumons or ZoneDuCorps.Ventre or ZoneDuCorps.Bassin;

    // La partie du tronc à cette hauteur, entre le bassin (0) et le cou (1)
    private ZoneCorps Etage(Vector3 point, ZoneCorps gorge, ZoneCorps sinon)
    {
        Vector3 bas = corps.Bassin.position, ligne = (corps.Cou != null ? corps.Cou : corps.Tete).position - bas;
        float h = Vector3.Dot(point - bas, ligne) / ligne.sqrMagnitude;
        if (gorge != null && h > 0.92f) return gorge;
        var voulue = h > 0.47f ? ZoneDuCorps.Poumons : h > 0.1f ? ZoneDuCorps.Ventre : ZoneDuCorps.Bassin;
        if (sinon.zone == voulue) return sinon;
        foreach (var z in zones) if (z != null && z.zone == voulue) return z;
        return sinon;
    }
}
