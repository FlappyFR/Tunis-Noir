using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>L'écran du distributeur, en grand, à droite de l'image. AuDistributeur dit quoi montrer.</summary>
public class EcranDeDistributeur : MonoBehaviour
{
    private const float L = 460f, H = 560f;
    private static readonly Color Fond = ThemeTelephone.Hexa(0x0D2B29), Ligne = new Color(1f, 1f, 1f, 0.09f), Choix = ThemeTelephone.Hexa(0x1F8A72);
    private RectTransform contenu, cadre, fond;
    private CanvasGroup groupe;
    private bool visible;

    public static EcranDeDistributeur Creer()
    {
        var r = InterfaceJeu.Cadre("Écran du distributeur", InterfaceJeu.Racine, new Vector2(1f, 0.5f), new Vector2(-L * 0.5f - 90f, 0f), new Vector2(L, H));
        var e = r.gameObject.AddComponent<EcranDeDistributeur>();
        e.groupe = r.gameObject.AddComponent<CanvasGroup>();
        e.groupe.interactable = e.groupe.blocksRaycasts = false;
        e.groupe.alpha = 0f;
        e.cadre = PageTelephone.Forme(r, -10f, -10f, L + 20f, H + 20f, ThemeTelephone.Hexa(0x101214), ThemeTelephone.Arrondi(26), "Cadre").rectTransform;
        e.fond = PageTelephone.Forme(r, 0f, 0f, L, H, Fond, ThemeTelephone.Arrondi(18), "Fond").rectTransform;
        e.contenu = PageTelephone.Zone(r, 0f, 0f, L, H, "Contenu");
        return e;
    }

    public void Montrer(bool oui) { visible = oui; if (oui) gameObject.SetActive(true); }

    private void Update()
    {
        groupe.alpha = Mathf.MoveTowards(groupe.alpha, visible ? 1f : 0f, Time.deltaTime / 0.15f);
        if (!visible && groupe.alpha <= 0f) gameObject.SetActive(false);
    }

    public void Remplir(string titre, string phrase, IReadOnlyList<(string nom, Action faire)> lignes, int choisie)
    {
        for (int i = contenu.childCount - 1; i >= 0; i--) { var o = contenu.GetChild(i).gameObject; o.SetActive(false); Destroy(o); }
        PageTelephone.Ecrire(contenu, ApplicationBanque.NomDeLaBanque, 32f, 24f, 300f, 34f, 22, new Color(1f, 1f, 1f, 0.55f), 2, fixe: true);
        PageTelephone.Ecrire(contenu, titre, 32f, 58f, L - 64f, 46f, 34, Color.white, 3, fixe: true).name = "Titre";
        float y = 122f;
        if (!string.IsNullOrEmpty(phrase)) foreach (string s in phrase.Split('\n')) { PageTelephone.Ecrire(contenu, s, 32f, y, L - 64f, 34f, 24, ThemeTelephone.Hexa(0xF2C66D), 2, fixe: true); y += 34f; }
        if (y > 122f) y += 12f;
        for (int i = 0; i < lignes.Count; i++)
        {
            var f = PageTelephone.Forme(contenu, 24f, y, L - 48f, 56f, i == choisie ? Choix : Ligne, ThemeTelephone.Arrondi(12), "Ligne " + i);
            PageTelephone.Ecrire(f.transform, lignes[i].nom, 20f, 0f, L - 90f, 56f, 26, Color.white, 2, TextAnchor.MiddleLeft, fixe: true);
            y += 64f;
        }
        fond.sizeDelta = new Vector2(L, y + 16f);
        cadre.sizeDelta = new Vector2(L + 20f, y + 36f);
    }
}
