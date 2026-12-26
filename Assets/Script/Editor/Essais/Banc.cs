using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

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

    public async Awaitable Attendre(float secondes)
    {
        float fin = Time.time + secondes - 0.0001f;
        while (Time.time < fin) await Awaitable.NextFrameAsync();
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

    public void Brancher()
    {
        foreach (var d in InputSystem.devices.Where(d => d.name.StartsWith("Essai")).ToArray()) InputSystem.RemoveDevice(d);
        fond = InputSystem.settings.backgroundBehavior;
        editeur = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        clavier = InputSystem.AddDevice<Keyboard>("EssaiClavier");
        souris = InputSystem.AddDevice<Mouse>("EssaiSouris");
    }

    public void Debrancher()
    {
        foreach (var d in InputSystem.devices.Where(d => d.name.StartsWith("Essai")).ToArray()) InputSystem.RemoveDevice(d);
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
        Joueur.enabled = true;
        Etats.ToutArreter();
        Moteur.AccroupiVoulu = false;
        Moteur.Corps.enabled = false;
        Joueur.transform.SetPositionAndRotation(pieds, Quaternion.Euler(0f, yaw, 0f));
        Physics.SyncTransforms();
        Moteur.Corps.enabled = true;
        Moteur.Arreter();
        Moteur.Souffle.Remettre(100f);
        Moteur.Souffle.Multiplicateur = 1f;
        Sante.RemettreANeuf();
        Vue.Orienter(yaw, 10f);
        await Image(12); // le temps de se redresser et de toucher le sol
        Moteur.Souffle.Remettre(100f);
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

    public void PhotoMonde(Vector3 depuis, Vector3 cible, float champ = 30f)
    {
        if (appareil == null)
        {
            appareil = new GameObject("Appareil photo des essais").AddComponent<Camera>();
            appareil.enabled = false;
            appareil.nearClipPlane = 0.02f;
        }
        appareil.fieldOfView = champ;
        appareil.transform.position = depuis;
        appareil.transform.LookAt(cible);
        Prendre(appareil);
    }

    /// <summary>Photo de ce que voit le joueur.</summary>
    public void PhotoVue() => Prendre(Oeil);

    private void Prendre(Camera cam)
    {
        if (planche == null || prochaine >= colonnes * lignes) return;
        var rt = RenderTexture.GetTemporary(largeur, hauteur, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var ancienne = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = ancienne;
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
