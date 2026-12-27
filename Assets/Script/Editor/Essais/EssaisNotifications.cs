using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Notifications et réseau (docs/TELEPHONE.md, partie 2).</summary>
public static class EssaisNotifications
{
    private const string G = "TelephoneNotifications";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    private static Telephone T(Banc b) => b.Joueur.GetComponent<Telephone>();

    public static async Awaitable<Telephone> Poche(Banc b)
    {
        b.ToutRelacher();
        await b.Placer(B);
        GensDEssai.Vider(); Affrontement.Oublier(); Reseau.Retablir();
        if (b.Inventaire.CaseVoulue != 0) b.Inventaire.Choisir(0);
        var tel = T(b);
        tel.RangerTout(true);
        tel.AllerAccueil(0);
        tel.Notifications.ToutEffacer();
        EtatTelephone.Actuel.dernierUsage = HeureJeu.Total;
        await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range && b.Inventaire.CaseEnMain == 0, 2f);
        await b.Attendre(0.7f);
        return tel;
    }

    [Essai(G, 450)]
    public static async Awaitable LeReseau(Banc b)
    {
        var tel = await Poche(b);
        var r = ReglagesTelephone.ParDefaut;
        b.Egal("En ville : 4 barres", tel.Barres, 4);
        b.Egal("Loin du centre : 2", Reseau.Barres(r.centreDeLaVille + Vector3.right * (r.rayonDeLaVille + 50f)), 2);
        b.Egal("Plus loin : 1", Reseau.Barres(r.centreDeLaVille + Vector3.right * (r.finDuReseau - 50f)), 1);
        b.Egal("Zone isolée : 0", Reseau.Barres(r.centreDeLaVille + Vector3.right * (r.finDuReseau + 50f)), 0);
        var tunnel = new GameObject("Tunnel").AddComponent<ZoneReseau>();
        tunnel.transform.SetPositionAndRotation(B, Quaternion.Euler(0f, 45f, 0f));
        tunnel.Definir(0, new Vector3(6f, 6f, 20f));
        int changes = 0; tel.ReseauChange += Compter; void Compter(int a, int c) => changes++;
        await b.Attendre(0.7f);
        b.Egal("Dans un tunnel : 0", tel.Barres, 0);
        Object.Destroy(tunnel.gameObject); await b.Attendre(0.7f);
        b.Vrai("À la sortie : 4, et le changement est signalé", tel.Barres == 4 && changes == 2);
        tel.ReseauChange -= Compter;
        HeureJeu.Regler(1, 10f);
        Reseau.CouperReseau(new Bounds(B + Vector3.right * 200f, Vector3.one * 50f), 2.0);
        b.Vrai("Une coupure ailleurs ne le touche pas", Reseau.Barres(b.Pos) == 4 && Reseau.Barres(B + Vector3.right * 200f) == 0);
        Reseau.CouperReseau(null, 1.0);
        b.Egal("Toute la ville coupée : 0", Reseau.Barres(b.Pos), 0);
        HeureJeu.Avancer(1.01);
        b.Vrai("Une heure après : revenu ici, pas encore là-bas", Reseau.Barres(b.Pos) == 4 && Reseau.Barres(B + Vector3.right * 200f) == 0);
        HeureJeu.Regler(1, 10f); Reseau.Retablir();
    }

    [Essai(G, 451)]
    public static async Awaitable LesNotifications(Banc b)
    {
        var tel = await Poche(b);
        var n = tel.Notifications;
        var reglages = EtatTelephone.Actuel.reglages;
        reglages.mode = 1;
        n.Envoyer("reveil", "Slim", "Tu passes au café ce soir ?");
        await b.Attendre(0.15f);
        b.Vrai("Vibreur : il vibre dans la poche, sans sonner", n.Bandeau != null && tel.HautParleur.Dernier == ReglagesTelephone.ParDefaut.vibreurPoche);
        await b.Attendre(0.45f); await b.FinImage();
        var corps = b.Joueur.GetComponent<Squelette>();
        float ecart = Vector3.Distance(b.Joueur.GetComponent<MainsIK>().PaumeReelle(0), corps.Jambes[0].haut.position);
        b.Vrai($"Il touche sa poche (paume à {ecart * 100f:0} cm de la hanche)", tel.Main.ToucheSaPoche && ecart < 0.17f);
        b.OuvrirPlanche(500, 600, 2, 1);
        Vector3 p = b.Pos + Vector3.up * 1.1f;
        b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(-1.4f, 0.2f, 1.4f), p, 46f); b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(-0.3f, 0.2f, 2f), p, 44f);
        b.FermerPlanche("notification_poche");
        b.Ecran("notification_bandeau"); await b.Attendre(0.2f);
        // Le sortir maintenant ouvre directement ce qui est annoncé
        await b.Taper(Key.F); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        b.Vrai("Sorti pendant le bandeau : droit dans l'application", tel.Ouverte?.Fiche.cle == "reveil" && n.EnAttente.Count == 0);
        tel.Ranger(); await b.Attendre(0.8f);

        n.Envoyer("reveil", "Un", "1"); float t0 = Time.time; await b.Image(); await b.Image();
        await b.Jusqua(() => n.Bandeau == null, 6f);
        b.Egal("Le bandeau reste 4 s", Time.time - t0, 4f, 0.15f);
        await b.Taper(Key.F); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        b.Vrai("Sorti plus tard : écran verrouillé, avec la notification", tel.Verrouille && n.EnAttente.Count == 1);
        n.Envoyer("banque", "Banque", "Loyer payé : 450 dinars"); n.Envoyer("messages", "Mariem", "Ne passe pas par l'avenue, c'est bloqué"); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, tel, "notification_verrou");
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[2]); await EssaisEcranTelephone.Cliquer(b);
        b.Vrai("La toucher ouvre son application", tel.Ouverte?.Fiche.cle == "reveil" && n.EnAttente.Count == 2);
        tel.Ranger(); await b.Attendre(0.8f); n.ToutEffacer(); await b.Attendre(0.5f);

        // Pendant un combat
        Affrontement.Signaler();
        n.Envoyer("messages", "Slim", "a"); n.Envoyer("messages", "Slim", "b"); n.Envoyer("messages", "Slim", "c"); n.Envoyer("messages", "Slim", "d");
        int avant = n.Bandeaux; float depuis = Time.time;
        await b.Attendre(9f);
        b.Vrai("Combat : aucun bandeau pendant 9 s", n.Bandeaux == avant && n.Retenues == 4);
        await b.Jusqua(() => n.Bandeau != null, 3f);
        b.Egal("Il arrive après 10 s de calme", Time.time - depuis, 10f, 0.2f);
        await b.Attendre(0.4f); await b.FinImage();
        b.Vrai("Les quatre sont regroupées en un seul", n.Bandeaux == avant + 1 && n.Regroupees == 4);
        b.Ecran("notification_groupe"); await b.Attendre(0.2f);
        EtatTelephone.Enregistrer(); EtatTelephone.Charger();
        b.Egal("Sauvegarde : les quatre attendent toujours", n.EnAttente.Count, 4);
        n.ToutEffacer();

        // Sonnerie : quelqu'un à 6 m tourne la tête, pas à 12 m. Silence : rien.
        reglages = EtatTelephone.Actuel.reglages;
        reglages.mode = 0; reglages.volume = 7;
        var pres = GensDEssai.Blessable(B + new Vector3(5f, 0f, 3f), 0f, "Près"); var loin = GensDEssai.Blessable(B + new Vector3(-11f, 0f, 5f), 0f, "Loin");
        foreach (var x in new[] { pres, loin }) if (x.TryGetComponent<PedestrianAI>(out var ia)) ia.enabled = false;
        await b.Attendre(1f);
        float Vers(EtatBlesse e) { var s = e.GetComponent<Squelette>(); Vector3 f = s.Tete.rotation * Quaternion.Inverse(s.ReposTete) * Vector3.forward, d = b.Pos - e.transform.position; f.y = d.y = 0f; return Vector3.Angle(f, d); }
        float a0 = Vers(pres), l0 = Vers(loin);
        n.Envoyer("messages", "Slim", "Allô ?"); await b.Attendre(0.9f); await b.FinImage();
        b.Vrai($"Sonnerie : entendue à 6 m ({a0:0}° → {Vers(pres):0}°), pas à 12 m ({l0:0}° → {Vers(loin):0}°)", Vers(pres) < a0 - 25f && Vers(loin) > l0 - 10f && tel.HautParleur.Dernier == ReglagesTelephone.ParDefaut.recu);
        n.ToutEffacer(); reglages.mode = 2; await b.Attendre(1.5f);
        int joues = tel.HautParleur.Joues;
        n.Envoyer("messages", "Slim", "Chut"); await b.Attendre(0.5f);
        b.Vrai("Silence : le bandeau, aucun son", n.Bandeau != null && tel.HautParleur.Joues == joues && !tel.Main.ToucheSaPoche);
        n.ToutEffacer(); reglages.mode = 1; GensDEssai.Vider();
    }
}
