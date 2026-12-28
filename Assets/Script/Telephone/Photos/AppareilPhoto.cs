using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// L'appareil photo du téléphone (docs/TELEPHONE.md, partie 5) : une vraie caméra posée sur l'objectif. Elle ne calcule rien tant que
/// l'application n'est pas en train de viser. La caméra du jeu donne la direction, comme pour la lampe.
/// </summary>
[DefaultExecutionOrder(104)] // le téléphone est à sa place définitive
[DisallowMultipleComponent]
public class AppareilPhoto : MonoBehaviour
{
    public const int Largeur = 1080, Hauteur = 1440;

    /// <summary>Il cadre.</summary>
    public bool Actif { get; private set; }
    public bool Selfie { get; private set; }
    public bool Flash { get; set; }
    public bool Retardateur { get; set; }
    public float Zoom { get; private set; } = 1f;
    /// <summary>Secondes avant la photo, ou 0.</summary>
    public float Rebours { get; private set; }
    /// <summary>Ce que voit l'objectif.</summary>
    public RenderTexture Viseur { get; private set; }
    public Camera Oeil { get; private set; }
    /// <summary>La photo vient d'être prise. Son image arrive dans l'album quelques images plus tard.</summary>
    public event Action<PhotoPrise> Prise;
    /// <summary>Retard entre l'appui et la photo, en secondes (essais).</summary>
    public float DernierRetard { get; private set; }
    public PhotoPrise Derniere { get; private set; }

    private Telephone telephone;
    private ReglagesTelephone R;
    private ThirdPersonController personnage;
    private Light eclair;
    private bool demande;
    private float demandeA, eclairJusqua, prochainRegard, devantLui;
    private CorpsPNJ vise;

    internal void Preparer(Telephone t) { telephone = t; R = ReglagesTelephone.ParDefaut; personnage = GetComponent<ThirdPersonController>(); moteur = GetComponent<MoteurDeplacement>(); }

