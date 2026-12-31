using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

/// <summary>
/// Le banc d'essai donné à chaque test : le joueur, une fausse manette, un faux clavier, le temps et les vérifications.
/// Le temps est simulé (60 images par seconde de jeu) : les tests vont plus vite que la réalité et donnent toujours le même résultat.
/// </summary>
public sealed class Banc
{
    public ThirdPersonController Joueur;
    public MoteurDeplacement Moteur;
    public Souffle Souffle;
    public Sante Sante;
    public ThirdPersonCamera Vue;
    public Camera Oeil;
    public GestionnaireEtats Etats;
    public InventaireArmes Inventaire;
    public ArmeAFeu Arme;
    public PostureTir Posture;

    public int Reussis, Rates;
    public readonly StringBuilder Rapport = new StringBuilder();
    public string TestEnCours = "";

    // ------------------------------------------------------------------
    // Vérifications
    // ------------------------------------------------------------------

    public void Vrai(string nom, bool condition, string detail = "")
    {
        if (condition) Reussis++; else Rates++;
        Ecrire((condition ? "OK    " : "ECHEC ") + TestEnCours + " : " + nom + (detail != "" ? "  (" + detail + ")" : ""));
    }

    public void Egal(string nom, float obtenu, float attendu, float tolerance) =>
        Vrai(nom, Mathf.Abs(obtenu - attendu) <= tolerance, $"{obtenu:0.###}, attendu {attendu:0.###} à {tolerance:0.###} près");

    public void Vrai(string nom, bool condition, float mesure) => Vrai(nom, condition, mesure.ToString("0.##"));

    public void Egal(string nom, object obtenu, object attendu) => Vrai(nom, Equals(obtenu, attendu), Equals(obtenu, attendu) ? "" : $"{obtenu ?? "rien"}, attendu {attendu ?? "rien"}");

    public void Note(string texte) => Ecrire("      " + TestEnCours + " : " + texte);

    private void Ecrire(string ligne)
    {
        Rapport.AppendLine(ligne);
        Debug.Log("[T] " + ligne);
    }

    // ------------------------------------------------------------------
    // Temps
    // ------------------------------------------------------------------

    public async Awaitable Image(int nombre = 1) { for (int i = 0; i < nombre; i++) await Awaitable.NextFrameAsync(); }

    /// <summary>
    /// Attend la fin de l'image, quand le corps a sa pose définitive (animation et IK faites).
    /// À utiliser pour mesurer les os ou prendre une photo : avec Image(), la racine a déjà avancé d'une image.
    /// </summary>
    public Awaitable FinImage()
    {
        var a = new AwaitableCompletionSource();
        finDImage.Add(a);
        return a.Awaitable;
    }

    private readonly List<AwaitableCompletionSource> finDImage = new List<AwaitableCompletionSource>();
    private struct FinDImageDesEssais { }

    private void SignalerLaFin()
    {
        if (finDImage.Count == 0) return;
        var l = finDImage.ToArray();
        finDImage.Clear();
        foreach (var a in l) a.SetResult();
    }

    // Ajoute (ou retire) un appel après tous les LateUpdate
    private void Boucle(bool ajouter)
    {
        var boucle = PlayerLoop.GetCurrentPlayerLoop();
        for (int i = 0; i < boucle.subSystemList.Length; i++)
        {
            if (boucle.subSystemList[i].type != typeof(PreLateUpdate)) continue;
            var l = boucle.subSystemList[i].subSystemList.Where(s => s.type != typeof(FinDImageDesEssais)).ToList();
            if (ajouter) l.Add(new PlayerLoopSystem { type = typeof(FinDImageDesEssais), updateDelegate = SignalerLaFin });
            boucle.subSystemList[i].subSystemList = l.ToArray();
        }
        PlayerLoop.SetPlayerLoop(boucle);
    }

    public async Awaitable Attendre(float secondes)
    {
        // Toujours au moins une image : une boucle qui attend « 0 seconde » figerait l'éditeur
        float fin = Time.time + secondes - 0.0001f;
        do await Awaitable.NextFrameAsync(); while (Time.time < fin);
    }

