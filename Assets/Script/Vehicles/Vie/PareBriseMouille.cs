using UnityEngine;

/// <summary>
/// La pluie sur le pare-brise (docs/METEO.md, partie 4) : les gouttes brouillent la route, les balais les chassent dans leur arc seulement. Se sert des arcs mesurés par PareBriseSale.
/// Ajouté à toutes les voitures par EnterableVehicle ; ne coûte rien quand la vitre est sèche.
/// </summary>
[DefaultExecutionOrder(157)] // après PareBriseSale
[RequireComponent(typeof(PareBriseSale))]
[DisallowMultipleComponent]
public class PareBriseMouille : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { Actif = true; matiere = null; }
    private static Material matiere;
    private static readonly int EauId = Shader.PropertyToID("_Eau"), ArcsId = Shader.PropertyToID("_Arcs"), CoulisseId = Shader.PropertyToID("_Coulisse");

    /// <summary>Eau hors des arcs, de 0 (sec) à 1 (on n'y voit plus).</summary>
    public float Eau { get; private set; }
    /// <summary>Eau dans l'arc d'un balai, en moyenne.</summary>
    public float DansLArc(int i) => repos[i] ? arcs[i].y : Mathf.Lerp(arcs[i].x, arcs[i].y, montee[i] ? u[i] : 1f - u[i]);
    /// <summary>Il pleut sur cette vitre en ce moment, en mm/h.</summary>
    public float Pluie { get; private set; }

    private PareBriseSale vitre;
    private LectureConduite conduite;
    private MeshRenderer rendu;
    private MeshFilter copie;
    private MaterialPropertyBlock bloc;
    // Eau avant et après le passage en cours ; où en est le balai, en radians ; monte-t-il
    private readonly Vector4[] arcs = new Vector4[2];
    private readonly float[] u = new float[2];
    private readonly bool[] montee = { true, true }, repos = { true, true };
    private float prochain, coulisse;
    private bool abrite;

    private void Awake() { vitre = GetComponent<PareBriseSale>(); TryGetComponent(out conduite); }

    /// <summary>De l'eau arrive d'un coup : la gerbe d'une autre voiture.</summary>
    public void Asperger(float x) { Eau = Mathf.Min(1f, Eau + x); for (int i = 0; i < 2; i++) { arcs[i].x = Mathf.Min(1f, arcs[i].x + x); arcs[i].y = Mathf.Min(1f, arcs[i].y + x); } }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool pleut = Actif && Meteo.Actif && Meteo.Etat.pluie > 0.1f;
        if (!pleut && Eau <= 0f && repos[0] && repos[1] && arcs[0].x + arcs[0].y + arcs[1].x + arcs[1].y <= 0f) { Pluie = 0f; if (rendu != null && rendu.enabled) rendu.enabled = false; return; }
        if (Time.time >= prochain) { prochain = Time.time + 0.2f; abrite = CarteAbri.Abrite(transform.position + Vector3.up * 1.6f); }
        Pluie = pleut && !abrite ? Meteo.Etat.pluie : 0f;
        float kmh = conduite != null ? conduite.VitesseKmh : 0f;
        // Trempée en 12 s sous la pluie, plus vite en roulant ; seule, l'eau s'en va en une minute, trois fois plus vite avec le vent de la route
        float gain = Pluie > 0f ? Mathf.Pow(Pluie / 10f, 0.7f) / 12f * (1f + kmh / 60f) : -1f / 60f * (1f + kmh / 40f);
        Eau = Mathf.Clamp01(Eau + gain * dt);
        coulisse += dt * (0.02f + kmh * 0.0012f);
        for (int i = 0; i < 2; i++)
        {
            float x = vitre.Balai(i);
            bool bouge = x > 0.002f;
            // Chaque départ, en bas comme en haut : ce qui reste du passage d'avant est devant le balai, rien derrière
            if (bouge && (repos[i] || x > u[i] + 1e-5f && !montee[i] || x < u[i] - 1e-5f && montee[i])) { montee[i] = repos[i] || !montee[i]; arcs[i].x = arcs[i].y; arcs[i].y = 0f; }
            repos[i] = !bouge;
            u[i] = x;
            arcs[i].x = Mathf.Clamp01(arcs[i].x + gain * dt);
            arcs[i].y = Mathf.Clamp01(arcs[i].y + gain * dt);
            arcs[i].z = x * vitre.Angles[i].z; arcs[i].w = montee[i] ? 1f : -1f;
        }
        bool oui = vitre.Montree && OeilDuJoueur.Pres(transform.position, 25f);
        if (rendu == null) { if (!oui || vitre.Source == null || vitre.Bloc == null) return; Poser(); }
        if (rendu.enabled != oui) rendu.enabled = oui;
        if (!oui) return;
        if (copie.sharedMesh != vitre.Source.sharedMesh) copie.sharedMesh = vitre.Source.sharedMesh;
        bloc.SetMatrix("_VersPlan", vitre.VersPlan); bloc.SetVectorArray("_Balai", vitre.Axes); bloc.SetVectorArray("_Angle", vitre.Angles);
        bloc.SetVectorArray(ArcsId, arcs); bloc.SetFloat(EauId, Eau); bloc.SetFloat(CoulisseId, coulisse);
        rendu.SetPropertyBlock(bloc);
    }

    private void Poser()
    {
        bloc = new MaterialPropertyBlock();
        var o = new GameObject("Pluie du pare-brise") { layer = vitre.Source.gameObject.layer };
        o.transform.SetParent(vitre.Source.transform, false);
        copie = o.AddComponent<MeshFilter>();
        rendu = o.AddComponent<MeshRenderer>();
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (matiere == null) matiere = new Material(Resources.Load<Shader>("Meteo/PareBriseMouille")) { hideFlags = HideFlags.HideAndDontSave };
        rendu.sharedMaterial = matiere;
    }
}
