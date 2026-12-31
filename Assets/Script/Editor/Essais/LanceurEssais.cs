using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu « Tunis Noir → Essais » : lance les tests en jeu dans la scène Essai, sans toucher à la scène ouverte dans l'éditeur.
/// Le résultat est écrit dans la console et dans Logs/Essais.txt ; les photos sont dans Logs/Photos.
/// </summary>
public static class LanceurEssais
{
    /// <summary>La scène d'essai, où que son dossier soit rangé.</summary>
    public static string Scene { get { string p = AssetDatabase.GUIDToAssetPath("ad0b43e81a804384f80656ec9a58d643"); return p != "" ? p : "Assets/Scenes/Essai.unity"; } }
    private const string CleFiltre = "TunisNoir.Essais.Filtre", CleQuitter = "TunisNoir.Essais.Quitter";

    [MenuItem("Tunis Noir/Essais/Lancer tous les essais", priority = 40)]
    private static void Tout() => LancerDepuisLeMenu("");
    [MenuItem("Tunis Noir/Essais/Lancer les essais de déplacement", priority = 41)]
    private static void Deplacement() => LancerDepuisLeMenu("Deplacement");

    private static void LancerDepuisLeMenu(string filtre)
    {
        SessionState.SetString(CleFiltre, "=" + filtre);
        SessionState.SetBool(CleQuitter, true);
        if (EditorApplication.isPlaying) Demarrer(filtre, false); else EditorApplication.EnterPlaymode();
    }

    private const string CleFond = "Essais.fond";

    [InitializeOnLoadMethod]
    private static void Ecouter()
    {
        EditorApplication.playModeStateChanged += etat =>
        {
            // Les essais tournent même quand la fenêtre n'est pas devant, mais le réglage du jeu ne change pas
            if (etat == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(CleFond, false)) { PlayerSettings.runInBackground = false; SessionState.EraseBool(CleFond); }
            if (etat is PlayModeStateChange.EnteredEditMode or PlayModeStateChange.EnteredPlayMode) Banc.ToutRendre();
            if (etat != PlayModeStateChange.EnteredPlayMode) return;
            string filtre = SessionState.GetString(CleFiltre, "");
            SessionState.EraseString(CleFiltre);
            if (filtre.StartsWith("=")) Demarrer(filtre.Substring(1), SessionState.GetBool(CleQuitter, false));
        };
    }

    private static readonly string[] avecAffichage = { "Conduite", "Vitesse", "Vie", "Passages", "Sillage", "Nuit", "Vibration", "ReglagesConduite", "Soleil", "Tunnels", "Chaleur", "Defauts", "DefautsEntree", "Melange", "Cout", "CinqMinutes" };

