using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Quelqu'un remarque une lampe.</summary>
public struct LumiereRemarquee
{
    public GameObject qui, porteur;
    /// <summary>L'endroit qu'il voit briller : la lampe elle-même, ou le mur qu'elle éclaire.</summary>
    public Vector3 lieu;
    /// <summary>Il voit la lampe, donc celui qui la tient. Sinon, seulement la tache de lumière.</summary>
    public bool directe;
}

/// <summary>
/// La lampe du téléphone (docs/TELEPHONE.md, partie 12) : une vraie lumière qui part du dos de l'objet, la façon de la tenir, et ceux qui la voient.
/// L'allumer et l'éteindre passent par Telephone.BasculerLaLampe.
/// </summary>
[DefaultExecutionOrder(102)] // l'objet est dans la main (PoseDuTelephone)
[RequireComponent(typeof(TelephoneEnMain))]
[DisallowMultipleComponent]
public class Lampe : MonoBehaviour
{
    /// <summary>
    /// Pour la future vision des PNJ : qui remarque la lumière, et où. Envoyé au plus 4 fois par seconde et par personne.
    /// Éteinte brusquement : la dernière position reçue est celle à garder.
    /// </summary>
    public static event Action<LumiereRemarquee> LumiereVue;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => LumiereVue = null;

    public bool Allumee { get; private set; }
    /// <summary>Allumée ou éteinte.</summary>
    public event Action Change;
    public Light Lumiere { get; private set; }
    /// <summary>Un mur ou un objet est collé devant l'objectif.</summary>
    public bool Bouchee { get; private set; }

    private ReglagesTelephone R;
    private TelephoneEnMain main;
    private ThirdPersonController personnage;
    private PostureTir posture;
    private ArmeAFeu arme;
    private BloomEtRecul bloom;
    private MoteurDeplacement moteur;
    private float prochainRegard;

    private void Awake()
    {
        R = ReglagesTelephone.ParDefaut;
        main = GetComponent<TelephoneEnMain>();
        personnage = GetComponent<ThirdPersonController>();
        moteur = GetComponent<MoteurDeplacement>();
        main.EstRange += Couper;
    }

    private void Start()
    {
        posture = GetComponent<PostureTir>();
        arme = GetComponent<ArmeAFeu>();
        bloom = GetComponent<BloomEtRecul>();
    }

    private void OnDisable() => Couper();
    private void OnDestroy() => main.EstRange -= Couper;
    private void Couper() => Regler(false);

    /// <summary>Allume ou éteint seulement la lumière. Le geste est à Telephone.</summary>
    internal void Regler(bool oui)
    {
        if (Allumee == oui) return;
        Allumee = oui;
        if (!oui && Lumiere != null) Lumiere.enabled = false;
        if (!oui && bloom != null) bloom.Soutien = 1f;
        main.LampeVisible(oui);
        Change?.Invoke();
    }

    /// <summary>L'arme à deux mains est levée : il ne peut pas tenir les deux.</summary>
    internal bool GeneeParLArme => ArmeLevee && arme.Fiche.ADeuxMains;
    private bool ArmeLevee => posture != null && arme != null && arme.AUneArme && posture.Actuelle != Posture.AuRepos;

    private void Update()
    {
        if (!Allumee) return;
        if (main.Tenu != TelephoneEnMain.Maniere.Ecran) main.Tenir(ArmeLevee ? TelephoneEnMain.Maniere.Arme : TelephoneEnMain.Maniere.Lampe);
        var oeil = personnage != null ? personnage.Vue : null;
        main.Vise = oeil != null ? oeil.forward : transform.forward;
        if (bloom != null) bloom.Soutien = main.Tenu == TelephoneEnMain.Maniere.Arme ? R.bloomAvecLampe : 1f;
    }

    private void LateUpdate()
    {
        if (!Allumee) return;
        if (!main.Visible) { if (Lumiere != null) Lumiere.enabled = false; return; }
        if (Lumiere == null) Fabriquer();
        var flash = Lumiere.transform.parent;
        // Rien ne passe à travers un mur : si l'objectif est dedans, ou collé dessus, il n'éclaire plus
        Vector3 poitrine = transform.position + Vector3.up * (moteur != null ? moteur.Hauteur * 0.72f : 1.3f);
        Vector3 vers = flash.position - poitrine;
        Bouchee = moteur != null && moteur.Rayon(poitrine, vers.normalized, vers.magnitude + 0.015f, out _);
        Lumiere.enabled = !Bouchee;
        if (main.Tenu == TelephoneEnMain.Maniere.Arme && arme != null && arme.Modele != null)
        {
            // Le même point que le canon, à 10 m
            var bouche = arme.Modele.Bouche;
            Quaternion canon = Quaternion.LookRotation(bouche.position + bouche.forward * 10f - flash.position, Vector3.up);
            Lumiere.transform.rotation = Quaternion.Slerp(Lumiere.transform.rotation, canon, 1f - Mathf.Exp(-Time.deltaTime / 0.03f));
        }
        else Lumiere.transform.localRotation = Quaternion.Slerp(Lumiere.transform.localRotation, Quaternion.identity, 1f - Mathf.Exp(-Time.deltaTime / 0.05f));

        if (Time.time < prochainRegard) return;
        prochainRegard = Time.time + 0.25f;
        ChercherLesTemoins();
    }

