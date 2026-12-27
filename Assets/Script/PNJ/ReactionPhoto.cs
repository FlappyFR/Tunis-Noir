using System;
using UnityEngine;

/// <summary>Ce que fait quelqu'un quand le joueur le photographie.</summary>
public enum FaceALaPhoto { Pose, SeDetourne, SApproche, Interdit }

/// <summary>Quelqu'un remarque qu'on le photographie (docs/TELEPHONE.md, partie 5) : il pose, se détourne, vient demander des comptes, ou l'interdit (policier).</summary>
[DefaultExecutionOrder(57)] // avec les autres gestes des mains, avant MainsIK
[DisallowMultipleComponent]
public class ReactionPhoto : MonoBehaviour
{
    /// <summary>Quelqu'un a réagi. Un futur système (police, rancunes) peut écouter.</summary>
    public static event Action<GameObject, FaceALaPhoto> Reagit;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Reagit = null;
    public static ReactionPhoto De(CorpsPNJ c) => c.TryGetComponent<ReactionPhoto>(out var r) ? r : c.gameObject.AddComponent<ReactionPhoto>();

    public bool EnCours => Time.time < jusqua;
    public FaceALaPhoto Actuelle { get; private set; }

    private CorpsPNJ corps;
    private PedestrianAI ia;
    private AppareilPhoto appareil;
    private float jusqua = -1f, repos;
    private bool iaCoupee;
    private float cote;

    private void Awake() { corps = GetComponent<CorpsPNJ>(); TryGetComponent(out ia); }

    /// <summary>Le caractère décide, toujours de la même façon pour la même personne.</summary>
    public static FaceALaPhoto Choisir(FichePNJ f) => f.Policier ? FaceALaPhoto.Interdit : f.Temperament > 0.62f ? FaceALaPhoto.SApproche : f.Courage < 0.38f ? FaceALaPhoto.SeDetourne : FaceALaPhoto.Pose;

    public void Reagir(AppareilPhoto a)
    {
        if (EnCours || Time.time < repos || Affrontement.EnCours) return;
        appareil = a;
        Actuelle = Choisir(FichePNJ.De(gameObject));
        jusqua = Time.time + (Actuelle == FaceALaPhoto.SApproche ? 5f : 3f);
        repos = jusqua + 12f;
        if (ia != null && ia.enabled) { ia.enabled = false; iaCoupee = true; }
        if (Actuelle == FaceALaPhoto.SApproche) SousTitres.Dire("", "Tu filmes quoi, là ?", 0f, transform);
        else if (Actuelle == FaceALaPhoto.Interdit) SousTitres.Dire("", "Rangez ce téléphone.", 0f, transform);
        Reagit?.Invoke(gameObject, Actuelle);
    }

    private void Arreter() { jusqua = -1f; corps.FaceVers = Vector3.zero; if (iaCoupee && ia != null) ia.enabled = true; iaCoupee = false; }
    private void OnDisable() { if (EnCours || iaCoupee) Arreter(); }

    private void Update()
    {
        if (jusqua < 0f) return;
        if (!EnCours || !corps.Debout || appareil == null) { Arreter(); return; }
        Vector3 vers = Vector3.ProjectOnPlane(appareil.transform.position - transform.position, Vector3.up);
        corps.FaceVers = Actuelle == FaceALaPhoto.SeDetourne ? Quaternion.Euler(0f, 70f, 0f) * vers : vers;
        bool avance = Actuelle == FaceALaPhoto.SApproche && vers.magnitude > 1.7f && jusqua - Time.time < 4.4f;
        Vector3 d = avance ? Evitement.Chercher(transform, vers, ref cote) : Vector3.zero;
        corps.Avancer(d, avance ? 1.6f : 0f, corps.FaceVers);
    }

    private void LateUpdate()
    {
        if (!EnCours || appareil == null || !corps.Debout || !corps.Squelette.Valide || appareil.Oeil == null) return;
        Vector3 objectif = appareil.Oeil.transform.position, tete = corps.Squelette.Tete.position + Vector3.up * 0.08f, vers = (objectif - tete).normalized, droite = Vector3.Cross(Vector3.up, vers).normalized * -1f;
        if (Actuelle == FaceALaPhoto.SeDetourne)
        {
            // La main entre l'objectif et son visage
            corps.Regard.Attirer(1, tete - vers * 2f - Vector3.up * 0.8f, 0.2f);
            int m = Vector3.Dot(vers, transform.right) > 0f ? 1 : 0;
            Vector3 doigts = Vector3.ProjectOnPlane(Vector3.up, vers).normalized;
            corps.Mains.PoserLePoignet(m, tete + vers * 0.19f - doigts * 0.1f, Quaternion.LookRotation(doigts, Vector3.Cross(vers, doigts) * (m == 1 ? 1f : -1f)), 1f, 0.2f, null, new Vector3(m == 1 ? 0.35f : -0.35f, -1f, 0.35f));
            return;
        }
        corps.Regard.Attirer(1, objectif, 0.2f);
        if (Actuelle is FaceALaPhoto.Pose or FaceALaPhoto.Interdit)
        {
            // Pose : un salut de la main, à hauteur d'épaule. Policier : la paume devant lui, bras presque tendu.
            bool stop = Actuelle == FaceALaPhoto.Interdit;
            Vector3 epaule = corps.Squelette.Bras[1].haut.position, doigts = stop ? Vector3.ProjectOnPlane(Vector3.up, vers).normalized : Quaternion.AngleAxis(Mathf.Sin(Time.time * 7f) * 13f, vers) * Vector3.ProjectOnPlane(Vector3.up, vers).normalized;
            Vector3 poignet = stop ? epaule + vers * 0.44f - Vector3.up * 0.06f : epaule + vers * 0.2f + transform.right * 0.2f + Vector3.up * 0.06f;
            corps.Mains.PoserLePoignet(1, poignet, Quaternion.LookRotation(doigts, Vector3.Cross(vers, doigts)), 1f, 0.25f, null, new Vector3(0.6f, -0.9f, -0.1f));
        }
    }
}
