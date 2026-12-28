using System;
using UnityEngine;

/// <summary>Ce que fait un passant frôlé par une voiture, en plus du sursaut.</summary>
public enum FaceALaVoiture { Rien, Geste, Colere }

/// <summary>
/// Une voiture vient de frôler cette personne (docs/FLOU_DE_VITESSE.md, partie 7) : un pas en arrière, une main sur le vêtement qui se soulève, la tête qui suit la voiture,
/// et selon le tempérament rien, un geste, ou de la colère. Une seule fois toutes les 20 secondes. Aucun texte pour l'instant : les dialogues viendront plus tard.
/// </summary>
[DefaultExecutionOrder(57)] // avec les autres gestes des mains, avant MainsIK
[DisallowMultipleComponent]
public class PassantFrole : MonoBehaviour
{
    /// <summary>Quelqu'un vient de réagir. Un futur système de voix peut écouter.</summary>
    public static event Action<PassantFrole, FaceALaVoiture> Reagit;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Reagit = null;
    public static PassantFrole De(CorpsPNJ c) => c.TryGetComponent<PassantFrole>(out var r) ? r : c.gameObject.AddComponent<PassantFrole>();

    public bool EnCours => Time.time < jusqua;
    public FaceALaVoiture Actuelle { get; private set; }

    private CorpsPNJ corps;
    private PedestrianAI ia;
    private Transform voiture;
    private float debut, jusqua = -1f, repos = -99f;
    private int main;
    private bool iaCoupee;

    private void Awake() { corps = GetComponent<CorpsPNJ>(); TryGetComponent(out ia); }

    /// <summary>Le caractère décide, toujours de la même façon pour la même personne.</summary>
    public static FaceALaVoiture Choisir(FichePNJ f) => f.Temperament > 0.62f ? FaceALaVoiture.Colere : f.Temperament > 0.35f ? FaceALaVoiture.Geste : FaceALaVoiture.Rien;

    public void Froler(SillageVehicule s)
    {
        if (Time.time < repos || !corps.Debout || !corps.Valide || Affrontement.EnCours) return;
        if (ia != null && (ia.IsDead || ia.EstKO || ia.enabled && ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle))) return;
        repos = Time.time + ReglagesVitesse.ParDefaut.reposDesPassants;
        voiture = s.transform;
        Actuelle = Choisir(FichePNJ.De(gameObject));
        (debut, jusqua) = (Time.time, Time.time + (Actuelle == FaceALaVoiture.Colere ? 3.2f : 2.6f));
        // S'écarter de la route de la voiture, pas de la voiture : elle est peut-être déjà passée
        Vector3 route = Vector3.ProjectOnPlane(s.Vitesse, Vector3.up).normalized, loin = Vector3.Cross(Vector3.up, route), e = transform.position - s.transform.position;
        if (Vector3.Dot(loin, e) < 0f) loin = -loin;
        main = Vector3.Dot(transform.right, -loin) > 0f ? 1 : 0; // la main du côté de la voiture
        // Un pas en arrière, si la place est libre : contre un mur, il se contente de se raidir
        if (TryGetComponent<Rattrapage>(out var r) && !r.EnCours && float.IsPositiveInfinity(corps.VitesseMaximum) && Libre(loin)) r.Commencer(loin, 17f, -1, false);
        if (Actuelle == FaceALaVoiture.Colere && ia != null && ia.enabled) { ia.enabled = false; iaCoupee = true; }
        Reagit?.Invoke(this, Actuelle);
    }

    /// <summary>Trempé par une flaque : même le plus calme fait un geste.</summary>
    public void Eclabousser(SillageVehicule s) { if (EnCours && Actuelle != FaceALaVoiture.Rien) return; repos = 0f; Froler(s); if (EnCours && Actuelle == FaceALaVoiture.Rien) Actuelle = FaceALaVoiture.Geste; }

    private bool Libre(Vector3 vers)
    {
        foreach (var h in Physics.SphereCastAll(transform.position + Vector3.up * 0.9f, 0.2f, vers, 1.1f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform)) return false;
        return Physics.Raycast(transform.position + vers * 0.6f + Vector3.up * 0.4f, Vector3.down, 0.7f, ~0, QueryTriggerInteraction.Ignore);
    }

    private void Arreter()
    {
        jusqua = -1f;
        corps.FaceVers = Vector3.zero;
        if (iaCoupee && ia != null) ia.enabled = true;
        iaCoupee = false;
    }
    private void OnDisable() { if (jusqua > 0f || iaCoupee) Arreter(); }

    private void Update()
    {
        if (jusqua < 0f) return;
        if (!EnCours || !corps.Debout || voiture == null) { Arreter(); return; }
        if (!iaCoupee) return;
        // En colère : il se tourne vers la voiture qui s'en va
        Vector3 vers = Vector3.ProjectOnPlane(voiture.position - transform.position, Vector3.up);
        corps.FaceVers = Time.time - debut > 0.5f ? vers : Vector3.zero;
        corps.Avancer(Vector3.zero, 0f, corps.FaceVers);
    }

    private void LateUpdate()
    {
        if (!EnCours || voiture == null || !corps.Debout || !corps.Squelette.Valide) return;
        float t = Time.time - debut;
        Vector3 cible = voiture.position + Vector3.up * 1.1f;
        corps.Regard.Attirer(1, cible, 0.2f);
        var bras = corps.Squelette.Bras[main];
        if (bras.haut == null) return;
        Vector3 epaule = bras.haut.position, vers = Vector3.ProjectOnPlane(cible - epaule, Vector3.up).normalized;
        float cote = main == 1 ? 1f : -1f;
        if (t > 0.15f && t < 1.25f)
        {
            // La main plaque le vêtement qui se soulève
            Vector3 doigts = (-transform.right * cote * 0.85f + transform.up * 0.5f).normalized;
            Vector3 poignet = epaule - transform.right * (cote * 0.05f) + transform.forward * 0.2f - transform.up * 0.24f;
            corps.Mains.PoserLePoignet(main, poignet, Quaternion.LookRotation(doigts, Vector3.Cross(-transform.forward, doigts) * cote), 1f, 0.18f, null, new Vector3(0.7f * cote, -0.8f, -0.1f));
        }
        else if (t >= 1.25f && t < jusqua - debut - 0.35f && Actuelle != FaceALaVoiture.Rien && Vector3.Dot(vers, transform.forward) > -0.1f)
        {
            // « Mais ça va pas ? » : la paume levée. En colère : le bras tendu vers la voiture, qui s'agite
            bool colere = Actuelle == FaceALaVoiture.Colere;
            float agite = colere ? Mathf.Sin(Time.time * 13f) * 0.05f : 0f;
            Vector3 poignet = epaule + vers * (colere ? 0.44f : 0.28f) + transform.right * (cote * 0.12f) + Vector3.up * ((colere ? 0.1f : 0.02f) + agite), doigts = colere ? (vers + Vector3.up * 0.6f).normalized : Vector3.ProjectOnPlane(Vector3.up, vers).normalized;
            corps.Mains.PoserLePoignet(main, poignet, Quaternion.LookRotation(doigts, Vector3.Cross(vers + Vector3.up * 0.01f, doigts) * cote), 1f, 0.22f, null, new Vector3(0.6f * cote, -0.9f, -0.1f));
        }
    }
}
