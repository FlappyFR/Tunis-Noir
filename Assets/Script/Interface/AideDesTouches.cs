using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// OUTIL DE DÉVELOPPEMENT : les touches possibles du moment, à droite de l'écran. F6 : montrer ou cacher.
/// À la sortie du jeu, supprimer ce fichier suffit : rien d'autre ne l'utilise.
/// </summary>
public class AideDesTouches : MonoBehaviour
{
    private Text texte;
    private RectTransform cadre;
    private CanvasGroup groupe;
    private string moment = "";
    private bool visible = true;
    private float prochain;

    private Telephone telephone;
    private PlayerVehicleInteraction voiture;
    private InventaireArmes armes;
    private RoueDesArmes roue;
    private AuDistributeur billets;
    private Nage nage;
    private ACouvert couvert;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer()
    {
        // Son propre Canvas : il reste d'une scène à l'autre
        var toile = new GameObject("Aide des touches (dev)") { layer = 5 };
        DontDestroyOnLoad(toile);
        var canvas = toile.AddComponent<Canvas>();
        (canvas.renderMode, canvas.sortingOrder) = (RenderMode.ScreenSpaceOverlay, 9);
        var echelle = toile.AddComponent<CanvasScaler>();
        (echelle.uiScaleMode, echelle.referenceResolution, echelle.matchWidthOrHeight) = (CanvasScaler.ScaleMode.ScaleWithScreenSize, new Vector2(1920f, 1080f), 1f);
        var cadre = InterfaceJeu.Cadre("Liste", toile.transform, new Vector2(1f, 0.5f), new Vector2(-18f, 40f), new Vector2(430f, 700f));
        var a = toile.AddComponent<AideDesTouches>();
        a.groupe = toile.AddComponent<CanvasGroup>();
        a.groupe.blocksRaycasts = a.groupe.interactable = false;
        a.cadre = cadre;
        cadre.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 0.6f);
        a.texte = InterfaceJeu.Texte("Touches", cadre, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(560f, 700f), 18, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.82f));
        a.texte.supportRichText = true;
        a.texte.lineSpacing = 1.12f;
        a.texte.verticalOverflow = VerticalWrapMode.Overflow;
        var o = a.texte.gameObject.AddComponent<Outline>();
        (o.effectColor, o.effectDistance) = (new Color(0f, 0f, 0f, 0.7f), new Vector2(1.2f, 1.2f));
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame) { visible = !visible; groupe.alpha = visible ? 1f : 0f; }
        if (!visible || Time.unscaledTime < prochain) return;
        prochain = Time.unscaledTime + 0.15f;
        if (telephone == null)
        {
            telephone = Telephone.DuJoueur;
            if (telephone == null) return;
            voiture = telephone.GetComponent<PlayerVehicleInteraction>();
            armes = telephone.GetComponent<InventaireArmes>();
            roue = telephone.GetComponent<RoueDesArmes>();
            billets = telephone.GetComponent<AuDistributeur>();
            nage = telephone.GetComponent<Nage>();
            couvert = telephone.GetComponent<ACouvert>();
        }
        string m = Moment();
        if (Gamepad.current != null) m += " +";
        if (ParapluieDuJoueur.DuJoueur != null && ParapluieDuJoueur.DuJoueur.P.Possede) m += " "; // une ligne de plus
        if (m == moment) return;
        moment = m;
        texte.text = Ecrire(m.TrimEnd('+', ' '), Gamepad.current != null);
        cadre.sizeDelta = new Vector2(texte.preferredWidth + 28f, texte.preferredHeight + 24f);
        // Le téléphone s'affiche à droite : la liste se pousse
        cadre.anchoredPosition = new Vector2(telephone.Ouvert || telephone.Appels.EnCours ? -400f : -18f, 40f);
    }

    private string Moment()
    {
        bool auVolant = voiture != null && voiture.IsInVehicle;
        if (telephone.Appels.Entrant) return "Appel entrant";
        if (telephone.Appels.EnCours) return auVolant ? "Appel en voiture" : "Appel";
        if (telephone.Ouvert && telephone.TryGetComponent<AppareilPhoto>(out var p) && p.Actif) return "Appareil photo";
        if (telephone.Ouvert) return auVolant ? "Téléphone en voiture" : "Téléphone";
        if (auVolant) return "En voiture";
        if (billets != null && billets.Actuelle != AuDistributeur.Etape.Rien) return "Distributeur";
        if (nage != null && nage.EnCours) return "Dans l'eau";
        if (roue != null && roue.Ouverte) return "Roue des armes";
        if (couvert != null && couvert.EnCours) return "À couvert";
        return armes != null && armes.ArmeSortie ? "À pied, armé" : "À pied";
    }

    // Le nom de la touche sur le clavier branché : « w » devient Z en AZERTY
    private static string N(string touches)
    {
        var s = new StringBuilder();
        foreach (string t in touches.Split(' '))
        {
            if (s.Length > 0) s.Append(' ');
            s.Append(t.Length == 1 && t[0] is >= 'a' and <= 'z' && Keyboard.current != null ? Keyboard.current[Key.A + (t[0] - 'a')].displayName.ToUpper() : t);
        }
        return s.ToString();
    }

    private static string Ecrire(string moment, bool manette)
    {
        var s = new StringBuilder($"<b><color=#F2C66D>{moment}</color></b>\n");
        // action, clavier (lettres du clavier QWERTY, traduites), manette
        void L(string action, string clavier, string bouton = "") => s.Append(action).Append("   <b>").Append(N(clavier)).Append("</b>").Append(manette && bouton != "" ? $"  <color=#8FC7E8>{bouton}</color>" : "").Append('\n');
        void Bouger() { L("Marcher, courir", "w a s d", "stick G"); L("Caméra", "Souris", "stick D"); }
        switch (moment)
        {
            case "À pied":
            case "À pied, armé":
                bool arme = moment != "À pied";
                Bouger();
                L("Marche lente (oui, non)", "Alt"); L("Sprint", "Maj", "L3"); L("Sauter, escalader", "Espace", "A"); L("S'accroupir, glisser", "Ctrl / c", "R3");
                L("Se mettre à couvert", "q", "RB");
                L("Monter, ramasser, ouvrir, soigner", "e", "Y");
                if (arme) { L("Viser", "Clic droit", "LT"); L("Tirer", "Clic gauche", "RT"); L("Recharger", "r", "X"); L("Lâcher l'arme", "g"); L("Changer d'épaule", "t", "croix G"); }
                L("Armes", "1 à 8 / molette"); L("Roue des armes", "Tab (tenir)", "LB (tenir)");
                L("Bandage", "b", "croix bas"); L("Barre de vie", "h", "croix haut"); L("Regarder autour", "Clic molette", "croix haut");
                if (!arme) L("Saluer", "g", "croix G");
                if (ParapluieDuJoueur.DuJoueur != null && ParapluieDuJoueur.DuJoueur.P.Possede) L("Parapluie", "p", "croix G (tenir)");
                L("Téléphone", "f", "croix D"); L("Lampe", "f (tenir)", "croix D (tenir)");
                break;
            case "À couvert":
                Bouger(); L("Quitter le mur", "q", "RB"); L("Sortir pour viser", "Clic droit", "LT"); L("Tirer", "Clic gauche", "RT"); L("Recharger", "r", "X"); L("Passer par-dessus", "Espace", "A"); L("Changer d'épaule", "t", "croix G");
                break;
            case "Roue des armes":
                L("Choisir", "Souris", "stick D"); L("Prendre", "Relâcher Tab", "relâcher LB"); L("Annuler", "Clic droit", "B");
                break;
            case "Dans l'eau":
                Bouger(); L("Nager vite", "Maj", "L3"); L("Remonter, sortir de l'eau", "Espace", "A"); L("Plonger", "Ctrl / c", "R3");
                break;
            case "En voiture":
                L("Accélérer, freiner", "w s", "RT LT"); L("Tourner", "a d", "stick G"); L("Frein à main", "Espace", "A"); L("Sortir", "e", "Y");
                L("Changer de vue", "v", "Select"); L("Regarder derrière", "Ctrl / c", "R3");
                L("Klaxon", "h", "L3"); L("Phares", "l", "croix haut (tenir)"); L("Clignotants", ", ;", "LB + croix G / D"); L("Feux de détresse", ", + ;", "LB + croix bas");
                L("Ceinture", "x", "croix G (tenir)"); L("Vitre", "b", "croix bas (tenir)"); L("Essuie-glaces", "o", "LB + croix haut");
                L("Station suivante, précédente", "r / Maj + r", "croix D / G"); L("Radio", "r (tenir)", "croix D (tenir)"); L("Volume", "Molette", "croix haut / bas");
                L("Téléphone", "f", "X");
                break;
            case "Téléphone":
            case "Téléphone en voiture":
                bool roule = moment != "Téléphone";
                L("Choisir", "Flèches / souris", "croix"); L("Valider", "Entrée / clic gauche", "A"); L("Retour", "Retour arrière / clic droit", "B"); L("Faire défiler", "Molette"); L("Ranger", "f", roule ? "X" : "B (tenir)");
                L(roule ? "Conduire" : "Marcher", "w a s d", roule ? "RT LT, stick G" : "stick G");
                break;
            case "Appareil photo":
                L("Viser", "Souris", "stick D"); L("Prendre la photo", "Clic gauche", "A"); L("Zoom", "Molette", ""); L("Boutons de l'écran", "Flèches + Entrée", "croix + A"); L("Montrer le pouce", "Clic molette (tenir)"); L("Retour", "Retour arrière / clic droit", "B"); L("Ranger", "f");
                break;
            case "Appel entrant":
                L("Répondre", "f", "croix D"); L("Refuser", "f (tenir)", "croix D (tenir)");
                break;
            case "Appel":
            case "Appel en voiture":
                L("Raccrocher", "f", moment == "Appel" ? "croix D" : "X"); L(moment == "Appel" ? "Marcher" : "Conduire", "w a s d", "stick G");
                break;
            case "Distributeur":
                L("Choisir", "Flèches", "croix"); L("Valider", "Entrée / e", "A"); L("Retour", "Retour arrière", "B"); L("Partir", "w a s d", "stick G");
                break;
        }
        s.Append("\n<color=#FFFFFF80>F1 armes · F2 déplacement · F3 voiture\nF4 blessures · F5 téléphone\nF6 cacher cette liste · F7 vitesse · F8 rue · F9 météo</color>");
        return s.ToString();
    }
}
