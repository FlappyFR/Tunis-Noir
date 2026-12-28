using System.Collections.Generic;
using UnityEngine;

// Ce qu'il remarque, ce qu'il garde pour un proche, ce qu'il vend, et les saluts entre habitants.
public partial class Reconnaissance
{
    private static readonly Dictionary<(CorpsPNJ, CorpsPNJ), double> entreEux = new Dictionary<(CorpsPNJ, CorpsPNJ), double>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ViderLesPaires() => entreEux.Clear();
    /// <summary>Combien de fois des gens se sont salués entre eux (essais).</summary>
    public static int SalutsEntreEux { get; private set; }

    private static bool NouvelleVoiture(in JoueurDansLaRue j, Familiarite.Lien l)
    {
        if (!j.enVoiture || l.voiture == "" || l.voiture == j.voiture) return false;
        foreach (var v in l.voitures) if (v.cle == j.voiture && v.fois > 0) return false;
        return true;
    }

    // Une chose qui a changé depuis la dernière fois. Une seule à la fois. Vrai : il l'a dite à la place du bonjour.
    private bool Remarquer(in JoueurDansLaRue j, Familiarite.Lien l)
    {
        bool connue = j.enVoiture && NouvelleVoiture(j, l);
        if (j.enVoiture) Familiarite.VoirLaVoiture(l, j.voiture);
        string coupe = ApparenceDuJoueur.Coupe;
        bool autreCoupe = l.coupe != coupe && l.coupe != "";
        if (coupe != "") l.coupe = coupe;
        if (l.absence > 0 && Dire("absence", j)) { l.absence = 0; return true; }
        if (Niveau < NiveauDeLien.DuQuartier) return false;
        if (j.blesse && loin < 8f && Dire("blessure", j)) return true;
        if (connue && Dire("voiture", j)) return true;
        if (autreCoupe && loin < 8f && Dire("coupe", j)) return true;
        return j.passagerInconnu && loin < 8f && Dire("passager", j);
    }

    // Un proche, dans un quartier qui respecte le joueur, l'avertit parfois
    private bool Prevenir(in JoueurDansLaRue j)
    {
        var l = Lien;
        if (Niveau != NiveauDeLien.Proche || Avis.x < R.respectHaut || l.prevenu == HeureJeu.Jour || Hasard.De("previent" + cle, HeureJeu.Jour) > 0.3f || !Dire("previent", j)) return false;
        l.prevenu = HeureJeu.Jour;
        return true;
    }

    private bool Garder(in JoueurDansLaRue j)
    {
        var l = Lien;
        if (Niveau != NiveauDeLien.Proche || phraseGarde == "" || l.garde == HeureJeu.Jour || !j.Entend) return false;
        l.garde = HeureJeu.Jour;
        Parler(phraseGarde);
        return true;
    }

    private void Parler(string phrase) { DernierePhrase = RepliquesDeRue.Dire(phrase, NomDuJoueur); SousTitres.Dire(nom, DernierePhrase, 0f, transform); }

    // ------------------------------------------------------------------
    // À la vitre de la voiture
    // ------------------------------------------------------------------

    private ParlerParLaVitre alaVitre;

    // Un proche va jusqu'à la voiture arrêtée. Elle ne s'arrête pas : tant pis
    private void AllerALaVitre(in JoueurDansLaRue j)
    {
        if (j.vitesse > 1f || !j.vehicule.TryGetComponent<EnterableVehicle>(out var v)) { TenirLePoste(Vector3.ProjectOnPlane(j.tete - transform.position, Vector3.up)); if (Time.time - debut > 6f) Actuelle = Phase.Tranquille; return; }
        if (alaVitre == null) alaVitre = ParlerParLaVitre.De(gameObject);
        float depuis = Time.time;
        bool va = alaVitre.Commencer(v, nom, () => Time.time - depuis < R.retient ? ProchainePhrase() : null, () => { depuis = Time.time; Familiarite.Parler(Lien); }, QuitterLaVitre);
        Actuelle = va ? Phase.Discute : Phase.Tranquille;
    }

    private string ProchainePhrase()
    {
        var j = JoueurDansLaRue.Lire();
        return Prevenir(j) || Garder(j) || DuTemps(j) || Dire("discute", j) ? DernierePhrase : null;
    }

    private void QuitterLaVitre(ParlerParLaVitre.Fin f)
    {
        Actuelle = Phase.Tranquille;
        if (f == ParlerParLaVitre.Fin.Vexe) Familiarite.Ignorer(Lien);
        if (corps != null && corps.Debout) Geste(f == ParlerParLaVitre.Fin.Ecoute ? GesteDeRue.MainLevee : GesteDeRue.HausserLesEpaules);
    }

    // ------------------------------------------------------------------
    // Lui parler, lui acheter quelque chose (touche E)
    // ------------------------------------------------------------------

