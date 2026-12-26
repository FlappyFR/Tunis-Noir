using UnityEngine;

/// <summary>Les mains du conducteur sur le cercle du volant. Elles y sont attachées et tournent avec lui.</summary>
[DefaultExecutionOrder(67)]
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class MainsVolant : MonoBehaviour
{
    /// <summary>Position de repos sur le cadran : 9 h 15.</summary>
    public static readonly float[] Repos = { -90f, 90f };

    [Tooltip("Profondeur de la paume : de l'os à la peau, en mètres.")] [SerializeField] private float profondeurPaume = 0.014f;
    [Tooltip("Endroit de la main où passe le cercle, en part de la paume.")] [SerializeField] private float creux = 0.86f;
    [Tooltip("Le volant passe en biais dans la main, en degrés.")] [SerializeField] private float biais = 24f;

    private CorpsConducteur corps;
    private Habitacle connu;
    private readonly float[] cadran = new float[2];
    private readonly float[][] serres = new float[2][];
    private static readonly float[] Pouce = { 14f, 16f, 22f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 24f };

    /// <summary>Où est chaque main sur le cadran, en degrés (0 = midi, 90 = 3 h).</summary>
    public float Cadran(int cote) => cadran[cote];

    private void Awake() => corps = GetComponent<CorpsConducteur>();

    private void LateUpdate()
    {
        if (!corps.Assis || !corps.Conduit) { connu = null; return; }
        var h = corps.Voiture;
        bool tout = h != connu;
        connu = h;
        if (tout) Serrer(h);
        for (int c = 0; c < 2; c++)
        {
            cadran[c] = Repos[c] + h.AngleVolant;
            var prise = SurLeVolant(c, cadran[c]);
            if (tout) corps.Mains[c].Placer("volant", prise);
            else corps.Mains[c].Viser("volant", prise, 0.25f);
        }
    }

    // Les doigts se ferment sur la vraie épaisseur du volant, en biais dans la main
    private void Serrer(Habitacle h)
    {
        for (int c = 0; c < 2; c++)
        {
            var d = corps.Corps.Doigts[c];
            float cote = c == 0 ? 1f : -1f, a = biais * Mathf.Deg2Rad;
            serres[c] = d.Entourer(corps.Corps.Bras[c].bas, new Vector3(cote * (profondeurPaume + h.Fiche.rayonDuBoudin), 0f, d.LongueurPaume * creux),
                                   new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)), h.Fiche.rayonDuBoudin, Pouce);
        }
    }

    /// <summary>Place la main à cet endroit du cercle, dans le repère de la voiture.</summary>
    public Prise SurLeVolant(int cote, float angle, float[] doigts = null)
    {
        var h = corps.Voiture;
        h.PointDuVolant(angle, out var point, out var dehors, out var tangente, out var vers);
        Transform v = h.transform;
        Vector3 pouce = cote == 0 ? tangente : -tangente;
        float a = biais * Mathf.Deg2Rad;
        Vector3 versLesDoigts = -vers * Mathf.Cos(a) + pouce * Mathf.Sin(a);
        // La paume pousse surtout de l'extérieur, et un peu depuis le conducteur
        Vector3 paume = -dehors - vers * 0.35f;
        float avance = corps.Corps.Doigts[cote].LongueurPaume * creux;
        return Prise.Sur(cote, v.InverseTransformPoint(point), v.InverseTransformDirection(paume), v.InverseTransformDirection(versLesDoigts),
                         profondeurPaume + h.Fiche.rayonDuBoudin, avance, doigts ?? serres[cote]);
    }
}
