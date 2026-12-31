using UnityEngine;

/// <summary>À poser sur un lampadaire, une enseigne ou une fenêtre : ses lumières et ses matières lumineuses s'allument à la tombée de la nuit, chacune à son moment.</summary>
[DisallowMultipleComponent]
public class LumiereDeNuit : MonoBehaviour
{
    [Tooltip("Couleur de ce qui brille (l'ampoule, la vitre), si la matière a une émission.")] [ColorUsage(false, true)] [SerializeField] private Color brille = new Color(3f, 2.1f, 1.1f);
    [Tooltip("S'éteint à cette heure de la nuit (fenêtre, boutique). -1 = au matin.")] [SerializeField] private float eteintA = -1f;

    /// <summary>Une vraie lumière allumée en ce moment. dehors : elle éclaire la rue, pas l'intérieur d'un tunnel.</summary>
    public class Lampe
    {
        public Light lumiere; public bool dehors = true;
        /// <summary>Une lampe de la ville n'a pas de lumière d'Unity à elle : ce qu'elle voudrait est écrit ici.</summary>
        public LampeVille ville; public Vector3 place; public Quaternion sens; public Color couleur; public float intensite, portee, angle, force; public uint groupe = GroupesLumiere.Exterieur;
        /// <summary>La pièce où elle se trouve, et si sa porte l'oblige à avoir une ombre.</summary>
        public ZoneInterieure zone; public bool ombreVoulue;
        // Tenu par GestionnaireLampes
        internal Light reelle; internal bool allumee, choisie, ombre, neuve, solConnu; internal float part, dose, note, loin, pleine; internal Vector3 sol, normale;

        public bool Perdue => lumiere == null && ville == null;
        public Vector3 Place => lumiere != null ? lumiere.transform.position : place;
        public Color Couleur => lumiere != null ? lumiere.color : couleur;
        /// <summary>Sa force à elle, qu'elle ait ou non une vraie lumière en ce moment.</summary>
        public float Intensite => lumiere != null ? pleine : intensite;
        public float Portee => lumiere != null ? lumiere.range : portee;
        public float Angle => lumiere == null ? angle : lumiere.type == LightType.Spot ? lumiere.spotAngle : 0f;
        public float Force => lumiere != null ? Mathf.Clamp(pleine / 26f, 0.1f, 1.2f) : force;
        public uint Groupe => lumiere != null ? GroupesLumiere.Lire(lumiere) : groupe;
        public bool OmbreVoulue => ombreVoulue;
        /// <summary>Part qu'éclaire la vraie lumière, de 0 (simulée) à 1.</summary>
        public float Part => part;
        /// <summary>La lumière d'Unity qui l'éclaire en ce moment, s'il y en a une.</summary>
        public Light Reelle => reelle;
    }
    private static readonly System.Collections.Generic.List<Lampe> allumees = new System.Collections.Generic.List<Lampe>();
    public static System.Collections.Generic.IReadOnlyList<Lampe> Allumees => allumees;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => allumees.Clear();
    private Lampe[] lampes;
    public static void Inscrire(Lampe l) { if (l.allumee) return; (l.allumee, l.neuve) = (true, true); allumees.Add(l); GestionnaireLampes.ToutDeSuite(); }
    public static void Retirer(Lampe l) { if (!l.allumee) return; l.allumee = false; allumees.Remove(l); if (l.lumiere != null) l.lumiere.enabled = false; }

    public bool Allumee { get; private set; }
    private Light[] lumieres;
    private Renderer[] rendus;
    private MaterialPropertyBlock bloc;
    private float retard;
    private bool voulue;
    private string quartier;
    [Tooltip("Sur pile ou sur batterie : une coupure de courant ne l'éteint pas.")] [SerializeField] private bool autonome = false;

    private void Awake()
    {
        lumieres = GetComponentsInChildren<Light>(true);
        rendus = GetComponentsInChildren<Renderer>(true);
        bloc = new MaterialPropertyBlock();
        lampes = System.Array.ConvertAll(lumieres, l => new Lampe { lumiere = l, pleine = l.intensity });
        Montrer(false);
    }

    private void Update()
    {
        bool v = JourEtNuit.FaitNuit && (!(eteintA >= 0f && Mathf.Repeat(HeureJeu.Heure - eteintA, 24f) < 12f) || NuitDeNeige.Reveille(transform.position));
        // Une coupure : tout s'éteint d'un coup, et revient par morceaux
        if (v && !autonome && ReseauElectrique.Coupe(quartier ??= Quartier.De(transform.position), transform.position)) { voulue = false; if (Allumee) Montrer(false); return; }
        if (v != voulue) { voulue = v; retard = Random.Range(0f, 0.8f); }
        if (voulue == Allumee) return;
        if ((retard -= Time.deltaTime) <= 0f) Montrer(voulue);
    }

    private void OnDisable() { if (lampes != null) foreach (var l in lampes) Retirer(l); }
    private void OnEnable() { if (Allumee) foreach (var l in lampes) Inscrire(l); }

    private void Montrer(bool oui)
    {
        Allumee = oui;
        // GestionnaireLampes décide lesquelles éclairent vraiment
        foreach (var l in lampes) if (oui) Inscrire(l); else { Retirer(l); l.lumiere.enabled = false; }
        foreach (var r in rendus)
        {
            if (r.sharedMaterial == null || !r.sharedMaterial.IsKeywordEnabled("_EMISSION")) continue;
            r.GetPropertyBlock(bloc);
            bloc.SetColor("_EmissionColor", oui ? brille : Color.black);
            r.SetPropertyBlock(bloc);
        }
    }
}
