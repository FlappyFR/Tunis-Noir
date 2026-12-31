using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un seul service pour les lampes de toutes les voitures : dessine les halos en une fois, et partage quatre vraies lumières entre celles qui comptent le plus.
/// Au-delà, les feux brillent sans éclairer. Les deux phares du joueur n'en font pas partie (voir FeuxVehicule).
/// </summary>
[DefaultExecutionOrder(160)] // après FeuxVehicule
[AddComponentMenu("")] // créé tout seul
public class HalosFeux : MonoBehaviour
{
    public const int Maximum = 1000, Vraies = 4;
    /// <summary>Halos autour des lampes.</summary>
    public static bool Actif { get; set; } = true;
    /// <summary>Lumières qui éclairent vraiment la rue, en plus des phares du joueur.</summary>
    public static bool Eclaire { get; set; } = true;
    private static HalosFeux instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { instance = null; Actif = Eclaire = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Feux des voitures").AddComponent<HalosFeux>(); DontDestroyOnLoad(instance.gameObject); }

    public struct Demande { public long cle; public Vector3 place; public Quaternion sens; public Color couleur; public float force, portee, angle, interet; public Texture forme; /* un phare caché au coin d'une rue : son ombre annonce la voiture */ public bool ombre; }
    private class Vraie { public Light lumiere; public long cle; public float part; public bool gardee; }

    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<Vector4> coins = new List<Vector4>(), elans = new List<Vector4>(), sens = new List<Vector4>(), teintes = new List<Vector4>();
    private readonly List<int> faces = new List<int>();
    private readonly List<Demande> demandes = new List<Demande>();
    private readonly Vraie[] vraies = new Vraie[Vraies];
    private Mesh mesh;
    private Material matiere;
    private MeshRenderer rendu;
    private int images;

    /// <summary>Halos dessinés à la dernière image, et vraies lumières allumées (tests).</summary>
    public static int Nombre { get; private set; }
    public static int LumieresAllumees { get { int n = 0; if (instance != null) foreach (var v in instance.vraies) if (v.lumiere.enabled) n++; return n; } }
    /// <summary>De 0 (plein jour) à 1 (nuit) : l'œil voit les halos bien plus grands la nuit.</summary>
    public static float Nuit { get; private set; }

    /// <summary>Une lampe allumée à cette image. faisceau : 0 = feu rouge ou orange, 1 = phare, -1 = lampadaire (visible de partout). vitesse : la sienne, en m/s.</summary>
    public static void Ajouter(Vector3 place, Vector3 vers, Color couleur, float rayon, float faisceau, Vector3 vitesse = default)
    {
        if (instance == null || !Actif || instance.points.Count >= Maximum * 4) return;
        for (int i = 0; i < 4; i++)
        {
            instance.points.Add(place);
            instance.coins.Add(new Vector4(i % 2 * 2 - 1, i / 2 * 2 - 1, rayon, 0f));
            instance.sens.Add(new Vector4(vers.x, vers.y, vers.z, faisceau));
            instance.teintes.Add(couleur);
            instance.elans.Add(vitesse * Time.deltaTime);
        }
    }

    /// <summary>Voudrait éclairer vraiment. Les plus utiles gagnent. angle 0 = dans toutes les directions.</summary>
    public static void Demander(in Demande d) { if (instance != null && Eclaire && d.force > 0.001f) instance.demandes.Add(d); }

    private void Awake()
    {
        mesh = new Mesh { name = "Halos" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        rendu = gameObject.AddComponent<MeshRenderer>();
        rendu.sharedMaterial = matiere = new Material(Resources.Load<Shader>("Vitesse/HaloFeu"));
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rendu.receiveShadows = false;
        rendu.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        for (int i = 0; i < Vraies; i++)
        {
            var l = GestionnaireLampes.Prioritaire("Lumière de voiture " + (i + 1), transform);
            vraies[i] = new Vraie { lumiere = l };
        }
    }
    private void OnDestroy() { Destroy(mesh); Destroy(matiere); }

    private void Update() => Nuit = JourEtNuit.DeLaScene == null || !JourEtNuit.Actif ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-5f, 8f, JourEtNuit.DeLaScene.Hauteur));

    private void LateUpdate()
    {
        var r = ReglagesVieVoiture.ParDefaut;
        int n = points.Count / 4;
        Nombre = n;
        if (rendu.enabled != n > 0) rendu.enabled = n > 0;
        if (n > 0)
        {
            for (int i = faces.Count / 6; i < n; i++) { int k = i * 4; faces.Add(k); faces.Add(k + 2); faces.Add(k + 1); faces.Add(k + 1); faces.Add(k + 2); faces.Add(k + 3); }
            mesh.Clear();
            mesh.SetVertices(points); mesh.SetUVs(0, coins); mesh.SetUVs(1, sens); mesh.SetUVs(2, teintes); mesh.SetUVs(3, elans);
            mesh.SetTriangles(faces, 0, n * 6, 0, false);
            mesh.bounds = new Bounds(points[0], Vector3.one * 2000f);
            matiere.SetVector("_Portee", r.porteeDesHalos);
            matiere.SetFloat("_Minimum", r.haloMinimum);
        }
        points.Clear(); coins.Clear(); sens.Clear(); teintes.Clear(); elans.Clear();
        Partager(Time.deltaTime);
        demandes.Clear();
    }

    private void Partager(float dt)
    {
        // Une lumière déjà en place a un petit avantage : sinon deux voitures se la voleraient à chaque image
        for (int i = 0; i < demandes.Count; i++) { var d = demandes[i]; foreach (var v in vraies) if (v.cle == d.cle) { d.interet *= 1.35f; demandes[i] = d; break; } }
        demandes.Sort((a, b) => b.interet.CompareTo(a.interet));
        int garde = Mathf.Min(Vraies, demandes.Count);
        foreach (var v in vraies) v.gardee = false;
        for (int i = 0; i < garde; i++)
        {
            var d = demandes[i];
            Vraie choisie = null;
            foreach (var v in vraies) if (v.cle == d.cle) choisie = v;
            if (choisie == null) foreach (var v in vraies) if (!v.gardee && v.cle == 0) { choisie = v; choisie.cle = d.cle; choisie.part = 0f; break; }
            if (choisie == null) continue; // la place se libère : la lumière précédente finit de s'éteindre
            choisie.gardee = true;
            choisie.part = Mathf.MoveTowards(choisie.part, 1f, dt / 0.12f);
            var l = choisie.lumiere;
            l.transform.SetPositionAndRotation(d.place, d.sens);
            l.type = d.angle > 0f ? LightType.Spot : LightType.Point;
            if (d.angle > 0f) { l.spotAngle = d.angle; l.innerSpotAngle = d.angle * (d.forme != null ? 0.95f : 0.35f); }
            l.cookie = d.forme;
            var ombre = d.ombre ? LightShadows.Soft : LightShadows.None; if (l.shadows != ombre) l.shadows = ombre;
            (l.color, l.range, l.intensity, l.enabled) = (d.couleur, d.portee, d.force * choisie.part, true);
        }
        foreach (var v in vraies)
        {
            if (v.gardee || v.cle == 0) continue;
            float avant = v.part;
            v.part = Mathf.MoveTowards(v.part, 0f, dt / 0.12f);
            v.lumiere.intensity *= avant > 0f ? v.part / avant : 0f;
            if (v.part <= 0f) { v.cle = 0; v.lumiere.enabled = false; }
        }
    }
}
