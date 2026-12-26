using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Panneau de test du déplacement (touche F2) : état et priorité, allure, vitesse, pente, souffle...
/// Un deuxième appui libère la souris et montre les interrupteurs (couper chaque IK séparément) ; un troisième ferme le panneau.
/// Les autres systèmes ajoutent leurs lignes avec Ajouter et leurs interrupteurs avec AjouterInterrupteur.
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
[DisallowMultipleComponent]
public class PanneauDeplacement : MonoBehaviour
{
    private readonly List<(string titre, Func<string> texte)> lignes = new List<(string, Func<string>)>();
    private readonly List<(string nom, Func<bool> lire, Action<bool> ecrire)> interrupteurs = new List<(string, Func<bool>, Action<bool>)>();
    private readonly StringBuilder texte = new StringBuilder();
    private InputAction ouvrir;
    private int mode;
    private GUIStyle style;

    public bool Ouvert => mode > 0;

    public void Ajouter(string titre, Func<string> valeur) => lignes.Add((titre, valeur));
    public void AjouterInterrupteur(string nom, Func<bool> lire, Action<bool> ecrire) => interrupteurs.Add((nom, lire, ecrire));

    private void Awake()
    {
        ouvrir = new InputAction("PanneauDeplacement", InputActionType.Button, "<Keyboard>/f2");
        var moteur = GetComponent<ThirdPersonController>().Moteur;
        var etats = GetComponent<GestionnaireEtats>();
        Ajouter("État", () => $"{etats.Nom}, priorité {etats.Priorite}" + (etats.Corps != null && etats.Corps.Duree > 0f ? $", {etats.Corps.Progression * 100f:0} %" : "") + (etats.HautLibre ? "" : ", bras pris"));
        Ajouter("Allure", () => $"{moteur.Allure}, {moteur.VitesseSol:0.00} m/s, visée {moteur.VitesseCible:0.00}, rotation {moteur.Rotation:0}°/s, incliné {moteur.Inclinaison:0.0}°");
        Ajouter("Sol", () => moteur.AuSol ? $"pente {moteur.Pente:0}°{(moteur.SurEscalier ? ", escalier" : "")}{(moteur.Glisse ? ", glisse" : "")}" : $"en l'air, {moteur.VitesseVerticale:0.0} m/s");
        Ajouter("Souffle", () => $"{moteur.Souffle.Valeur:0}{(moteur.Souffle.Epuise ? " (épuisé)" : "")}");
        Ajouter("Alertes", () => etats.Alertes.ToString());
    }

    private void OnEnable() => ouvrir.Enable();
    private void OnDisable() { ouvrir.Disable(); if (mode == 2) GameCursor.SourisLibre = false; mode = 0; }
    private void OnDestroy() => ouvrir.Dispose();

    private void Update()
    {
        if (!ouvrir.WasPressedThisFrame()) return;
        if (mode == 2) GameCursor.SourisLibre = false;
        mode = (mode + 1) % (interrupteurs.Count > 0 ? 3 : 2);
        if (mode == 2) GameCursor.SourisLibre = true;
    }

    private void OnGUI()
    {
        if (mode == 0) return;
        style ??= new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.UpperLeft, richText = true, padding = new RectOffset(10, 10, 8, 8), wordWrap = false };
        style.normal.textColor = Color.white;
        texte.Clear();
        foreach (var (titre, valeur) in lignes) texte.Append("<b>").Append(titre).Append("</b> : ").AppendLine(valeur());
        var contenu = new GUIContent(texte.ToString());
        var taille = style.CalcSize(contenu);
        GUI.Box(new Rect(12f, 12f, taille.x, taille.y), contenu, style);
        if (mode != 2) return;
        float y = taille.y + 20f;
        foreach (var (nom, lire, ecrire) in interrupteurs)
        {
            bool avant = lire(), apres = GUI.Toggle(new Rect(16f, y, 320f, 22f), avant, " " + nom);
            if (apres != avant) ecrire(apres);
            y += 24f;
        }
    }
}