    private void Fabriquer()
    {
        var flash = main.Objet.transform.Find("Flash");
        Lumiere = new GameObject("Lampe").AddComponent<Light>();
        GroupesLumiere.Mettre(Lumiere, GroupesLumiere.Tous);
        Lumiere.transform.SetParent(flash != null ? flash : main.Objet.transform, false);
        (Lumiere.type, Lumiere.spotAngle, Lumiere.innerSpotAngle, Lumiere.range, Lumiere.intensity, Lumiere.color) = (LightType.Spot, R.cone.x, R.cone.y, R.porteeLampe, R.forceLampe, R.couleurLampe);
        (Lumiere.shadows, Lumiere.shadowNearPlane, Lumiere.shadowBias, Lumiere.shadowNormalBias, Lumiere.renderMode) = (LightShadows.Soft, 0.1f, 0.03f, 0.2f, LightRenderMode.ForcePixel);
        Lumiere.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
    }

    // ------------------------------------------------------------------
    // Les autres la voient
    // ------------------------------------------------------------------

    public static bool FaitNuit => HeureJeu.Heure >= 19.5f || HeureJeu.Heure < 6.5f;

    private void ChercherLesTemoins()
    {
        if (Bouchee) return;
        Vector3 source = Lumiere.transform.position, sens = Lumiere.transform.forward;
        bool nuit = FaitNuit;
        bool mur = Physics.Raycast(source + sens * 0.05f, sens, out var tache, R.porteeLampe, ~0, QueryTriggerInteraction.Ignore) && !tache.transform.IsChildOf(transform);
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || !c.Debout || c.gameObject == gameObject || !c.Valide || c.Squelette.Tete == null) continue;
            Vector3 tete = c.Squelette.Tete.position + Vector3.up * 0.06f, ecart = tete - source;
            float d = ecart.magnitude;
            if (d > 40f * SensMeteo.Vue) continue;
            Vector3 face = c.Squelette.Tete.rotation * Quaternion.Inverse(c.Squelette.ReposTete) * Vector3.forward;
            // En plein visage, à moins de 5 m
            if (d < 5f && Vector3.Angle(sens, ecart) < R.cone.x * 0.3f && Vector3.Dot(face, -ecart / d) > 0.3f && Libre(source, tete, c.transform))
            {
                Ebloui.De(c).Eblouir(source, gameObject);
                LumiereVue?.Invoke(new LumiereRemarquee { qui = c.gameObject, porteur = gameObject, lieu = source, directe = true });
                continue;
            }
            if (!nuit) continue;
            bool regarde = Vector3.Dot(face, -ecart / d) > 0.17f; // un champ de vision de 160°
            if (regarde && Libre(source, tete, c.transform))
            {
                LumiereVue?.Invoke(new LumiereRemarquee { qui = c.gameObject, porteur = gameObject, lieu = source, directe = true });
                c.Regard.Attirer(4, source, 0.6f);
            }
            else if (mur && (tache.point - tete).sqrMagnitude < 15f * 15f && Vector3.Dot(face, (tache.point - tete).normalized) > 0.17f && Libre(tache.point + tache.normal * 0.05f, tete, c.transform))
                LumiereVue?.Invoke(new LumiereRemarquee { qui = c.gameObject, porteur = gameObject, lieu = tache.point, directe = false });
        }
    }

    // Rien entre les deux, à part eux-mêmes
    private bool Libre(Vector3 a, Vector3 b, Transform autre)
    {
        Vector3 v = b - a;
        float d = v.magnitude;
        int n = Physics.RaycastNonAlloc(a, v / d, touches, d, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!touches[i].transform.IsChildOf(transform) && !touches[i].transform.IsChildOf(autre)) return false;
        return true;
    }
    private static readonly RaycastHit[] touches = new RaycastHit[16];
}
