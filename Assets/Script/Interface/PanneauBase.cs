using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Un panneau de test ouvert avec une touche. Un premier appui montre les lignes, un deuxième libère la souris et montre les
/// interrupteurs et les boutons, un troisième ferme. Les autres scripts ajoutent leurs lignes avec Ajouter.
/// </summary>
public abstract class PanneauBase : MonoBehaviour
{
    protected abstract string Touche { get; }

    private readonly List<(string titre, Func<string> texte)> lignes = new List<(string, Func<string>)>();
    private readonly List<(string nom, Func<bool> lire, Action<bool> ecrire)> interrupteurs = new List<(string, Func<bool>, Action<bool>)>();
    private readonly List<(string nom, Action action)> boutons = new List<(string, Action)>();
    private readonly StringBuilder texte = new StringBuilder();
    private InputAction ouvrir;
    private int mode;
    private GUIStyle style;

    public bool Ouvert => mode > 0;

    public void Ajouter(string titre, Func<string> valeur) => lignes.Add((titre, valeur));
    public void AjouterInterrupteur(string nom, Func<bool> lire, Action<bool> ecrire) => interrupteurs.Add((nom, lire, ecrire));
    public void AjouterBouton(string nom, Action action) => boutons.Add((nom, action));

    protected virtual void Awake() => ouvrir = new InputAction(GetType().Name, InputActionType.Button, "<Keyboard>/" + Touche);

    private void OnEnable() => ouvrir.Enable();
    private void OnDisable() { ouvrir.Disable(); if (mode == 2) GameCursor.SourisLibre = false; mode = 0; }
    private void OnDestroy() => ouvrir.Dispose();

    private void Update()
    {
        if (!ouvrir.WasPressedThisFrame()) return;
        if (mode == 2) GameCursor.SourisLibre = false;
        mode = (mode + 1) % (interrupteurs.Count + boutons.Count > 0 ? 3 : 2);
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
        for (int i = 0; i < boutons.Count; i++)
            if (GUI.Button(new Rect(16f + i % 3 * 172f, y + i / 3 * 28f, 166f, 25f), boutons[i].nom)) boutons[i].action();
    }
}
