using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le moteur s'est noyé (docs/METEO.md, partie 5) : la voiture reste là. Un ou deux voisins viennent la pousser hors de l'eau ; le joueur peut pousser aussi, simplement en marchant contre elle.
/// Ajoutée par EffetsMeteoConduite quand le moteur cale, retirée quand il redémarre.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
[DefaultExecutionOrder(56)] // les mains, avant MainsIK
public class VoitureCalee : MonoBehaviour
{
    private static readonly List<VoitureCalee> toutes = new List<VoitureCalee>();
    public static IReadOnlyList<VoitureCalee> Toutes => toutes;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();

    /// <summary>Combien de gens poussent en ce moment, et vers l'avant (1) ou l'arrière (-1).</summary>
    public int Pousseurs { get; private set; }
    public int Sens { get; private set; }
    public bool LeJoueurPousse { get; private set; }

    /// <summary>Qui aide, où il en est (essais).</summary>
    public string Qui => string.Join(" | ", aides.ConvertAll(a => a.ia == null ? "–" : $"{transform.InverseTransformPoint(a.ia.transform.position):0.0} {a.ia.CurrentState}{(a.la ? " pousse" : "")}"));

    private class Aide { public PedestrianAI ia; public bool la; }
    private readonly List<Aide> aides = new List<Aide>();
    private CarController c;
    private Rigidbody corps;
    private EffetsMeteoConduite meteo;
    private BoxCollider boite;
    private float prochaine, sorti, depuis, attente, coteDuSecond = 1f;
    private bool lancee;
    private Vector3 demi = new Vector3(0.9f, 0.7f, 2.2f), centre;

    private void Awake()
    {
        c = GetComponent<CarController>(); corps = GetComponent<Rigidbody>(); meteo = GetComponent<EffetsMeteoConduite>();
        if (TryGetComponent(out boite)) { demi = Vector3.Scale(boite.size, transform.lossyScale) * 0.5f; centre = Vector3.Scale(boite.center, transform.lossyScale); }
        depuis = Time.time;
    }
    private void OnEnable() => toutes.Add(this);
    private void OnDisable() { toutes.Remove(this); Renvoyer(); }
    private void Renvoyer() { foreach (var a in aides) if (a.ia != null) Inondation.Accepter(a.ia.transform, false); aides.Clear(); }

