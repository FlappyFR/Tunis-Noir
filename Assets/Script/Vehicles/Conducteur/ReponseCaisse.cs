using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La caisse répond au corps : elle s'enfonce quand on s'assoit, remonte quand on se lève, tremble quand une portière claque ou que le moteur démarre.
/// Un ressort à part, ajouté à la partie visible seulement : à la fin de chaque image, les morceaux dessinés de la caisse (pas ses collisions,
/// pas les roues) et les gens assis dedans sont décalés ensemble, puis remis en place avant la physique et avant tout autre script.
/// Ni la suspension, ni les chocs, ni la conduite ne le sentent.
/// </summary>
[DefaultExecutionOrder(150)] // après le corps et les armes, avant la caméra
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class ReponseCaisse : MonoBehaviour
{
    [Header("Ressort (par seconde² et par seconde)")]
    [SerializeField] private float raideur = 120f;
    [SerializeField] private float amorti = 7f;

    [Header("Limites")]
    [SerializeField] private float decalageMaximum = 0.03f;
    [SerializeField] private float angleMaximum = 1.5f;

    [Header("Poids d'un adulte assis")]
    [Tooltip("Enfoncement, en mètres. Avec le roulis : 1 cm environ au bas de caisse, de son côté.")] [SerializeField] private float enfoncement = 0.005f;
    [Tooltip("Degrés de roulis par mètre depuis le milieu.")] [SerializeField] private float roulisParMetre = 1.08f;
    [Tooltip("Degrés de tangage par mètre depuis le milieu.")] [SerializeField] private float tangageParMetre = 0.45f;

    [Header("Secousses")]
    [Tooltip("Une portière claquée normalement : vitesse de roulis, en degrés par seconde.")] [SerializeField] private float portiere = 2.4f;
    [Tooltip("Le moteur démarre : vitesse de roulis, en degrés par seconde.")] [SerializeField] private float demarrage = 4f;
    [Tooltip("Tourner le volant à fond à l'arrêt, en degrés.")] [SerializeField] private float braquage = 0.22f;
    [Tooltip("Tremblement des vitres, du rétroviseur, du volant et du levier, en degrés.")] [SerializeField] private float tremblement = 0.45f;

    /// <summary>Hauteur (m), tangage et roulis (degrés) ajoutés à la caisse visible.</summary>
    public Vector3 Decalage { get; private set; }
    public Vector3 Vitesse { get; private set; }
    /// <summary>De 0 à 1 : ce qui reste du tremblement d'un claquement ou d'un démarrage.</summary>
    public float Vibration { get; private set; }
    /// <summary>La caisse a fini de bouger.</summary>
    public bool Immobile { get; private set; } = true;

    private class Groupe
    {
        public Transform parent;
        public readonly List<Transform> morceaux = new List<Transform>();
        public readonly List<float> vibre = new List<float>();
        public Vector3[] positions;
        public Quaternion[] rotations;
    }
    private struct Assis { public CorpsConducteur corps; public Vector3 position, ecrite; public Quaternion rotation; }
    private struct Charge { public Vector3 point; public float poids; public int image; }

    private readonly Dictionary<object, Charge> charges = new Dictionary<object, Charge>();
    private readonly List<object> finies = new List<object>();
    private readonly List<Groupe> groupes = new List<Groupe>();
    private Assis[] assis = System.Array.Empty<Assis>();
    private Habitacle habitacle;
    private bool decalee, aRefaire = true, moteurAvant, sait, surLaTole;
    private MoteurDeplacement joueur;
    private float chute, chercheJoueur;

    /// <summary>La réponse de cette voiture, créée au premier besoin.</summary>
    public static ReponseCaisse De(Habitacle h) => h == null ? null : h.TryGetComponent(out ReponseCaisse r) ? r : h.gameObject.AddComponent<ReponseCaisse>();

    private void Awake()
    {
        habitacle = GetComponent<Habitacle>();
        gameObject.AddComponent<RemiseEnPlaceCaisse>().Caisse = this;
    }

    private void Start()
    {
        for (int c = -1; c <= 1; c += 2) Portiere.De(habitacle, c).Claquee += PorteClaquee;
    }

    private void OnDisable() => Remettre();
    // Quelqu'un entre, sort, ou une pièce se détache
    private void OnTransformChildrenChanged() => aRefaire = true;

    // ------------------------------------------------------------------
    // Commandes
    // ------------------------------------------------------------------

    /// <summary>Quelqu'un pèse ici (repère de la voiture), en plus de ceux qui sont assis. À redonner à chaque image ; 1 = un adulte.</summary>
    public void Peser(object qui, Vector3 point, float poids) => charges[qui] = new Charge { point = point, poids = poids, image = Time.frameCount };

    /// <summary>Un coup bref : hauteur (m/s), tangage et roulis (degrés par seconde).</summary>
    public void Cogner(Vector3 elan, float vibration = 0f)
    {
        Vitesse += elan;
        Vibration = Mathf.Clamp01(Mathf.Max(Vibration, vibration));
        Immobile = false;
    }

    private void PorteClaquee(Portiere p, float vitesse)
    {
        // Elle pousse la caisse vers l'autre côté ; pressé, il claque plus fort
        float force = Mathf.Clamp(vitesse / 200f, 0.3f, 1.8f);
        Cogner(new Vector3(-0.012f, 0f, portiere * p.Cote) * force, 0.55f * force);
    }

    // ------------------------------------------------------------------
    // Qui pèse où
    // ------------------------------------------------------------------

    private void PeserLesGens()
    {
        for (int i = 0; i < assis.Length; i++)
        {
            var c = assis[i].corps;
            if (c == null || !c.Assis || c.Voiture != habitacle) continue;
            Vector3 p = c.Libre?.bassin ?? transform.InverseTransformPoint(habitacle.Point(c.Conduit ? ContactVehicule.AssiseConducteur : ContactVehicule.AssisePassager));
            // Debout à côté, il ne pèse rien ; plus il descend vers le siège, plus il pèse
            float poids = Mathf.InverseLerp(0.82f, 0.60f, p.y) * Mathf.InverseLerp(0.85f, 0.62f, Mathf.Abs(p.x));
            if (poids > 0f) Peser(c, p, poids);
        }
        // Le joueur monte sur le capot ou le toit : la suspension travaille, et la tôle garde la marque d'un vrai saut
        if (joueur == null)
        {
            if (Time.unscaledTime < chercheJoueur) return;
            chercheJoueur = Time.unscaledTime + 1f;
            var p = FindAnyObjectByType<ThirdPersonController>(); // les passants ont aussi un MoteurDeplacement
            joueur = p != null ? p.GetComponent<MoteurDeplacement>() : null;
            if (joueur == null) return;
        }
        Vector3 pieds = joueur.transform.position;
        if (!joueur.isActiveAndEnabled || (pieds - transform.position).sqrMagnitude > 16f) { surLaTole = false; return; }
        if (!joueur.AuSol) { chute = Mathf.Max(0f, -joueur.VitesseVerticale); surLaTole = false; return; }
        bool dessus = Physics.Raycast(pieds + Vector3.up * 0.25f, Vector3.down, out var sol, 0.6f, ~0, QueryTriggerInteraction.Ignore) && sol.collider.transform.IsChildOf(transform);
        if (dessus)
        {
            Peser(joueur, transform.InverseTransformPoint(pieds), 1.1f);
            if (!surLaTole && chute > 0.8f)
            {
                Cogner(new Vector3(-0.022f * Mathf.Min(chute, 6f), 0f, 0f), 0.25f);
                if (chute > 3.2f && TryGetComponent(out VehicleDeformation tole)) tole.ApplyImpact(sol.point, Vector3.down, chute * 0.8f, 0.12f);
            }
        }
        surLaTole = dessus;
        chute = 0f;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (aRefaire) Recenser();
        if (dt > 0f) Bouger(dt);
        Appliquer();
    }

    private void Bouger(float dt)
    {
        PeserLesGens();
        Vector3 but = Vector3.zero;
        finies.Clear();
        foreach (var paire in charges)
        {
            var c = paire.Value;
            if (c.image < Time.frameCount - 1) { finies.Add(paire.Key); continue; }
            but += new Vector3(-enfoncement, c.point.z * tangageParMetre, -c.point.x * roulisParMetre) * c.poids;
        }
        foreach (var q in finies) charges.Remove(q);

        var conduite = habitacle.Conduite;
        // Tourner le volant à l'arrêt : les pneus résistent, la caisse bouge un peu
        if (conduite.VitesseKmh < 3f && habitacle.Fiche != null) but.z += braquage * Mathf.Clamp(habitacle.VitesseVolant / habitacle.Fiche.vitesseDuVolant, -1f, 1f);
        bool moteur = conduite.MoteurAllume;
        if (sait && moteur != moteurAvant) Cogner(new Vector3(0f, 0f, moteur ? demarrage : -demarrage * 0.5f), moteur ? 1f : 0.5f);
        (moteurAvant, sait) = (moteur, true);

        if (but == Vector3.zero && Decalage == Vector3.zero && Vitesse == Vector3.zero && Vibration <= 0f) { Immobile = true; return; }

        // Petits pas : le ressort reste exact même à 20 images par seconde
        int pas = Mathf.CeilToInt(dt / 0.01f);
        float p = dt / pas;
        Vector3 x = Decalage, v = Vitesse;
        for (int i = 0; i < pas; i++) { v += (-raideur * (x - but) - amorti * v) * p; x += v * p; }
        for (int i = 0; i < 3; i++)
        {
            float max = i == 0 ? decalageMaximum : angleMaximum;
            if (Mathf.Abs(x[i]) > max) { x[i] = Mathf.Sign(x[i]) * max; if (x[i] * v[i] > 0f) v[i] = 0f; }
        }
        Vibration = Mathf.MoveTowards(Vibration, 0f, dt / 0.45f);
        // Moins d'un demi-millimètre et de quelques centièmes de degré : plus personne ne le voit
        Vector3 e = x - but;
        Immobile = Mathf.Abs(e.x) < 0.0005f && Mathf.Abs(e.y) < 0.03f && Mathf.Abs(e.z) < 0.03f && Mathf.Abs(v.x) < 0.004f && Mathf.Abs(v.y) < 0.25f && Mathf.Abs(v.z) < 0.25f && Vibration <= 0f;
        if (Immobile && but == Vector3.zero && Mathf.Abs(x.x) < 0.0001f && Mathf.Abs(x.y) < 0.005f && Mathf.Abs(x.z) < 0.005f) x = v = Vector3.zero;
        (Decalage, Vitesse) = (x, v);
    }

    // ------------------------------------------------------------------
    // Ce qu'on voit
    // ------------------------------------------------------------------

    // Les morceaux dessinés, rangés par parent. Sans les roues : elles restent au sol. Sans les collisions.
    private void Recenser()
    {
        aRefaire = false;
        groupes.Clear();
        var roues = new HashSet<Transform>();
        var voiture = habitacle.Conduite.Voiture;
        for (int i = 0; i < voiture.WheelCount; i++)
        {
            Transform r = voiture.GetWheelMesh(i);
            while (r != null && r.parent != transform && r != transform) r = r.parent;
            if (r != null && r != transform) roues.Add(r);
        }
        var gens = GetComponentsInChildren<CorpsConducteur>(true);
        assis = System.Array.ConvertAll(gens, c => new Assis { corps = c });
        var parParent = new Dictionary<Transform, Groupe>();
        void Visiter(Transform t)
        {
            if (roues.Contains(t) || t.TryGetComponent<CorpsConducteur>(out _)) return;
            if (t != transform && t.TryGetComponent<MeshRenderer>(out _) && !t.TryGetComponent<Collider>(out _))
            {
                if (!parParent.TryGetValue(t.parent, out var g)) { parParent[t.parent] = g = new Groupe { parent = t.parent }; groupes.Add(g); }
                g.morceaux.Add(t);
                string n = t.name;
                g.vibre.Add(n.StartsWith("Glass_Door") ? 0.6f : n.StartsWith("Retroviseur") || n.StartsWith("Mirror") ? 1f : n.StartsWith("Levier") ? 1.6f : n.StartsWith("SteeringWheel") ? 0.5f : 0f);
                return; // ce qu'il porte suit
            }
            foreach (Transform e in t) Visiter(e);
        }
        Visiter(transform);
        foreach (var g in groupes) { g.positions = new Vector3[g.morceaux.Count]; g.rotations = new Quaternion[g.morceaux.Count]; }
    }

    private void Appliquer()
    {
        bool ralenti = assis.Length > 0 && habitacle.Conduite.MoteurAllume && habitacle.Conduite.Regime < 1300f;
        if (Decalage == Vector3.zero && Vibration <= 0f && !ralenti) return;
        // Tourne autour d'un point bas, entre les roues, comme une vraie caisse sur sa suspension
        Vector3 centre = new Vector3(0f, 0.3f, 0f);
        float t = Time.time * 23f, tremble = tremblement * Mathf.Max(Vibration * Vibration, ralenti ? 0.12f : 0f);
        float n1 = (Mathf.PerlinNoise(t, 1f) - 0.5f) * 2f, n2 = (Mathf.PerlinNoise(2f, t) - 0.5f) * 2f;
        Quaternion r = Quaternion.Euler(Decalage.y, 0f, Decalage.z + n1 * tremble * 0.08f);
        Matrix4x4 local = Matrix4x4.TRS(centre + Vector3.up * Decalage.x - r * centre, r, Vector3.one);
        Matrix4x4 monde = transform.localToWorldMatrix * local * transform.worldToLocalMatrix;
        Quaternion tourne = transform.rotation * r * Quaternion.Inverse(transform.rotation);

        foreach (var g in groupes)
        {
            if (g.parent == null) continue;
            Matrix4x4 m = g.parent.worldToLocalMatrix * monde * g.parent.localToWorldMatrix;
            Quaternion q = Quaternion.Inverse(g.parent.rotation) * tourne * g.parent.rotation;
            for (int i = 0; i < g.morceaux.Count; i++)
            {
                var o = g.morceaux[i];
                if (o == null) continue;
                o.GetLocalPositionAndRotation(out g.positions[i], out g.rotations[i]);
                Quaternion rot = q * g.rotations[i];
                if (g.vibre[i] > 0f && tremble > 0f) rot *= Quaternion.Euler(n1 * tremble * g.vibre[i], n2 * tremble * g.vibre[i], 0f);
                o.SetLocalPositionAndRotation(m.MultiplyPoint3x4(g.positions[i]), rot);
            }
        }
        for (int i = 0; i < assis.Length; i++)
        {
            var c = assis[i].corps;
            if (c == null || !c.Assis || c.transform.parent != transform) { assis[i].ecrite = Vector3.positiveInfinity; continue; }
            var o = c.transform;
            o.GetLocalPositionAndRotation(out assis[i].position, out assis[i].rotation);
            o.SetPositionAndRotation(monde.MultiplyPoint3x4(o.position), tourne * o.rotation);
            assis[i].ecrite = o.localPosition;
        }
        habitacle.Affichage = local;
        decalee = true;
    }

    /// <summary>Remet chaque chose à sa vraie place (appelé avant la physique et avant tout autre script).</summary>
    internal void Remettre()
    {
        if (!decalee) return;
        decalee = false;
        habitacle.Affichage = null;
        foreach (var g in groupes)
            for (int i = 0; i < g.morceaux.Count; i++)
                if (g.morceaux[i] != null) g.morceaux[i].SetLocalPositionAndRotation(g.positions[i], g.rotations[i]);
        foreach (var a in assis)
            // Déplacé entre-temps (sorti d'un coup, renversé) : sa nouvelle place est la bonne
            if (a.corps != null && a.corps.transform.parent == transform && a.corps.transform.localPosition == a.ecrite) a.corps.transform.SetLocalPositionAndRotation(a.position, a.rotation);
    }
}
