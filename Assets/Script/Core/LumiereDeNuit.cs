using UnityEngine;

/// <summary>À poser sur un lampadaire, une enseigne ou une fenêtre : ses lumières et ses matières lumineuses s'allument à la tombée de la nuit, chacune à son moment.</summary>
[DisallowMultipleComponent]
public class LumiereDeNuit : MonoBehaviour
{
    [Tooltip("Couleur de ce qui brille (l'ampoule, la vitre), si la matière a une émission.")] [ColorUsage(false, true)] [SerializeField] private Color brille = new Color(3f, 2.1f, 1.1f);
    [Tooltip("S'éteint à cette heure de la nuit (fenêtre, boutique). -1 = au matin.")] [SerializeField] private float eteintA = -1f;

    /// <summary>Une vraie lumière allumée en ce moment. dehors : elle éclaire la rue, pas l'intérieur d'un tunnel.</summary>
    public class Lampe { public Light lumiere; public bool dehors = true; }
    private static readonly System.Collections.Generic.List<Lampe> allumees = new System.Collections.Generic.List<Lampe>();
    public static System.Collections.Generic.IReadOnlyList<Lampe> Allumees => allumees;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => allumees.Clear();
    private Lampe[] lampes;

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
        lampes = System.Array.ConvertAll(lumieres, l => new Lampe { lumiere = l });
        Montrer(false);
    }

    private void Update()
    {
        bool v = JourEtNuit.FaitNuit && (!(eteintA >= 0f && Mathf.Repeat(HeureJeu.Heure - eteintA, 24f) < 12f) || NuitDeNeige.Reveille(transform.position));
        // Une coupure : tout s'éteint d'un coup, et revient par morceaux
        if (v && !autonome && Courant.Coupe(quartier ??= Quartier.De(transform.position), transform.position)) { voulue = false; if (Allumee) Montrer(false); return; }
        if (v != voulue) { voulue = v; retard = Random.Range(0f, 0.8f); }
        if (voulue == Allumee) return;
        if ((retard -= Time.deltaTime) <= 0f) Montrer(voulue);
    }

    private void OnDisable() { if (lampes != null) foreach (var l in lampes) allumees.Remove(l); }
    private void OnEnable() { if (Allumee) foreach (var l in lampes) if (!allumees.Contains(l)) allumees.Add(l); }

    private void Montrer(bool oui)
    {
        Allumee = oui;
        foreach (var l in lampes) if (oui) allumees.Add(l); else allumees.Remove(l);
        foreach (var l in lumieres) l.enabled = oui;
        foreach (var r in rendus)
        {
            if (r.sharedMaterial == null || !r.sharedMaterial.IsKeywordEnabled("_EMISSION")) continue;
            r.GetPropertyBlock(bloc);
            bloc.SetColor("_EmissionColor", oui ? brille : Color.black);
            r.SetPropertyBlock(bloc);
        }
    }
}