    private void Update()
    {
        // Deux voisins au plus, qui ne fuient rien. Ils la sortent, la poussent encore quelques mètres, et s'en vont
        bool noyee = meteo.EauAuxRoues > 0.1f;
        sorti = noyee ? 0f : sorti + Time.deltaTime;
        if (sorti > 3f) { if (aides.Count > 1) ConsequencesMeteo.Annoncer("voisins qui poussent une voiture", Quartier.De(transform.position + Vector3.up), 0f, 5f); Renvoyer(); return; }
        if (Time.time - depuis > 4f && aides.Count < 2 && Time.time >= prochaine)
        {
            prochaine = Time.time + 2f;
            PedestrianAI qui = null; float mieux = 35f * 35f;
            foreach (var p in PedestrianAI.All)
            {
                if (p == null || p.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle) || aides.Exists(a => a.ia == p) || p.TryGetComponent<Reconnaissance>(out _) && !p.TryGetComponent<PassantMeteo>(out _)) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < mieux) (mieux, qui) = (d, p);
            }
            if (qui != null) { aides.Add(new Aide { ia = qui }); Inondation.Accepter(qui.transform, true); }
        }
        if (aides.Count > 0) Choisir();
        // Le second longe la voiture d'un côté : le premier prend la place d'en face, sinon il lui bouche le passage
        if (aides.Count == 2 && !aides[1].la && aides[1].ia != null) { float x = transform.InverseTransformPoint(aides[1].ia.transform.position).x; if (Mathf.Abs(x) > demi.x) coteDuSecond = Mathf.Sign(x); }
        for (int i = aides.Count - 1; i >= 0; i--)
        {
            var a = aides[i];
            if (a.ia == null || a.ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle)) { if (a.ia != null) Inondation.Accepter(a.ia.transform, false); aides.RemoveAt(i); continue; }
            // Derrière la voiture, à bout de bras ; ils en font le tour, sans passer au travers
            Vector3 l = transform.InverseTransformPoint(a.ia.transform.position); float cote = i == 0 ? -0.42f * coteDuSecond : 0.42f * coteDuSecond;
            Vector3 place = new Vector3(cote, 0f, centre.z - Sens * (demi.z + 0.55f));
            if (l.z * Sens > (centre.z * Sens - demi.z - 0.2f)) place = new Vector3((l.x < 0f ? -1f : 1f) * (demi.x + 0.75f), 0f, Mathf.Abs(Mathf.Abs(l.x) - demi.x - 0.75f) > 0.35f ? l.z : centre.z - Sens * (demi.z + 0.9f));
            Vector3 monde = transform.TransformPoint(place); monde.y = a.ia.transform.position.y;
            bool derriere = l.z * Sens < centre.z * Sens - demi.z - 0.15f;
            bool la = a.ia.Aller(monde, a.la ? 1.4f : 2.2f, a.la ? 0.12f : 0.25f, transform.forward * Sens);
            a.la = derriere && (la || (monde - a.ia.transform.position).sqrMagnitude < 0.5f * 0.5f);
        }
    }

    // Du côté où l'eau est la moins haute
    private void Choisir()
    {
        if (Sens != 0 && Pousseurs > 0) return;
        float Eau(float z) { Vector3 p = transform.TransformPoint(0f, 0f, z); return Physics.Raycast(p + Vector3.up * 2.4f, Vector3.down, out var h, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(transform) ? Inondation.Profondeur(h.point) : 1f; }
        float devant = Eau(9f) + Eau(14f), derriere = Eau(-9f) + Eau(-14f);
        Sens = derriere < devant - 0.02f ? -1 : 1;
    }

    private void FixedUpdate()
    {
        int n = 0; int sens = Sens;
        foreach (var a in aides) if (a.la) n++;
        // Le premier arrivé attend l'autre, quinze secondes au plus : « un, deux, trois ! »
        if (n == 0) attente = 0f;
        else if (n < aides.Count && !lancee && (attente += Time.fixedDeltaTime) < 15f) n = 0;
        lancee = n > 0;
        // Le joueur : il marche contre l'avant ou l'arrière
        LeJoueurPousse = false;
        var j = JoueurDansLaRue.Lire();
        if (j.existe && !j.enVoiture && j.racine != null && j.racine.TryGetComponent<CommandesJoueur>(out var k) && k.VeutBouger() && j.racine.TryGetComponent<MoteurDeplacement>(out var m))
        {
            Vector3 l = transform.InverseTransformPoint(j.racine.position); int s = l.z < centre.z ? 1 : -1;
            if (Mathf.Abs(l.x) < demi.x && Mathf.Abs(Mathf.Abs(l.z - centre.z) - demi.z) < 0.7f && Vector3.Dot(m.DirectionVoulue, transform.forward * s) > 0.6f && (n == 0 || s == sens)) { LeJoueurPousse = true; sens = Sens = s; n++; }
        }
        Pousseurs = n;
        if (n == 0) return;
        // Frein lâché, après CarController ; un couple infime, sinon les roues d'Unity restent collées à l'arrêt
        for (int i = 0; i < c.WheelCount; i++) if (c.GetWheelCollider(i) is { } w) { w.brakeTorque = 0f; w.motorTorque = 0.01f * sens; }
        float veut = Mathf.Min(1.3f, 0.45f + 0.3f * n) * sens, v = c.ForwardSpeed;
        // Assez pour vaincre la pente : seul, on avance à peine
        float a2 = Mathf.Clamp((veut - v) * 4f, -1.5f, 1.5f) + Mathf.Clamp(-Vector3.Dot(Physics.gravity, transform.forward), -0.5f * n - 0.3f, 0.5f * n + 0.3f);
        corps.AddForce(transform.forward * a2, ForceMode.Acceleration);
    }

    private void LateUpdate()
    {
        foreach (var a in aides) if (a.la && a.ia != null && a.ia.TryGetComponent<CorpsPNJ>(out var p) && p.Valide) Mains(p.Mains, p.transform);
        if (!LeJoueurPousse) return;
        var j = JoueurDansLaRue.Lire();
        if (j.existe && j.racine != null && j.racine.TryGetComponent<MainsIK>(out var m)) Mains(m, j.racine);
    }
    private void Mains(MainsIK m, Transform qui)
    {
        Vector3 vers = transform.forward * Sens;
        for (int k = 0; k < 2; k++)
        {
            Vector3 de = qui.position + Vector3.up * 1.0f + Vector3.Cross(Vector3.up, vers) * (k == 0 ? -0.2f : 0.2f) - vers * 0.1f;
            if (Physics.Raycast(de, vers + Vector3.down * 0.3f, out var h, 1.3f, ~0, QueryTriggerInteraction.Ignore) && h.collider.transform.IsChildOf(transform)) m.Poser(k, h.point + h.normal * 0.01f, h.normal, Vector3.up + vers * 0.3f, 1f, 0.25f);
        }
    }
}