    /// <summary>Attend qu'une chose arrive. Renvoie le temps passé, ou -1 si elle n'arrive pas.</summary>
    public async Awaitable<float> Jusqua(Func<bool> condition, float maximum)
    {
        float debut = Time.time;
        while (!condition())
        {
            if (Time.time - debut > maximum) return -1f;
            await Awaitable.NextFrameAsync();
        }
        return Time.time - debut;
    }

    // ------------------------------------------------------------------
    // Fausses commandes
    // ------------------------------------------------------------------

    private Keyboard clavier;
    private Mouse souris;
    private Gamepad manette;
    private readonly HashSet<Key> touches = new HashSet<Key>();
    private bool gauche, droite, milieu;
    private GamepadState etatManette;
    private InputSettings.BackgroundBehavior fond;
    private InputSettings.EditorInputBehaviorInPlayMode editeur;

    private InputDevice[] vrais = Array.Empty<InputDevice>();

    private int cadence = -1;
    private static Banc branche;

    /// <summary>Un essai interrompu en route ne se termine jamais : on rend quand même le clavier, la souris et les réglages.</summary>
    public static void ToutRendre()
    {
        branche?.Debrancher();
        foreach (var d in InputSystem.devices.Where(d => d.native && !d.enabled).ToArray()) InputSystem.EnableDevice(d);
    }

    public void Brancher()
    {
        branche = this;
        cadence = Application.targetFrameRate;
        Application.targetFrameRate = 60; // le PC ne chauffe pas pour rien
        TailleImage.Actif = ChoixDeQualite.Actif = false; // les essais mesurent la pleine taille
        ExpositionJeu.Actif = false; // l'image brute ; ceux de la lumière la rendent
        JourEtNuit.Actif = false; // la même lumière pour tous les essais ; ceux du soleil la rendent
        // Jamais la vraie partie du joueur : les essais ont leur propre dossier
        EtatTelephone.Dossier = Path.Combine(Application.temporaryCachePath, "essais_telephone");
        if (Directory.Exists(EtatTelephone.Dossier)) Directory.Delete(EtatTelephone.Dossier, true);
        EtatTelephone.Charger();
        foreach (var d in InputSystem.devices.Where(d => d.name.StartsWith("Essai")).ToArray()) InputSystem.RemoveDevice(d);
        // Quelqu'un peut se servir du PC pendant les essais : la vraie souris et le vrai clavier ne doivent pas jouer à la place du banc
        vrais = InputSystem.devices.Where(d => d.enabled).ToArray();
        foreach (var d in vrais) InputSystem.DisableDevice(d);
        fond = InputSystem.settings.backgroundBehavior;
        editeur = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        Boucle(true);
        clavier = InputSystem.AddDevice<Keyboard>("EssaiClavier");
        souris = InputSystem.AddDevice<Mouse>("EssaiSouris");
        InputSystem.onDeviceChange += SurPeripherique;
        Application.focusChanged += SurFenetre;
        InputSystem.onBeforeUpdate += GarderLesTouches;
        InputSystem.onAfterUpdate += RemettreLesTouches;
    }

