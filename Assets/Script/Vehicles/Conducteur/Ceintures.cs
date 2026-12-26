using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Les sangles des deux ceintures avant : le modèle n'a que les fentes et les boucles. Une bande de tissu souple avec sa languette en métal,
/// recalculée quand elle bouge. Rangée le long du montant, elle se balance avec la voiture ; tirée, elle suit la main ;
/// attachée, elle passe sur l'épaule, la poitrine et les hanches de celui qui la porte.
/// </summary>
[DefaultExecutionOrder(140)] // après le corps, avant ReponseCaisse
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class Ceintures : MonoBehaviour
{
    [SerializeField] private float largeur = 0.046f;
    [Tooltip("Ancrage du bas, près de la portière (côté gauche ; l'autre est son miroir).")] [SerializeField] private Vector3 ancrageBas = new Vector3(-0.755f, 0.30f, -0.545f);
    [Tooltip("Où pend la languette quand la ceinture est rangée, de l'ancrage du haut à celui du bas.")] [SerializeField] private float languetteRangee = 0.13f;
    [Tooltip("Distance entre la sangle et le tissu.")] [SerializeField] private float epaisseur = 0.007f;
    [Tooltip("Temps pour se ranger toute seule, en secondes.")] [SerializeField] private float rangement = 0.75f;
    [Tooltip("Combien la sangle rangée suit les mouvements.")] [SerializeField] private float mollesse = 0.18f;

    private const int Points = 40;

    public enum EtatSangle { Rangee, Tenue, Attachee, Rentre }

    private class Sangle
    {
        public EtatSangle etat;
        public CorpsConducteur porteur;
        public SangleSurLeCorps poitrine, ventre;
        public Vector3 pince, versLeBas;        // la languette quand elle n'est pas rangée, dans le repère de la voiture
        public float tirage, rentre;
        public int main;                        // celle qui tient la languette
        public int cote;
        public Transform objet, languette;
        public Mesh maillage;
        public Vector3 haut, bas, ecart, elan;
        public bool dessinee;
        public readonly Vector3[] trace = new Vector3[Points], face = new Vector3[Points];
    }

    private readonly Sangle[] sangles = new Sangle[2];
    private readonly List<Vector3> sommets = new List<Vector3>(), normales = new List<Vector3>();
    private readonly List<Vector2> uv = new List<Vector2>();
    private Habitacle habitacle;
    private ObjetsSuspendus suspendus;

    public EtatSangle Etat(int cote) => sangles[cote]?.etat ?? EtatSangle.Rangee;
    public bool Existe(int cote) => sangles[cote] != null;
    /// <summary>Nombre d'endroits où la sangle s'appuie sur le corps : poitrine, puis ventre (tests).</summary>
    public (int, int) Appuis(int cote) => sangles[cote]?.poitrine == null ? (0, 0) : (sangles[cote].poitrine.Nombre, sangles[cote].ventre.Nombre);
    /// <summary>La languette, dans le repère de la voiture.</summary>
    public Vector3 Languette(int cote) => sangles[cote] == null ? Vector3.zero : sangles[cote].languette.localPosition;
    /// <summary>Points de la sangle, dans le repère de la voiture (tests).</summary>
    public IReadOnlyList<Vector3> Trace(int cote) => sangles[cote].trace;
    private Vector3 Boucle(int cote) => habitacle.PointAuRepos(cote == 0 ? ContactVehicule.BoucleGauche : ContactVehicule.BoucleDroite);

    /// <summary>Une main saisit la languette. Le chemin sur le corps est calculé maintenant.</summary>
    public void Prendre(int cote, CorpsConducteur qui, int main)
    {
        var s = sangles[cote];
        if (s == null) return;
        s.main = main;
        s.etat = EtatSangle.Tenue;
        s.porteur = qui;
        s.tirage = 0f;
        var c = qui.Corps;
        Transform v = habitacle.transform;
        var bras = new HashSet<Transform>();
        void Exclure(Transform t) { if (t != null) foreach (var e in t.GetComponentsInChildren<Transform>()) bras.Add(e); }
        Exclure(c.Bras[0].haut); Exclure(c.Bras[1].haut); Exclure(c.Tete);
        var jambes = new HashSet<Transform>();
        for (int j = 0; j < 2; j++) foreach (var e in c.Jambes[j].haut.GetComponentsInChildren<Transform>()) jambes.Add(e);
        Vector3 boucle = v.TransformPoint(Boucle(cote)), haut = v.TransformPoint(s.haut), bas = v.TransformPoint(s.bas);
        // Sur le milieu de la clavicule, puis en travers des hanches
        Vector3 epaule = Vector3.Lerp(c.Cou.position, c.Bras[cote].haut.position, 0.52f) + v.up * 0.12f;
        Vector3 sternum = c.Colonne[c.Colonne.Length - 1].position + v.forward * 0.16f;
        s.poitrine = SangleSurLeCorps.Tendre(qui.transform, haut, boucle, sternum, t => !bras.Contains(t) && !jambes.Contains(t), epaisseur, epaule);
        Vector3 hanches = (c.Jambes[0].haut.position + c.Jambes[1].haut.position) * 0.5f + v.TransformDirection(0f, 0.105f, 0.075f);
        s.ventre = SangleSurLeCorps.Tendre(qui.transform, boucle, bas, hanches, t => !bras.Contains(t) && !jambes.Contains(t), epaisseur);
    }

    /// <summary>L'autre main prend la languette.</summary>
    public void Passer(int cote, int main) { var s = sangles[cote]; if (s != null) s.main = main; }

    /// <summary>La main la tire : à appeler à chaque image, après que la main a bougé. avancement : 0 au montant, 1 à la boucle.</summary>
    public void Tirer(int cote, float avancement) { var s = sangles[cote]; if (s != null && s.etat == EtatSangle.Tenue) s.tirage = avancement; }

    public void Attacher(int cote) { var s = sangles[cote]; if (s != null && s.porteur != null) { s.etat = EtatSangle.Attachee; s.tirage = 1f; } }

    /// <summary>Lâchée ou débouclée : l'enrouleur la reprend.</summary>
    public void Lacher(int cote)
    {
        var s = sangles[cote];
        if (s == null || s.etat is EtatSangle.Rangee or EtatSangle.Rentre) return;
        s.etat = EtatSangle.Rentre;
        s.rentre = 0f;
    }

    /// <summary>Balancement de la sangle rangée, en mètres, dans le repère de la voiture.</summary>
    public Vector3 Balancement(int cote) => sangles[cote]?.ecart ?? Vector3.zero;

    private void Start()
    {
        habitacle = GetComponent<Habitacle>();
        suspendus = GetComponent<ObjetsSuspendus>();
        Material tissu = Matiere("C406_BlackPlastic"), metal = Matiere("C406_Chrome");
        for (int c = 0; c < 2; c++)
        {
            var contact = c == 0 ? ContactVehicule.CeintureHauteGauche : ContactVehicule.CeintureHauteDroite;
            if (!habitacle.AContact(contact)) continue;
            var o = new GameObject(c == 0 ? "Ceinture_L" : "Ceinture_R", typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(transform, false);
            o.layer = gameObject.layer;
            var s = sangles[c] = new Sangle { cote = c, objet = o.transform, maillage = new Mesh { name = o.name }, haut = habitacle.PointAuRepos(contact), bas = Vector3.Scale(ancrageBas, new Vector3(c == 0 ? 1f : -1f, 1f, 1f)) };
            s.maillage.MarkDynamic();
            Preparer(s.maillage);
            o.GetComponent<MeshFilter>().sharedMesh = s.maillage;
            o.GetComponent<MeshRenderer>().sharedMaterial = tissu;
            var l = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(l.GetComponent<Collider>()); // jamais de collision ajoutée à la voiture
            l.name = "Languette";
            l.GetComponent<MeshRenderer>().sharedMaterial = metal;
            l.transform.SetParent(o.transform, false);
            l.transform.localScale = new Vector3(largeur * 1.15f, 0.035f, 0.004f);
            s.languette = l.transform;
        }
    }

    private void OnDestroy() { foreach (var s in sangles) if (s != null) Destroy(s.maillage); }

    private Material Matiere(string nom)
    {
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials) if (m != null && m.name.StartsWith(nom)) return m;
        return null;
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || suspendus == null) return;
        foreach (var s in sangles)
        {
            if (s == null) continue;
            Vector3 a = suspendus.Poussee + Vector3.up * 9.81f; a.y = 0f;
            bool avant = s.ecart.sqrMagnitude > 1e-8f || s.elan.sqrMagnitude > 1e-6f || !s.dessinee;
            int pas = Mathf.CeilToInt(dt / 0.01f);
            for (int i = 0; i < pas; i++)
            {
                s.elan += (a * mollesse - 60f * s.ecart - 4f * s.elan) * (dt / pas);
                s.ecart = Vector3.ClampMagnitude(s.ecart + s.elan * (dt / pas), 0.045f);
            }
            // Elle ne rentre pas dans le montant
            float dehors = s.cote == 0 ? -1f : 1f;
            if (s.ecart.x * dehors > 0.004f) { s.ecart.x = 0.004f * dehors; if (s.elan.x * dehors > 0f) s.elan.x *= -0.2f; }
            if (s.etat != EtatSangle.Rangee) Porter(s, dt);
            else if (avant) Tracer(s);
        }
    }

    private readonly List<Vector3> chemin = new List<Vector3>(), dehors = new List<Vector3>();
    private const int Haut = 25; // points entre l'ancrage du haut et la languette

    // Tirée ou attachée : du montant à l'épaule, à la languette, puis par les hanches jusqu'en bas
    private void Porter(Sangle s, float dt)
    {
        if (s.porteur == null || !s.porteur.Assis) { if (s.etat != EtatSangle.Rentre) Lacher(s.cote); }
        Vector3 rangee = Vector3.Lerp(s.haut, s.bas, languetteRangee), boucle = Boucle(s.cote);
        float cote = s.cote == 0 ? 1f : -1f;
        Matrix4x4 versLocal = habitacle.VersLeMonde.inverse;
        if (s.etat == EtatSangle.Rentre)
        {
            s.rentre += dt / rangement;
            if (s.rentre >= 1f) { s.etat = EtatSangle.Rangee; s.porteur = null; s.poitrine = s.ventre = null; s.dessinee = false; Tracer(s); return; }
            float u = s.rentre * s.rentre * (3f - 2f * s.rentre);
            // Elle repasse devant la poitrine avant de rejoindre le montant
            s.pince = Vector3.Lerp(boucle, rangee, u) + new Vector3(0f, 0.14f, 0.22f) * Mathf.Sin(u * Mathf.PI);
            s.versLeBas = Vector3.down;
        }
        else if (s.etat == EtatSangle.Attachee) { s.pince = boucle + new Vector3(0f, 0.012f, 0f); s.versLeBas = Vector3.down; }
        else
        {
            var d = s.porteur.Corps.Doigts[s.main];
            s.pince = versLocal.MultiplyPoint3x4((d.Bout(0).position + d.Bout(1).position) * 0.5f);
            s.versLeBas = Vector3.Slerp(new Vector3(0f, -0.4f, 0.9f), Vector3.down, s.tirage);
        }
        float serre = s.etat == EtatSangle.Attachee ? 1f : s.etat == EtatSangle.Tenue ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, s.tirage)) : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0f, 0.45f, s.rentre));

        chemin.Clear(); dehors.Clear();
        chemin.Add(s.haut); dehors.Add(new Vector3(cote, 0.4f, 0f).normalized);
        if (serre > 0f && s.porteur != null) s.poitrine.Suivre(versLocal, chemin, dehors);
        chemin.Add(s.pince); dehors.Add(new Vector3(0.1f * cote, 0.35f, 0.9f).normalized);
        Repartir(s, 0, Haut, s.haut, s.pince, serre);
        chemin.Clear(); dehors.Clear();
        chemin.Add(s.pince); dehors.Add(new Vector3(0.1f * cote, 0.6f, 0.8f).normalized);
        if (serre > 0f && s.porteur != null) s.ventre.Suivre(versLocal, chemin, dehors);
        chemin.Add(s.bas); dehors.Add(new Vector3(-0.8f * cote, 0.5f, 0.3f).normalized);
        Repartir(s, Haut - 1, Points - Haut + 1, s.pince, s.bas, serre);
        // Le tissu ne se tord que progressivement
        for (int passe = 0; passe < 3; passe++)
        {
            Vector3 avant = s.face[0];
            for (int i = 1; i < Points - 1; i++) { Vector3 ici = s.face[i]; if (i != Haut - 1) s.face[i] = (avant + ici * 2f + s.face[i + 1]).normalized; avant = ici; }
        }
        Dessiner(s);
        Vector3 face = Vector3.ProjectOnPlane(s.face[Haut - 1], s.versLeBas).normalized;
        s.languette.SetLocalPositionAndRotation(s.pince + s.versLeBas * 0.012f, Quaternion.LookRotation(face, -s.versLeBas));
    }

    // Répartit des points réguliers le long du chemin ; « serre » : de la ligne droite (0) au chemin tendu sur le corps (1)
    private void Repartir(Sangle s, int premier, int nombre, Vector3 a, Vector3 b, float serre)
    {
        float total = 0f;
        for (int i = 1; i < chemin.Count; i++) total += (chemin[i] - chemin[i - 1]).magnitude;
        int k = 1; float passe = 0f;
        for (int i = 0; i < nombre; i++)
        {
            float t = i / (nombre - 1f), voulu = t * total;
            while (k < chemin.Count - 1 && passe + (chemin[k] - chemin[k - 1]).magnitude < voulu) { passe += (chemin[k] - chemin[k - 1]).magnitude; k++; }
            float longueur = (chemin[k] - chemin[k - 1]).magnitude, u = longueur > 1e-5f ? Mathf.Clamp01((voulu - passe) / longueur) : 0f;
            Vector3 p = Vector3.Lerp(chemin[k - 1], chemin[k], u), n = Vector3.Slerp(dehors[k - 1], dehors[k], u);
            Vector3 droite = Vector3.Lerp(a, b, t);
            s.trace[premier + i] = serre >= 1f ? p : Vector3.Lerp(droite, p, serre);
            s.face[premier + i] = n.normalized;
        }
    }

    // Du haut vers la languette, puis vers le bas ; le milieu se balance
    private void Tracer(Sangle s)
    {
        s.dessinee = true;
        Vector3 interieur = new Vector3(s.cote == 0 ? 1f : -1f, 0f, 0f);
        for (int i = 0; i < Points; i++)
        {
            float t = i / (Points - 1f);
            s.trace[i] = Vector3.Lerp(s.haut, s.bas, t) + interieur * 0.006f + s.ecart * Mathf.Sin(t * Mathf.PI);
            s.face[i] = interieur;
        }
        Dessiner(s);
        int k = Mathf.RoundToInt(languetteRangee * (Points - 1));
        Vector3 long_ = (s.trace[k + 1] - s.trace[k - 1]).normalized;
        s.languette.SetLocalPositionAndRotation(s.trace[k] + interieur * 0.004f, Quaternion.LookRotation(interieur, -long_));
    }

    // ------------------------------------------------------------------
    // La bande de tissu
    // ------------------------------------------------------------------

    private static void Preparer(Mesh m)
    {
        // Deux faces : on la voit des deux côtés
        m.SetVertices(new Vector3[Points * 4]);
        var tri = new int[(Points - 1) * 12];
        for (int i = 0, k = 0; i < Points - 1; i++)
        {
            int a = i * 4;
            foreach (int v in new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5, a + 2, a + 3, a + 6, a + 3, a + 7, a + 6 }) tri[k++] = v;
        }
        m.SetTriangles(tri, 0, false);
    }

    private void Dessiner(Sangle s)
    {
        sommets.Clear(); normales.Clear(); uv.Clear();
        float longueur = 0f;
        for (int i = 0; i < Points; i++)
        {
            Vector3 suivant = s.trace[Mathf.Min(i + 1, Points - 1)], avant = s.trace[Mathf.Max(i - 1, 0)];
            Vector3 travers = Vector3.Cross((suivant - avant).normalized, s.face[i]).normalized * (largeur * 0.5f);
            Vector3 n = s.face[i];
            if (i > 0) longueur += (s.trace[i] - s.trace[i - 1]).magnitude;
            sommets.Add(s.trace[i] - travers + n * 0.0008f); sommets.Add(s.trace[i] + travers + n * 0.0008f);
            sommets.Add(s.trace[i] - travers - n * 0.0008f); sommets.Add(s.trace[i] + travers - n * 0.0008f);
            normales.Add(n); normales.Add(n); normales.Add(-n); normales.Add(-n);
            for (int k = 0; k < 4; k++) uv.Add(new Vector2(k % 2, longueur / largeur));
        }
        s.maillage.SetVertices(sommets); s.maillage.SetNormals(normales); s.maillage.SetUVs(0, uv);
        s.maillage.RecalculateTangents();
        s.maillage.RecalculateBounds(MeshUpdateFlags.Default);
    }
}
