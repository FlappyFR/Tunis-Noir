using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le lendemain d'une inondation, il vient se faire filmer dans la boue, vingt minutes, puis repart (docs/METEO.md, partie 7). Les habitants regardent ses bottes. Personnage de fiction, sans nom ni parti.
/// À poser sur un objet vide ; lui et le cameraman sont deux habitants, absents le reste du temps. Personne n'apparaît ni ne disparaît sous les yeux du joueur.
/// </summary>
[DisallowMultipleComponent]
public class ResponsableEnBottes : MonoBehaviour
{
    public const float Arrivee = 10f, Minutes = 20f;
    [Tooltip("Où il se fait filmer. L'axe bleu regarde la caméra.")] public Transform place;
    [Tooltip("D'où il vient, hors de vue.")] public Transform voiture;
    public Reconnaissance responsable, cameraman;
    [Tooltip("La caméra, portée sur l'épaule droite.")] public Transform camera_;
    public Material caoutchouc;

    public bool Filme { get; private set; }
    /// <summary>Combien de gens ont regardé ses bottes.</summary>
    public int Regards { get; private set; }
    /// <summary>Il est dans la rue.</summary>
    public bool Present => responsable != null && responsable.gameObject.activeSelf;
    private Reconnaissance lui => responsable;
    private readonly List<Transform> bottes = new List<Transform>();
    private float prochain;
    private double arrive = -1d;
    private string quartier;

    private void Awake() { quartier = Quartier.De((place != null ? place.position : transform.position) + Vector3.up); Montrer(false); }
    private void Montrer(bool oui) { if (lui != null) lui.gameObject.SetActive(oui); if (cameraman != null) cameraman.gameObject.SetActive(oui); if (camera_ != null) camera_.gameObject.SetActive(oui); }
    private static bool Vu(Reconnaissance r) => r != null && OeilDuJoueur.Pres(r.transform.position, 90f) && PedestrianSpawner.VuParLeJoueur(r.transform.position + Vector3.up * 1.4f, r.transform);

    private void Update()
    {
        if (Time.time < prochain || place == null || voiture == null || lui == null) return;
        prochain = Time.time + 0.5f;
        double t = HeureJeu.Total;
        bool ouvert = ConsequencesMeteo.EnCours(SuiteMeteo.Visite, quartier) && HeureJeu.Heure is >= Arrivee and < 18f && !FrequentationMeteo.SeGate(Meteo.Etat);
        bool vient = ouvert && (arrive < 0d || t - arrive < Minutes / 60d && t >= arrive);
        if (!ouvert && HeureJeu.Heure < Arrivee) arrive = -1d; // une autre visite, un autre jour
        Filme = false;
        // Pas de visite pour les gens qu'on ne voit pas arriver : ils attendent derrière le coin que personne ne regarde
        if (!Present) { if (vient && !Vu(lui)) Montrer(true); return; }
        if (bottes.Count == 0) Chausser();
        Vector3 face = place.forward;
        lui.PosteImpose = vient ? (place.position, face, 1.5f) : (voiture.position, voiture.forward, 1.5f);
        if (cameraman != null) cameraman.PosteImpose = vient ? (place.position + face * 2.4f + place.right * 0.4f, -face, 1.6f) : (voiture.position - voiture.right * 1.1f, voiture.forward, 1.6f);
        if (!vient && !Vu(lui) && !Vu(cameraman) && Vector3.ProjectOnPlane(lui.transform.position - voiture.position, Vector3.up).magnitude < 1.5f) { Montrer(false); return; }
        bool la = vient && Vector3.ProjectOnPlane(lui.transform.position - place.position, Vector3.up).magnitude < 0.9f;
        if (la && arrive < 0d) arrive = t;
        Filme = la;
        if (!la) return;
        if (!lui.Gestes || !lui.Gestes.EnCours) if (Random.value < 0.25f && cameraman != null) lui.Gestes?.Jouer(Random.value < 0.5f ? GesteDeRue.MainSurLeCoeur : GesteDeRue.HausserLesEpaules, () => cameraman.transform.position + Vector3.up * 1.6f);
        // Tout le monde regarde ses bottes
        foreach (var c in CorpsPNJ.Tous)
            if (c != null && c != lui.Corps && (cameraman == null || c != cameraman.Corps) && c.Debout && c.Valide && (c.transform.position - lui.transform.position).sqrMagnitude < 144f && Random.value < 0.35f) { c.Regard.Attirer(1, lui.transform.position + Vector3.up * 0.15f, 1.6f); Regards++; }
    }

    // Deux bottes en caoutchouc brillant par-dessus ses chaussures, encore avec l'étiquette
    private void Chausser()
    {
        var c = lui.Corps;
        if (c == null || !c.Valide || !c.Squelette.Valide) return;
        foreach (var j in c.Squelette.Jambes)
        {
            Vector3 cheville = j.bas.position, genou = j.milieu.position;
            var tige = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            Destroy(tige.GetComponent<Collider>());
            Vector3 axe = genou - cheville;
            tige.SetPositionAndRotation(cheville + axe * 0.33f, Quaternion.FromToRotation(Vector3.up, axe));
            tige.localScale = new Vector3(0.155f, axe.magnitude * 0.40f, 0.165f);
            tige.SetParent(j.milieu, true);
            var pied = GameObject.CreatePrimitive(PrimitiveType.Capsule).transform;
            Destroy(pied.GetComponent<Collider>());
            Vector3 devant = Vector3.ProjectOnPlane(j.pointe.position - cheville, Vector3.up).normalized;
            pied.SetPositionAndRotation(new Vector3(cheville.x, lui.transform.position.y + 0.065f, cheville.z) + devant * 0.075f, Quaternion.LookRotation(Vector3.up, devant));
            pied.localScale = new Vector3(0.125f, 0.16f, 0.13f);
            pied.SetParent(j.bas, true);
            foreach (var b in new[] { tige, pied }) { b.name = "Botte neuve"; b.gameObject.layer = lui.gameObject.layer; if (caoutchouc != null) b.GetComponent<Renderer>().sharedMaterial = caoutchouc; bottes.Add(b); }
        }
    }

    private void LateUpdate()
    {
        if (cameraman == null || camera_ == null || !Present || cameraman.Corps == null || !cameraman.Corps.Valide || !cameraman.Corps.Squelette.Valide) return;
        var t = cameraman.transform; Vector3 epaule = cameraman.Corps.Squelette.Tete.position + t.right * 0.19f - Vector3.up * 0.02f + t.forward * 0.08f;
        camera_.SetPositionAndRotation(epaule, Quaternion.LookRotation(Filme ? lui.transform.position + Vector3.up * 1.4f - epaule : t.forward));
        if (cameraman.TryGetComponent<MainsIK>(out var m)) m.Poser(1, epaule + camera_.forward * 0.16f - camera_.up * 0.09f + camera_.right * 0.05f, -camera_.up, camera_.forward);
    }
}