    private static readonly System.Reflection.FieldInfo editeurActif = typeof(InputSystem).Assembly.GetType("UnityEngine.InputSystem.InputManager")?.GetField("m_EditorIsActive", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    private static readonly System.Reflection.PropertyInfo gestionnaire = typeof(InputSystem).GetProperty("manager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);

    // Quand la fenêtre de Unity revient devant, le système d'entrées remet tous les périphériques à zéro : les touches du banc se relâcheraient au milieu d'un essai.
    // On lui fait croire que la fenêtre n'a pas changé.
    private static void GarderLesTouches()
    {
        if (editeurActif == null || gestionnaire == null) return;
        editeurActif.SetValue(gestionnaire.GetValue(null), UnityEditorInternal.InternalEditorUtility.isApplicationActive);
    }

    // Filet de sécurité : si elles ont quand même été relâchées, elles sont remises dans la même image
    private void RemettreLesTouches()
    {
        if (clavier == null || !clavier.added || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        if (souris != null && souris.added && ((droite && !souris.rightButton.isPressed && droiteVue) || (gauche && !souris.leftButton.isPressed && gaucheVue)))
        {
            Note("Unity a relâché la souris : remise");
            var s = new MouseState();
            if (gauche) s = s.WithButton(MouseButton.Left);
            if (droite) s = s.WithButton(MouseButton.Right);
            if (milieu) s = s.WithButton(MouseButton.Middle);
            InputState.Change(souris, s);
        }
        if (souris != null && souris.added) (droiteVue, gaucheVue) = (droite && souris.rightButton.isPressed, gauche && souris.leftButton.isPressed);
        foreach (var k in touches)
        {
            if (clavier[k].isPressed) continue;
            Note("Unity a relâché les touches : remises");
            InputState.Change(clavier, new KeyboardState(touches.ToArray()));
            return;
        }
    }

    private bool droiteVue, gaucheVue; // le bouton a bien été vu enfoncé : s'il ne l'est plus, ce n'est pas nous

    // Une souris rebranchée ou réveillée pendant un essai fausserait le résultat : on la coupe aussi, et on l'écrit
    private void SurPeripherique(InputDevice d, InputDeviceChange quoi)
    {
        if (d.name.StartsWith("Essai") || quoi is not (InputDeviceChange.Added or InputDeviceChange.Enabled or InputDeviceChange.Reconnected)) return;
        Note($"périphérique : {d.name} ({quoi})");
        if (!d.enabled) return;
        InputSystem.DisableDevice(d);
        if (!vrais.Contains(d)) vrais = vrais.Append(d).ToArray();
    }

    private void SurFenetre(bool devant) => Note(devant ? "la fenêtre de Unity passe devant" : "la fenêtre de Unity passe derrière");

    public void Debrancher()
    {
        if (branche != this) return; // déjà fait
        branche = null;
        Boucle(false);
        InputSystem.onDeviceChange -= SurPeripherique;
        Application.focusChanged -= SurFenetre;
        InputSystem.onBeforeUpdate -= GarderLesTouches;
        InputSystem.onAfterUpdate -= RemettreLesTouches;
        Application.targetFrameRate = cadence;
        foreach (var d in InputSystem.devices.Where(d => d.name.StartsWith("Essai")).ToArray()) InputSystem.RemoveDevice(d);
        foreach (var d in vrais) if (d.added) InputSystem.EnableDevice(d);
        vrais = Array.Empty<InputDevice>();
        InputSystem.settings.backgroundBehavior = fond;
        InputSystem.settings.editorInputBehaviorInPlayMode = editeur;
    }

    private void Clavier() => InputSystem.QueueStateEvent(clavier, new KeyboardState(touches.ToArray()));
    public void Appuyer(params Key[] k) { foreach (var x in k) touches.Add(x); Clavier(); }
    public void Relacher(params Key[] k) { foreach (var x in k) touches.Remove(x); Clavier(); }
    public async Awaitable Taper(Key k) { Appuyer(k); await Image(2); Relacher(k); await Image(1); }

    public void Souris(Vector2 delta = default, float molette = 0f)
    {
        var s = new MouseState { delta = delta, scroll = new Vector2(0f, molette) };
        if (gauche) s = s.WithButton(MouseButton.Left);
        if (droite) s = s.WithButton(MouseButton.Right);
        if (milieu) s = s.WithButton(MouseButton.Middle);
        InputSystem.QueueStateEvent(souris, s);
    }
    public void ClicGauche(bool b) { gauche = b; Souris(); }
    public void ClicDroit(bool b) { droite = b; Souris(); }
    public void ClicMilieu(bool b) { milieu = b; Souris(); }

    public Gamepad Manette => manette ??= InputSystem.AddDevice<Gamepad>("EssaiManette");
    public void Sticks(Vector2 gaucheStick, Vector2 droitStick = default)
    {
        var m = Manette;
        etatManette.leftStick = gaucheStick;
        etatManette.rightStick = droitStick;
        InputSystem.QueueStateEvent(m, etatManette);
    }
    public void Bouton(GamepadButton b, bool enfonce)
    {
        var m = Manette;
        etatManette = etatManette.WithButton(b, enfonce);
        InputSystem.QueueStateEvent(m, etatManette);
    }
    public async Awaitable TaperBouton(GamepadButton b) { Bouton(b, true); await Image(2); Bouton(b, false); await Image(1); }

    public void ToutRelacher()
    {
        touches.Clear();
        gauche = droite = milieu = false;
        Clavier();
        Souris();
        if (manette == null) return;
        etatManette = default;
        InputSystem.QueueStateEvent(manette, etatManette);
    }

    // ------------------------------------------------------------------
    // Le joueur
    // ------------------------------------------------------------------

    /// <summary>Pose le joueur ici, à l'arrêt, reposé et en pleine forme, la caméra derrière lui.</summary>
    public async Awaitable Placer(Vector3 pieds, float yaw = 0f)
    {
        ToutRelacher();
        Time.captureDeltaTime = 1f / 60f;
        Time.timeScale = 1f;
        if (Joueur.TryGetComponent<PlayerVehicleInteraction>(out var voitures)) voitures.DescendreToutDeSuite(pieds);
        if (Joueur.TryGetComponent<PlayerRagdoll>(out var mou)) mou.RemettreDebout();
        Joueur.enabled = true;
        // L'allure par défaut est le trot : un essai précédent a pu choisir la marche
        if (Joueur.TryGetComponent<CommandesJoueur>(out var ordres) && ordres.MarcheChoisie) await Taper(Key.LeftAlt);
        Etats.ToutArreter();
        if (Joueur.TryGetComponent<AnimationCorps>(out var gestes) && gestes.GesteEnCours != null) gestes.FinirLeGeste(0.05f);
        Moteur.AccroupiVoulu = false;
        Moteur.Corps.enabled = false;
        Joueur.transform.SetPositionAndRotation(pieds, Quaternion.Euler(0f, yaw, 0f));
        Physics.SyncTransforms();
        Moteur.Corps.enabled = true;
        Moteur.Arreter();
        Moteur.Souffle.Remettre(100f);
        Moteur.Souffle.Multiplicateur = 1f;
        Sante.RemettreANeuf();
        Moteur.FacteurMilieu = 1f;
        AmbianceConducteur.Active = PassagerVoiture.Automatique = false; // rien au hasard pendant les essais
        if (Joueur.TryGetComponent<Desequilibre>(out var hasard)) hasard.chances = Vector2.zero; // aucun trébuchement au hasard dans les essais
        Vue.Orienter(yaw, 10f);
        await Image(12); // le temps de se redresser et de toucher le sol
        Moteur.Souffle.Remettre(100f);
    }

    /// <summary>Le banc et la caméra suivent ce joueur à la place de l'ancien.</summary>
    public void ChangerDeJoueur(ThirdPersonController nouveau)
    {
        ToutRelacher();
        Joueur = nouveau;
        LanceurEssais.Relier(this);
        Vue.Cible = nouveau;
    }

    /// <summary>Met un Glock plein dans les mains du joueur, sans enrayage possible.</summary>
    public async Awaitable Armer()
    {
        await Placer(Vector3.zero);
        Arme.tirageEnrayage = () => 1f;
        if (Inventaire.NombreDeCases < 2)
            Inventaire.Ajouter(UnityEditor.AssetDatabase.LoadAssetAtPath<FicheArme>("Assets/Weapons/Glock17/FicheGlock17.asset"), null, null);
        if (Inventaire.CaseEnMain == 0) { Inventaire.Choisir(1); await Attendre(1.5f); }
        Arme.RemplirLesMunitions();
    }

    public Vector3 Pos => Joueur.transform.position;
    public float Yaw => Joueur.transform.eulerAngles.y;

    // ------------------------------------------------------------------
    // Photos (dossier Logs/Photos, ignoré par Git)
    // ------------------------------------------------------------------

    private Texture2D planche;
    private int largeur, hauteur, colonnes, lignes, prochaine;
    private Camera appareil;

    public void OuvrirPlanche(int l, int h, int c, int nombreDeLignes)
    {
        (largeur, hauteur, colonnes, lignes, prochaine) = (l, h, c, nombreDeLignes, 0);
        planche = new Texture2D(l * c, h * nombreDeLignes, TextureFormat.RGB24, false);
    }

    /// <summary>Photo depuis un point placé autour du joueur (repère du joueur).</summary>
    public void Photo(Vector3 depuis, Vector3 cible, float champ = 30f) =>
        PhotoMonde(Joueur.transform.TransformPoint(depuis), Joueur.transform.TransformPoint(cible), champ);

    public void PhotoMonde(Vector3 depuis, Vector3 cible, float champ = 30f, bool effets = false)
    {
        if (appareil == null)
        {
            appareil = new GameObject("Appareil photo des essais").AddComponent<Camera>();
            appareil.enabled = false;
            appareil.nearClipPlane = 0.02f;
        }
        // Une caméra éteinte ne « voit » personne : sans cela, les corps auraient une image de retard sur ce qu'ils tiennent
        foreach (var s in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>()) s.forceMatrixRecalculationPerRender = true;
        appareil.fieldOfView = champ;
        UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(appareil).renderPostProcessing = effets;
        appareil.transform.position = depuis;
        appareil.transform.LookAt(cible);
        Prendre(appareil);
    }

    /// <summary>L'écran du jeu tel que le joueur le voit, interface comprise.</summary>
    public void Ecran(string nom)
    {
        System.IO.Directory.CreateDirectory("Logs/Photos");
        ScreenCapture.CaptureScreenshot("Logs/Photos/" + nom + ".png");
    }

    /// <summary>Une seule photo dans son fichier, depuis un point du monde.</summary>
    public void Cliche(string nom, Vector3 depuis, Vector3 cible, float champ = 30f, int l = 640, int h = 640)
    {
        OuvrirPlanche(l, h, 1, 1);
        PhotoMonde(depuis, cible, champ);
        FermerPlanche(nom);
    }

    /// <summary>Suite de photos pendant que le jeu continue : « images » photos toutes les « pas » secondes, vues de côté (90), de face (0)...</summary>
    public async Awaitable Film(string nom, int images, float pas, float azimut = 90f, float distance = 4f, int parLigne = 8, int cote = 220, float hauteurVisee = 0.95f, float champ = 32f, bool fixe = false)
    {
        // fixe : l'azimut est celui du monde (0 = +z), la caméra ne tourne pas avec le personnage
        OuvrirPlanche(cote, cote, parLigne, (images + parLigne - 1) / parLigne);
        for (int i = 0; i < images; i++)
        {
            await FinImage();
            Vector3 cible = Pos + Vector3.up * hauteurVisee;
            PhotoMonde(cible + Quaternion.Euler(8f, (fixe ? 0f : Yaw) + azimut + 180f, 0f) * Vector3.back * distance, cible, champ);
            if (i < images - 1) await Attendre(pas);
        }
        FermerPlanche(nom);
    }

    // Quelques endroits de la scène d'essai
    public Vector3 SurPente20(float loin = 6f) => new Vector3(40f, loin * Mathf.Tan(20f * Mathf.Deg2Rad) + 0.05f, loin);
    public Vector3 SurEscalier(int marche = 6) => new Vector3(56f, marche * 0.18f + 0.03f, (marche - 0.5f) * 0.3f);
    public Vector3 PiedDeLEscalier(float recul = 2f) => new Vector3(56f, 0f, -recul);

    /// <summary>Photo de ce que voit le joueur.</summary>
    public void PhotoVue() => Prendre(Oeil);

    private void Prendre(Camera cam)
    {
        if (planche == null || prochaine >= colonnes * lignes) return;
        var rt = RenderTexture.GetTemporary(largeur, hauteur, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var ancienne = cam.targetTexture;
        // URP dessine dans le format de l'image demandée : en 8 bits, tout ce qui brille serait plafonné
        var large = RenderTexture.GetTemporary(largeur, hauteur, 24, RenderTextureFormat.ARGBHalf);
        cam.targetTexture = large;
        cam.Render();
        cam.targetTexture = ancienne;
        Graphics.Blit(large, rt);
        RenderTexture.ReleaseTemporary(large);
        RenderTexture.active = rt;
        planche.ReadPixels(new Rect(0, 0, largeur, hauteur), prochaine % colonnes * largeur, (lignes - 1 - prochaine / colonnes) * hauteur);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        prochaine++;
    }

    public void FermerPlanche(string nom)
    {
        if (planche == null) return;
        planche.Apply();
        Directory.CreateDirectory("Logs/Photos");
        File.WriteAllBytes($"Logs/Photos/{nom}.jpg", planche.EncodeToJPG(88));
        UnityEngine.Object.Destroy(planche);
        planche = null;
    }
}

/// <summary>Un test : méthode « static async Awaitable Nom(Banc b) ».</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class EssaiAttribute : Attribute
{
    public readonly string Groupe;
    public readonly int Ordre;
    /// <summary>groupe : mécanique testée. ordre : les petits passent en premier.</summary>
    public EssaiAttribute(string groupe, int ordre = 0) { Groupe = groupe; Ordre = ordre; }
}