    /// <summary>
    /// Lance les essais, une fois en jeu. filtre : groupes ou noms de tests séparés par des virgules (vide = tous).
    /// </summary>
    public static async void Demarrer(string filtre, bool quitterApres)
    {
        if (!Application.runInBackground) SessionState.SetBool(CleFond, true);
        Application.runInBackground = true;
        var banc = new Banc();
        // Une erreur du jeu pendant un essai est un échec, même si l'essai se termine bien
        string derniere = null;
        void Surveiller(string message, string pile, LogType type)
        {
            if (type != LogType.Exception || message == derniere) return;
            derniere = message;
            banc.Vrai("aucune erreur dans le jeu", false, message + " " + pile.Split('\n').FirstOrDefault(l => l.Contains("Assets/Script")));
        }
        Application.logMessageReceived += Surveiller;
        try
        {
            EditorSceneManager.LoadSceneInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) await Awaitable.NextFrameAsync();
            Trouver(banc);
            banc.Brancher();
            await banc.Image(2);

            var mots = filtre.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(m => m.Trim()).ToArray();
            var tests = TypeCache.GetMethodsWithAttribute<EssaiAttribute>()
                .Select(m => (methode: m, essai: m.GetCustomAttribute<EssaiAttribute>()))
                .Where(t => mots.Length == 0 && !t.essai.Groupe.StartsWith("Photos") || mots.Any(m => t.essai.Groupe == m || t.methode.Name == m))
                .OrderBy(t => t.essai.Ordre).ThenBy(t => t.methode.Name);

            foreach (var (methode, essai) in tests)
            {
                banc.TestEnCours = methode.Name;
                if (!essai.Groupe.StartsWith("Goulette") && SceneManager.GetActiveScene().path == SceneGoulette.Chemin) await RevenirDansEssai(banc);
                TelephoneNeuf();
                // Les essais d'avant FLOU_DE_VITESSE comparent le corps à la place calculée de la voiture : ils se passent du décalage d'affichage
                // Le petit défaut de la voiture d'essai fausserait les autres mesures (un phare à 94 %, par exemple)
                DefautVehicule.Actif = essai.Groupe is "Conduite" or "Defauts" or "DefautsEntree" or "CinqMinutes" or "Cout";
                AffichageFluide.Actif = essai.Groupe.StartsWith("Photos") || avecAffichage.Contains(essai.Groupe);
                try { await (Awaitable)methode.Invoke(null, new object[] { banc }); }
                catch (Exception e) { banc.Vrai("sans erreur", false, (e.InnerException ?? e).ToString()); }
                banc.ToutRelacher();
                if (!EditorApplication.isPlaying) return;
            }
        }
        catch (Exception e) { Debug.LogError("[T] ECHEC lanceur : " + e); }
        finally
        {
            banc.Debrancher();
            Application.logMessageReceived -= Surveiller;
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
        }
        string bilan = $"BILAN {banc.Reussis} OK, {banc.Rates} echecs";
        File.WriteAllText("Logs/Essais.txt", bilan + "\n" + banc.Rapport);
        Debug.Log("[T] " + bilan);
        Debug.Log("[T] DONE");
        if (quitterApres) EditorApplication.ExitPlaymode();
    }

    // Chaque essai commence avec un téléphone neuf : ni crédit, ni contact, ni réglage laissé par le précédent
    private static void TelephoneNeuf()
    {
        if (!EtatTelephone.Dossier.Contains("essais_telephone")) return; // jamais la partie du joueur
        if (File.Exists(EtatTelephone.Fichier)) File.Delete(EtatTelephone.Fichier);
        EtatTelephone.Charger();
        // La météo est tirée au sort : une alerte à l'orage au milieu d'un essai s'ajouterait aux messages qu'il compte
        Climat.ToujoursCalme = true;
        Climat.Calendrier.D.depart = Climat.Calendrier.D.saison = Saison.Automne; // la lumière et la chaleur que ces essais ont toujours connues
        Climat.Oublier();
        Meteo.Actif = false; // ceux de la météo la rendent
        Messagerie.Recaler(); Portefeuille.Recaler(); Climat.Recaler(); MessagerieChut.Recaler(); CanauxDeChut.Recaler();
    }

    // Un essai précédent est resté dans la ville : les autres comptent sur la scène d'essai
    private static async Awaitable RevenirDansEssai(Banc b)
    {
        b.Debrancher();
        EditorSceneManager.LoadSceneInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
        for (int i = 0; i < 6; i++) await Awaitable.NextFrameAsync();
        Trouver(b);
        b.Brancher();
        HeureJeu.Regler(1, 10f);
        await b.Image(2);
    }

    private static void Trouver(Banc b)
    {
        b.Joueur = UnityEngine.Object.FindAnyObjectByType<ThirdPersonController>();
        Relier(b);
    }

    public static void Relier(Banc b)
    {
        b.Moteur = b.Joueur.Moteur;
        b.Souffle = b.Moteur.Souffle;
        b.Sante = b.Joueur.GetComponent<Sante>();
        b.Vue = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCamera>();
        b.Oeil = b.Vue.GetComponent<Camera>();
        b.Etats = b.Joueur.Etats;
        b.Inventaire = b.Joueur.GetComponent<InventaireArmes>();
        b.Arme = b.Joueur.GetComponent<ArmeAFeu>();
        b.Posture = b.Joueur.GetComponent<PostureTir>();
    }
}
