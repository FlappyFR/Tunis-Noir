using UnityEngine;
using UnityEngine.UI;

/// <summary>Le bandeau d'une notification, en haut à droite de l'écran du joueur : 4 s, avec l'application et le nom.</summary>
public class VueBandeau : MonoBehaviour
{
    private const float L = 430f, H = 104f;
    private RectTransform racine;
    private CanvasGroup groupe;
    private Text titre, texte, icone, application;
    private Image fond;
    private float montre;

    public static VueBandeau Creer()
    {
        var r = InterfaceJeu.Rectangle("Bandeau du téléphone", InterfaceJeu.Racine, new Vector2(1f, 1f), new Vector2(-26f, -30f), new Vector2(L, H), new Color(0.07f, 0.08f, 0.1f, 0.9f));
        r.sprite = ThemeTelephone.Arrondi(22);
        r.type = Image.Type.Sliced;
        var v = r.gameObject.AddComponent<VueBandeau>();
        v.racine = r.rectTransform;
        v.groupe = r.gameObject.AddComponent<CanvasGroup>();
        v.fond = PageTelephone.Forme(r.transform, 18f, 20f, 64f, 64f, Color.white, ThemeTelephone.Porte);
        v.icone = PageTelephone.Icone(v.fond.transform, "e7f4", 0f, 2f, 64f, 36, Color.white);
        v.application = PageTelephone.Ecrire(r.transform, "", 98f, 12f, L - 120f, 24f, 19, new Color(1f, 1f, 1f, 0.6f), 1, fixe: true);
        v.titre = PageTelephone.Ecrire(r.transform, "", 98f, 33f, L - 120f, 30f, 25, Color.white, 3, fixe: true);
        v.texte = PageTelephone.Ecrire(r.transform, "", 98f, 63f, L - 120f, 28f, 22, new Color(1f, 1f, 1f, 0.88f), 1, fixe: true);
        return v;
    }

    private Notification derniere;
    private int combien;

    public void Suivre(CentreNotifications c, Telephone t)
    {
        var n = c.Bandeau;
        // Un appel passe avant tout : qui, et quelle touche
        bool appel = t.Appels.EnCours && !(t.Ouvert && !t.Appels.Entrant);
        if (appel)
        {
            derniere = null;
            fond.color = ThemeTelephone.Succes;
            icone.text = PageTelephone.Caractere("e0b0");
            string touche = CommandesJoueur.ALaManette ? t.AuVolant.Conduit ? "X" : "Flèche droite" : "F", quoi = t.Appels.Etape switch
            {
                EtapeDAppel.Entrant => $"{touche} : répondre  ·  maintenu : refuser", EtapeDAppel.EnLigne => $"{(int)t.Appels.Duree / 60}:{(int)t.Appels.Duree % 60:00}  ·  {touche} : raccrocher", _ => $"Ça sonne…  ·  {touche} : raccrocher",
            };
            application.text = t.Appels.Entrant ? "Appel entrant" : "Appel";
            if (texte.text != quoi) { PageTelephone.Remplir(titre, t.Appels.Nom, L - 120f); PageTelephone.Remplir(texte, quoi, L - 110f); }
        }
        else if (n != null && (n != derniere || combien != c.Regroupees))
        {
            (derniere, combien) = (n, c.Regroupees);
            fond.color = c.Couleur(n);
            icone.text = PageTelephone.Caractere(c.Icone(n));
            application.text = $"{c.Nom(n)}  ·  {HeureJeu.Ecrire((float)(n.quand % 24d))}";
            // À partir de trois : un seul résumé
            PageTelephone.Remplir(titre, combien >= 3 ? $"{combien} notifications" : n.titre, L - 120f);
            PageTelephone.Remplir(texte, combien >= 3 ? $"{n.titre} : {n.texte}" : n.texte, L - 120f);
        }
        montre = Mathf.MoveTowards(montre, appel || n != null && c.Calme ? 1f : 0f, Time.unscaledDeltaTime / 0.22f);
        bool voir = montre > 0f;
        if (gameObject.activeSelf != voir) gameObject.SetActive(voir);
        if (!voir) return;
        float s = Mathf.SmoothStep(0f, 1f, montre);
        groupe.alpha = s;
        racine.anchoredPosition = new Vector2(-26f + (1f - s) * 60f, -30f);
    }
}