    internal void Regler(bool oui)
    {
        if (Actif == oui) return;
        Actif = oui;
        if (personnage != null) personnage.Cadre = oui;
        (Rebours, demande, vise) = (0f, false, null);
        if (oui)
        {
            if (telephone.Lampe.Allumee) telephone.Lampe.Regler(false);
            if (Oeil == null) Fabriquer();
            Viseur = RenderTexture.GetTemporary(Largeur / 2, Hauteur / 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Viseur.name = "Viseur du téléphone";
            Oeil.targetTexture = Viseur;
            Tenir();
            return;
        }
        Oeil.enabled = false;
        Oeil.targetTexture = null;
        RenderTexture.ReleaseTemporary(Viseur);
        Viseur = null;
        if (telephone.AuVolant.Support != null) telephone.AuVolant.Support.Rotule = Vector2.zero;
        if (telephone.Main.Tenu is TelephoneEnMain.Maniere.Photo or TelephoneEnMain.Maniere.Selfie) telephone.Main.Tenir(TelephoneEnMain.Maniere.Ecran);
    }

    // Sur le support de la voiture, sa main tourne la rotule vers ce que regarde le joueur
    private void TournerLaRotule()
    {
        var s = telephone.AuVolant.Support;
        if (s == null || !telephone.AuVolant.Conduit) return;
        var oeil = GameplayCamera;
        if (Selfie || oeil == null) { s.Rotule = Vector2.zero; return; }
        Vector3 d = s.transform.InverseTransformDirection(oeil.forward), n = -s.GetComponent<Habitacle>().Fiche.contacts.Find(c => c.contact == ContactVehicule.SupportTelephone).normale;
        s.Rotule = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -60f, 45f), Mathf.Clamp(Mathf.Asin(d.y) * Mathf.Rad2Deg - Mathf.Asin(n.y) * Mathf.Rad2Deg, -20f, 25f));
    }
    private Transform GameplayCamera => telephone.AuVolant.Voiture != null && Camera.allCamerasCount > 0 && laCamera != null ? laCamera.transform : personnage != null ? personnage.Vue : null;
    private CarCamera laCamera;

    private void Tenir() => telephone.Main.Tenir(Selfie ? TelephoneEnMain.Maniere.Selfie : TelephoneEnMain.Maniere.Photo);
    public void Retourner() { Selfie = !Selfie; Zoom = 1f; if (Actif) Tenir(); }
    public void Zoomer(float de) => Zoom = Mathf.Clamp(Zoom * Mathf.Pow(1.25f, de), 1f, 4f);

    /// <summary>Appuie sur le déclencheur. Avec le retardateur : dans 3 s. Faux si l'album est plein.</summary>
    public bool Declencher()
    {
        if (!Actif || AlbumPhotos.Pleine) return false;
        if (Rebours > 0f) { Rebours = 0f; return true; } // un deuxième appui annule
        if (Retardateur) { Rebours = 3f; return true; }
        (demande, demandeA) = (true, Time.time);
        return true;
    }

    private void Fabriquer()
    {
        Oeil = new GameObject("Objectif du téléphone").AddComponent<Camera>();
        Oeil.transform.SetParent(transform, false);
        Oeil.enabled = false;
        Oeil.nearClipPlane = 0.03f;
        Oeil.farClipPlane = Horizon.Actif != null ? Horizon.Portee : 600f; // en ville, la photo montre aussi le golfe et la montagne
        Oeil.cullingMask = ~(1 << 5); // tout sauf l'interface
        Oeil.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        eclair = new GameObject("Flash").AddComponent<Light>();
        eclair.transform.SetParent(Oeil.transform, false);
        (eclair.type, eclair.spotAngle, eclair.innerSpotAngle, eclair.range, eclair.intensity, eclair.color, eclair.enabled) = (LightType.Spot, 95f, 50f, 9f, R.forceDuFlash, new Color(1f, 0.97f, 0.92f), false);
    }

    private void OnDisable() { if (Actif) Regler(false); }

    private void Update()
    {
        if (!Actif) return;
        telephone.Main.Vise = personnage != null && personnage.Vue != null ? personnage.Vue.forward : transform.forward;
        if (laCamera == null && telephone.AuVolant.Conduit) laCamera = FindAnyObjectByType<CarCamera>();
        TournerLaRotule();
        if (Rebours > 0f && (Rebours -= Time.deltaTime) <= 0f) { Rebours = 0f; (demande, demandeA) = (true, Time.time); }
        if (Time.time > prochainRegard) { Regarder(Time.time - prochainRegard + 0.2f); prochainRegard = Time.time + 0.2f; }
    }

    private void LateUpdate()
    {
        if (Oeil == null || enCours) return;
        var objet = telephone.Objet;
        if (!Actif || objet == null) { Oeil.enabled = false; eclair.enabled = false; return; }
        // L'objectif est en haut du téléphone : au dos, ou au-dessus de l'écran pour un selfie
        Vector3 place = objet.position + objet.up * 0.058f + objet.right * (Selfie ? 0f : -0.018f) + objet.forward * (Selfie ? -0.012f : 0.014f);
        // Le bras traverse un mur : l'objectif reste du bon côté
        Vector3 visage = transform.position + Vector3.up * ((moteur != null ? moteur.Hauteur : 1.75f) * 0.93f), vers = place - visage;
        if (moteur != null && moteur.enabled && !telephone.AuVolant.Conduit && moteur.Rayon(visage, vers.normalized, vers.magnitude + 0.06f, out var mur)) place = visage + vers.normalized * Mathf.Max(0f, mur.distance - 0.06f);
        Oeil.transform.SetPositionAndRotation(place, Selfie ? Quaternion.LookRotation(-objet.forward, objet.up) : objet.rotation);
        Oeil.fieldOfView = 2f * Mathf.Atan(Mathf.Tan((Selfie ? 36f : 32.5f) * Mathf.Deg2Rad) / Zoom) * Mathf.Rad2Deg;
        // Le viseur n'a pas besoin de plus de 30 images par seconde
        prochaineImage -= Time.unscaledDeltaTime;
        Oeil.enabled = (telephone.AuVolant.Conduit || telephone.Main.Lever > 0.5f) && (demande || prochaineImage <= 0f);
        if (Oeil.enabled) prochaineImage = Mathf.Max(0f, prochaineImage + 1f / 30f);
        eclair.enabled = Flash && (demande || Time.time < eclairJusqua);
        if (demande) Prendre();
    }
    private float prochaineImage;
    private bool enCours;
    private MoteurDeplacement moteur;

    // ------------------------------------------------------------------
    // La photo
    // ------------------------------------------------------------------

    // La caméra du téléphone calcule cette image en grand, avec les corps à leur place de cette image
    private async void Prendre()
    {
        demande = false;
        DernierRetard = Time.time - demandeA;
        if (Flash) eclairJusqua = Time.time + 0.12f;
        var p = Derniere = Decrire();
        var rt = RenderTexture.GetTemporary(Largeur, Hauteur, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var petite = RenderTexture.GetTemporary(270, 360, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Oeil.targetTexture = rt;
        if (EtatTelephone.Actuel.reglages.mode != 2) telephone.HautParleur.Jouer(R.photo, 0.6f);
        Prise?.Invoke(p);
        enCours = true;
        try { await Awaitable.EndOfFrameAsync(destroyCancellationToken); }
        catch (OperationCanceledException) { RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(petite); return; }
        finally { enCours = false; }
        Oeil.targetTexture = Viseur; // vide si l'application vient de se fermer
        Oeil.enabled = false;
        Graphics.Blit(rt, petite);
        Developper(p, rt, petite);
    }

    /// <summary>Capture d'un écran de téléphone : elle rejoint l'album, centrée sur du noir.</summary>
    internal static PhotoPrise Capturer(Texture ecran, Vector3 place)
    {
        if (ecran == null || AlbumPhotos.Pleine) return null;
        var p = new PhotoPrise { nom = AlbumPhotos.NouveauNom(), quand = HeureJeu.Total, quartier = Quartier.De(place), place = place };
        var rt = RenderTexture.GetTemporary(Largeur, Hauteur, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var petite = RenderTexture.GetTemporary(270, 360, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        // Toute la hauteur ; les bords de l'écran, noirs, remplissent les côtés
        float large = (float)Largeur / Hauteur / ((float)ecran.width / ecran.height);
        Graphics.Blit(ecran, rt, new Vector2(large, 1f), new Vector2((1f - large) * 0.5f, 0f));
        Graphics.Blit(rt, petite);
        Developper(p, rt, petite);
        return p;
    }

    // L'image est lue et compressée à côté du jeu : aucun à-coup
    private static void Developper(PhotoPrise p, RenderTexture rt, RenderTexture petite)
    {
        byte[] a = null, b = null;
        void Finir()
        {
            if (a == null || b == null) return;
            var tache = Task.Run(() => (Jpg(a, Largeur, Hauteur), Jpg(b, 270, 360)));
            Ranger(p, tache);
        }
        AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, r => { RenderTexture.ReleaseTemporary(rt); if (r.hasError) return; a = r.GetData<byte>().ToArray(); Finir(); });
        AsyncGPUReadback.Request(petite, 0, TextureFormat.RGBA32, r => { RenderTexture.ReleaseTemporary(petite); if (r.hasError) return; b = r.GetData<byte>().ToArray(); Finir(); });
    }

    private static byte[] Jpg(byte[] pixels, int l, int h) => ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)l, (uint)h, 0, 88);

    private static async void Ranger(PhotoPrise p, Task<(byte[], byte[])> tache)
    {
        try
        {
            var (grande, petite) = await tache;
            await Awaitable.MainThreadAsync();
            if (!Application.isPlaying) return;
            AlbumPhotos.Ajouter(p, grande, petite);
        }
        catch (Exception e) { Debug.LogException(e); }
    }

    private PhotoPrise Decrire()
    {
        var o = Oeil.transform;
        var p = new PhotoPrise { nom = AlbumPhotos.NouveauNom(), quand = HeureJeu.Total, quartier = Quartier.De(transform.position), place = transform.position, zoom = Zoom, selfie = Selfie,
            direction = new Vector2(o.eulerAngles.y, Mathf.DeltaAngle(0f, o.eulerAngles.x)) };
        var gens = new List<GameObject>();
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || !c.Squelette.Valide || Part(Points(c.Squelette), c.transform) < R.partVisible) continue;
            gens.Add(c.gameObject);
            p.personnes.Add(c.TryGetComponent<PersonneDuRepertoire>(out var r) && r.Contact != null ? r.Contact.cle : c.name);
        }
        if (Selfie) { gens.Add(gameObject); p.personnes.Insert(0, "moi"); }
        foreach (var v in FindObjectsByType<CarController>())
            if (Part(Points(v), v.transform) >= R.partVisible) { gens.Add(v.gameObject); p.vehicules.Add(v.name.Replace("(Clone)", "").Trim()); }
        // L'acte en cours : ce que quelqu'un de visible vient de faire ou de subir
        for (int i = LaRue.Journal.Count - 1; i >= 0; i--)
        {
            var a = LaRue.Journal[i];
            if (HeureJeu.Total - a.heure > 0.1d) break;
            if (a.victime != null && gens.Contains(a.victime.gameObject) || a.auteur != null && gens.Contains(a.auteur)) { p.acte = a.acte; break; }
        }
        var avant = AlbumPhotos.MemeEndroit(p);
        if (avant != null) p.avant = avant.nom;
        return p;
    }

    private readonly List<Vector3> points = new List<Vector3>();

    private List<Vector3> Points(Squelette s)
    {
        points.Clear();
        points.Add(s.Tete.position + Vector3.up * 0.08f);
        points.Add(s.Colonne[^1].position);
        points.Add(s.Bassin.position);
        for (int c = 0; c < 2; c++) { points.Add(s.Bras[c].milieu.position); points.Add(s.Bras[c].bas.position); points.Add(s.Jambes[c].milieu.position); points.Add(s.Jambes[c].bas.position); }
        return points;
    }

    private List<Vector3> Points(CarController v)
    {
        points.Clear();
        Bounds b = default;
        foreach (var c in v.GetComponentsInChildren<Collider>()) if (!c.isTrigger && c is not WheelCollider) { if (b.size == Vector3.zero) b = c.bounds; else b.Encapsulate(c.bounds); }
        // Les coins d'une boîte sont dans le vide : on les rapproche de la carrosserie
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) points.Add(b.center + Vector3.Scale(b.extents, new Vector3(x * 0.6f, y * 0.4f, z * 0.6f)));
        return points;
    }

    /// <summary>Part visible, de 0 à 1 : dans le cadre, assez près, et rien devant.</summary>
    private float Part(List<Vector3> ou, Transform qui)
    {
        float loin = R.distancePhoto * Zoom;
        int vus = 0;
        foreach (var p in ou)
        {
            Vector3 e = Oeil.WorldToViewportPoint(p);
            if (e.z < 0.05f || e.z > loin || e.x < 0f || e.x > 1f || e.y < 0f || e.y > 1f) continue;
            Vector3 d = p - Oeil.transform.position;
            float reste = d.magnitude;
            bool cache = false;
            int n = Physics.RaycastNonAlloc(Oeil.transform.position, d / reste, touches, reste - 0.02f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n && !cache; i++) { var t = touches[i].collider.transform; cache = !t.IsChildOf(qui) && !t.IsChildOf(transform); }
            if (!cache) vus++;
        }
        return vus / (float)ou.Count;
    }
    private static readonly RaycastHit[] touches = new RaycastHit[24];

    /// <summary>Part visible de cette personne en ce moment (essais).</summary>
    public float PartDe(CorpsPNJ c) => Oeil == null ? 0f : Part(Points(c.Squelette), c.transform);

    // ------------------------------------------------------------------
    // On n'aime pas toujours être photographié
    // ------------------------------------------------------------------

    private void Regarder(float dt)
    {
        CorpsPNJ mieux = null;
        float angle = 14f;
        if (!Selfie && Oeil != null)
            foreach (var c in CorpsPNJ.Tous)
            {
                if (c == null || !c.Debout || !c.Valide || c.TryGetComponent<EtatBlesse>(out var e) && !e.PeutAgir) continue;
                Vector3 d = c.Squelette.Tete.position - Oeil.transform.position;
                if (d.sqrMagnitude > 81f || Vector3.Angle(-Vector3.ProjectOnPlane(d, Vector3.up), c.transform.forward) > 105f) continue; // trop loin, ou de dos
                float a = Vector3.Angle(Oeil.transform.forward, d);
                if (a < angle && PartDe(c) >= R.partVisible) (angle, mieux) = (a, c);
            }
        devantLui = mieux != null && mieux == vise ? devantLui + dt : 0f;
        vise = mieux;
        if (vise != null && devantLui >= 0.8f) { ReactionPhoto.De(vise).Reagir(this); devantLui = -30f; }
    }
}
