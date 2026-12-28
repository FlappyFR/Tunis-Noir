using System.Text;
using UnityEngine;

/// <summary>Panneau de test de la rue (touche F8) : familiarité, distance de reconnaissance, respect et peur, avec des boutons pour les changer.</summary>
[DisallowMultipleComponent]
public partial class PanneauRue : PanneauBase
{
    protected override string Touche => "f8";
    private readonly StringBuilder s = new StringBuilder();

    protected override void Awake()
    {
        base.Awake();
        Ajouter("Jour", () => $"{HeureJeu.Jour}, {HeureJeu.Texte}{(Reconnaissance.FaitNuit ? " (nuit)" : "")}");
        Ajouter("Quartier", () => { var q = Quartier.De(transform.position); var r = LaRue.Reputation(q); return $"{q} : respect {r.x:0}, peur {r.y:0}"; });
        Ajouter("Habitants", Liste);
        AjouterInterrupteur("Visage caché (cagoule)", () => ApparenceDuJoueur.VisageCache, v => ApparenceDuJoueur.VisageCache = v);
        AjouterInterrupteur("Autre tenue", () => ApparenceDuJoueur.TenueImposee != "", v => ApparenceDuJoueur.TenueImposee = v ? "essai" : "");
        AjouterBouton("Un jour plus tard", () => HeureJeu.Avancer(24d));
        AjouterBouton("Familiarité +10", () => Changer(10f));
        AjouterBouton("Familiarité -10", () => Changer(-10f));
        AjouterBouton("Respect +20", () => LaRue.Ajouter(Quartier.De(transform.position), 20f, 0f));
        AjouterBouton("Respect -20", () => LaRue.Ajouter(Quartier.De(transform.position), -20f, 0f));
        AjouterBouton("Peur +25", () => LaRue.Ajouter(Quartier.De(transform.position), 0f, 25f));
        AjouterBouton("Peur -25", () => LaRue.Ajouter(Quartier.De(transform.position), 0f, -25f));
        AjouterBouton("Ils peuvent resaluer", Reconnaissance.OublierLaRue);
        Suite();
    }

    partial void Suite();

    private Reconnaissance Proche()
    {
        Reconnaissance p = null;
        float mieux = float.PositiveInfinity;
        foreach (var r in Reconnaissance.Tous) { float d = (r.transform.position - transform.position).sqrMagnitude; if (d < mieux) (mieux, p) = (d, r); }
        return p;
    }

    private void Changer(float n) { var p = Proche(); if (p != null) Familiarite.Ajouter(p.Lien, n); }

    private string Liste()
    {
        s.Clear();
        foreach (var r in Reconnaissance.Tous)
        {
            float d = Vector3.Distance(r.transform.position, transform.position);
            if (d > 60f) continue;
            var l = r.Lien;
            s.Append($"\n  {r.Nom} : {l.valeur:0} ({r.Niveau}), te reconnaît à {r.DistanceDeReconnaissance:0} m, tu es à {d:0} m, {r.Actuelle}{(l.boude ? ", boude" : l.ignores > 0 ? $", ignoré {l.ignores} fois" : "")}");
        }
        return s.Length == 0 ? "aucun à moins de 60 m" : s.ToString();
    }
}
