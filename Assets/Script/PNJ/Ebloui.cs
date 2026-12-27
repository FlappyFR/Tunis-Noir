using System;
using UnityEngine;

/// <summary>
/// Une lampe en plein visage : il lève la main devant ses yeux, les plisse, détourne la tête pendant une seconde, puis il s'énerve.
/// Ajouté tout seul à la première lumière.
/// </summary>
[DefaultExecutionOrder(57)] // après le regard, avant MainsIK
[DisallowMultipleComponent]
public class Ebloui : MonoBehaviour
{
    /// <summary>Il en a assez. Pour un futur système d'humeur.</summary>
    public static event Action<Ebloui, GameObject> SEnerve;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => SEnerve = null;

    private static readonly string[] phrases = { "Eh ! Dans les yeux, sérieux ?", "Baisse ta lampe !", "Ça va pas, non ? J'y vois plus rien !", "Yezzi, la lumière !", "Tu veux me rendre aveugle ou quoi ?" };

    public static Ebloui De(CorpsPNJ c) => c.TryGetComponent<Ebloui>(out var e) ? e : c.gameObject.AddComponent<Ebloui>();

    /// <summary>Il se protège les yeux en ce moment.</summary>
    public bool EnCours => Time.time < jusqua;
    /// <summary>Combien de fois on l'a ébloui.</summary>
    public int Fois { get; private set; }

    private CorpsPNJ corps;
    private Clignement yeux;
    private ArmePNJ arme;
    private Vector3 source;
    private GameObject auteur;
    private float jusqua, repos, derniere = -10f, plisse;
    private bool enerve;
    private int main;

    private void Awake() { corps = GetComponent<CorpsPNJ>(); yeux = GetComponent<Clignement>(); arme = GetComponent<ArmePNJ>(); }

    public void Eblouir(Vector3 source, GameObject auteur)
    {
        this.source = source;
        this.auteur = auteur;
        derniere = Time.time;
        if (EnCours || Time.time < repos) return;
        jusqua = Time.time + 1f;
        repos = jusqua + 3f;
        enerve = true;
        Fois++;
        main = arme != null && arme.EstArme ? 0 : 1; // la main qui ne tient pas l'arme
    }

    private void Update()
    {
        if (!enerve || EnCours) return;
        enerve = false;
        if (!corps.Debout || auteur == null) return;
        // Il cherche celui qui tient la lampe, et il le lui dit
        corps.Regard.Attirer(2, source, 2f);
        var fiche = FichePNJ.De(gameObject);
        if (fiche.Temperament > 0.25f || Fois > 1) SousTitres.Dire("", phrases[Mathf.Abs(fiche.NombrePersonnel + Fois) % phrases.Length], 0f, transform);
        SEnerve?.Invoke(this, auteur);
    }

    private void LateUpdate()
    {
        bool encore = EnCours && corps.Debout && corps.Squelette.Valide;
        plisse = Mathf.MoveTowards(plisse, encore || Time.time - derniere < 0.4f ? 0.65f : 0f, Time.deltaTime / 0.12f);
        if (yeux != null) yeux.Plisse = plisse;
        if (!encore) return;
        Vector3 tete = corps.Squelette.Tete.position + Vector3.up * 0.09f, vers = (source - tete).normalized;
        Vector3 cote = Vector3.Cross(Vector3.up, vers) * (main == 1 ? 1f : -1f); // vers sa main
        corps.Regard.Attirer(1, tete + vers + cote * -0.45f - Vector3.up * 0.35f, 0.2f);
        // La paume vers la lumière, les doigts en travers du front
        Vector3 doigts = (Vector3.up * 0.75f + (main == 1 ? -1f : 1f) * Vector3.Cross(Vector3.up, vers) * 0.65f).normalized;
        doigts = Vector3.ProjectOnPlane(doigts, vers).normalized;
        Vector3 pouce = Vector3.Cross(vers, doigts) * (main == 1 ? 1f : -1f);
        Vector3 paume = tete + vers * 0.17f - cote * 0.04f + Vector3.up * 0.01f;
        corps.Mains.PoserLePoignet(main, paume - doigts * 0.08f, Quaternion.LookRotation(doigts, pouce), 1f, 0.16f, null, new Vector3(main == 1 ? 0.7f : -0.7f, -0.6f, 0.2f));
    }

    private void OnDisable() { if (yeux != null) yeux.Plisse = 0f; }
}
