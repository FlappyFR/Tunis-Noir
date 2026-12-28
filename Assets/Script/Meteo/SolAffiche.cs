using UnityEngine;

/// <summary>
/// Montre le sol mouillé, les flaques, le sable et la neige (docs/METEO.md, partie 10). Un seul dessin sur toute l'image, après le décor : il assombrit, fait briller et couvre ce que le ciel voit,
/// sans toucher aux matières. Rien par temps sec. Les valeurs sont aussi données à tous les shaders : _HumiditeSol, _SableSol, _NeigeSol.
/// </summary>
[AddComponentMenu("")] // créé tout seul
[DefaultExecutionOrder(330)]
public class SolAffiche : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; Neige = Gadoue = 0f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Sol de la météo").AddComponent<SolAffiche>().gameObject);

    /// <summary>Neige au sol et neige fondue, de 0 à 1 (voir NuitDeNeige).</summary>
    public static float Neige { get; set; }
    public static float Gadoue { get; set; }

    private static readonly int HumiditeId = Shader.PropertyToID("_HumiditeSol"), SableId = Shader.PropertyToID("_SableSol"), NeigeId = Shader.PropertyToID("_NeigeSol"), PluieId = Shader.PropertyToID("_PluieSol"), CielId = Shader.PropertyToID("_CielSol");
    private static readonly int RubanId = Shader.PropertyToID("_RubanSol");
    private float defile;
    private Material matiere;
    private MeshRenderer rendu;
    public static bool Visible { get; private set; }

    private void OnDestroy() { if (matiere != null) Destroy(matiere); if (rendu != null) Destroy(rendu.GetComponent<MeshFilter>().sharedMesh); }

    private void LateUpdate()
    {
        float h = SolMouille.Humidite, s = SolMouille.Sable, n = Meteo.Actif ? Neige : 0f, g = Meteo.Actif ? Gadoue : 0f;
        Shader.SetGlobalFloat(HumiditeId, h); Shader.SetGlobalFloat(SableId, s); Shader.SetGlobalVector(NeigeId, new Vector4(n, g, SolMouille.Grele, 0f));
        // Des rubans de sable courent au ras du sol
        float ruban = Meteo.Actif && VentMeteo.Actif ? Mathf.Clamp01(Meteo.Etat.poussiere * 1.3f) * EtatMeteo.Passage(25f, 60f, VentMeteo.Force) : 0f;
        if (ruban > 0.003f) defile = Mathf.Repeat(defile + VentMeteo.Force / 3.6f * 0.45f * Time.deltaTime, 4096f);
        Vector3 vers = Meteo.Etat.VersOu;
        Shader.SetGlobalVector(RubanId, new Vector4(vers.x, vers.z, ruban, defile));
        bool oui = Visible = Actif && (h > 0.003f || s > 0.003f || ruban > 0.003f || n > 0.003f || g > 0.003f || SolMouille.Grele > 0.003f || CarteFlaques.Eau) && CarteAbri.Prete && !EffetsEau.CameraDansLEau;
        if (!oui) { if (rendu != null && rendu.enabled) rendu.enabled = false; return; }
        if (rendu == null)
        {
            matiere = new Material(Resources.Load<Shader>("Meteo/SolMouille")) { hideFlags = HideFlags.HideAndDontSave };
            rendu = CielMeteo.GrandEcran("Sol mouillé", transform, matiere);
        }
        rendu.enabled = true;
        if (!CarteFlaques.Eau) CarteFlaques.Vides(); // sinon le sable montrerait les flaques d'hier
        Shader.SetGlobalFloat(PluieId, Mathf.Clamp01(Mathf.Sqrt(Meteo.Etat.pluie / 60f)));
        // Ce que l'eau reflète quand l'écran ne le montre pas
        Color ciel = CielMeteo.Actif && JourEtNuit.Actif ? CielMeteo.Brouillard * 1.05f : RenderSettings.ambientSkyColor.linear;
        Shader.SetGlobalVector(CielId, ciel);
    }
}