    /// <summary>Le temps qu'il fait change le prix du poisson et de l'eau.</summary>
    public int PrixDuJour => ConsequencesMeteo.Prix(vend, prix);
    // Ce que la météo a laissé dans le quartier, une fois par jour
    private bool DuTemps(in JoueurDansLaRue j)
    {
        var l = Lien;
        if (l.meteo == HeureJeu.Jour || !j.Entend || ConsequencesMeteo.Sujet(Quartier.De(transform.position)) is not { } sujet || !Dire(sujet, j)) return false;
        l.meteo = HeureJeu.Jour;
        return true;
    }

    public string Invite => vend != "" ? $"E : {vend} ({Portefeuille.Court(PrixDuJour)})" : $"E : parler à {nom}";
    private (string quoi, int prix, string phrase)? dHabitude;
    /// <summary>Il vend autre chose pour un moment. Null : il reprend ce qu'il vend d'habitude.</summary>
    public void Proposer(string quoi, int combien = 0, string phrase = "")
    {
        dHabitude ??= (vend, prix, phraseDeVente);
        (vend, prix, phraseDeVente) = quoi != null ? (quoi, combien, phrase) : dHabitude.Value;
        if (quoi == null) dHabitude = null;
    }
    public bool PeutParler => corps != null && Disponible && Actuelle != Phase.Rentre;

    /// <summary>Le joueur lui parle, ou lui achète ce qu'il vend. Faux : il refuse.</summary>
    public bool Aborder()
    {
        if (!PeutParler) return false;
        var j = JoueurDansLaRue.Lire();
        var avis = Avis;
        if (!ApparenceDuJoueur.VisageCache && avis.x <= R.respectBas && avis.y < R.peurHaute && Niveau != NiveauDeLien.Inconnu && vend == "") { Geste(GesteDeRue.DetournerLaTete); return false; }
        corps.Regard.Attirer(1, j.tete, 1.5f);
        bool parapluie = vend == VendeurDeParapluies.Article && ParapluieDuJoueur.DuJoueur != null;
        if (parapluie && ParapluieDuJoueur.DuJoueur.P.Possede) Parler("Tu en as déjà un. Tu veux le marier ?");
        else if (ConsequencesMeteo.Introuvable(vend)) { Parler("De la glace ? Aujourd'hui ? Demande plutôt de la neige."); return false; }
        else if (vend != "")
        {
            if (Portefeuille.PayerEnEspeces(PrixDuJour)) { if (vend.Contains("d'eau") && CorpsMeteo.DuJoueur != null) CorpsMeteo.DuJoueur.Boire(); if (parapluie) ParapluieDuJoueur.DuJoueur.Recevoir(); Parler(phraseDeVente != "" ? phraseDeVente : $"Et voilà, {vend} !"); }
            else { Dire("pas assez", j); Geste(GesteDeRue.HausserLesEpaules); return false; }
        }
        else if (!Prevenir(j) && !Garder(j) && !DuTemps(j)) Dire("bavarder", j);
        if (!ApparenceDuJoueur.VisageCache) { Familiarite.Voir(Lien); Familiarite.Parler(Lien); }
        if (Actuelle == Phase.Attend) { Familiarite.Repondre(Lien); Actuelle = Phase.Tranquille; }
        if (!gestes.EnCours) Geste(GesteDeRue.SigneDeTete);
        return true;
    }

    // ------------------------------------------------------------------
    // Le joueur n'est pas le centre du monde
    // ------------------------------------------------------------------

    private void SaluerUnAutre()
    {
        if (gestes.EnCours || Time.frameCount % 5 != 0) return;
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || c == corps || !c.Debout || !c.Valide) continue;
            Vector3 d = Vector3.ProjectOnPlane(c.transform.position - transform.position, Vector3.up);
            if (d.sqrMagnitude > 25f || d.sqrMagnitude < 0.5f || Vector3.Angle(transform.forward, d) > 100f || Vector3.Angle(c.transform.forward, -d) > 100f) continue;
            var paire = entreEux.ContainsKey((c, corps)) ? (c, corps) : (corps, c);
            if (entreEux.TryGetValue(paire, out double quand) && Depuis(quand) < R.memePersonne) continue;
            // Deux habitants se connaissent. Un passant de la foule, une fois sur trois
            bool habitant = c.TryGetComponent<Reconnaissance>(out var autre);
            if (habitant && (!autre.Disponible || autre.Actuelle != Phase.Tranquille || autre.gestes == null || autre.gestes.EnCours) || !habitant && c.TryGetComponent<PedestrianAI>(out var p) && p.enabled && p.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle)) continue;
            entreEux[paire] = RepliquesDeRue.Horloge;
            if (entreEux.Count > 400) entreEux.Clear();
            if (!habitant && FichePNJ.De(c.gameObject).Hasard(80) > 0.34f) continue;
            Transform la = c.Squelette.Tete, moi = corps.Squelette.Tete;
            gestes.Jouer(d.magnitude < 2.5f ? GesteDeRue.SigneDeTete : GesteDeRue.MainLevee, () => la != null ? la.position : transform.position + transform.forward);
            GesteSocial.De(c.gameObject).Jouer(GesteDeRue.SigneDeTete, () => moi != null ? moi.position : Vector3.zero, 1f);
            SalutsEntreEux++;
            return;
        }
    }
}
