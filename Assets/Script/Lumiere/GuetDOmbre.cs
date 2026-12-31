using System.Collections.Generic;
using UnityEngine;

/// <summary>Un garde qui remarque l'ombre du joueur : après une seconde il s'arrête, regarde l'ombre, puis vient vérifier. Il ne sait pas qui c'est (docs/LUMIERE.md, partie 9). À poser sur un garde à pied (PedestrianAI).</summary>
[RequireComponent(typeof(PedestrianAI))]
[DisallowMultipleComponent]
public class GuetDOmbre : MonoBehaviour
{
    public enum Etape { Tranquille, Remarque, Regarde, Verifie, Revient }
    public Etape Actuelle { get; private set; }
    public int Fois { get; private set; }
    private PedestrianAI ia; private Vector3 ou, poste; private Quaternion face; private float depuis, vue;
    private void Awake() => ia = GetComponent<PedestrianAI>();
    private void OnEnable() => Eclairement.Mesure += Guetter;
    private void OnDisable() { Eclairement.Mesure -= Guetter; Actuelle = Etape.Tranquille; }

    private void Guetter()
    {
        if (ia.Corps == null || !ia.Corps.Valide || !ia.Corps.Debout || Actuelle > Etape.Remarque) return;
        var j = JoueurDansLaRue.Lire(); Vector3 oeil = transform.position + Vector3.up * 1.6f;
        bool voit = j.existe && OmbrePortee.Existe && (OmbrePortee.Tete - oeil).sqrMagnitude < 16f * 16f && !Passante(j) && OmbrePortee.VuePar(oeil, transform.forward, transform, j.racine, j.tete);
        vue = voit ? vue + 0.2f : Mathf.Max(0f, vue - 0.1f);
        if (!voit) { if (vue <= 0f) Actuelle = Etape.Tranquille; return; }
        ou = OmbrePortee.Tete;
        if (Actuelle == Etape.Tranquille) { Actuelle = Etape.Remarque; (poste, face) = (transform.position, transform.rotation); }
        if (vue < 1f) return;
        (Actuelle, depuis, vue) = (Etape.Regarde, Time.time, 0f); Fois++;
        OmbrePortee.Annoncer(gameObject, ou);
    }

    // Dans une rue passante, une ombre de plus ne veut rien dire
    private static bool Passante(in JoueurDansLaRue j) { int n = 0; foreach (var p in PedestrianAI.All) if (p != null && !p.IsDead && (p.transform.position - j.racine.position).sqrMagnitude < 100f) n++; return n > OmbrePortee.RuePassante; }

    private void Update()
    {
        switch (Actuelle)
        {
            case Etape.Regarde:
                ia.Corps.Regard.Attirer(2, ou, 0.3f); ia.Aller(transform.position, 0f, 1f, ou - transform.position);
                if (Time.time - depuis > 1.4f) (Actuelle, depuis) = (Etape.Verifie, Time.time); break;
            case Etape.Verifie:
                ia.Corps.Regard.Attirer(2, ou + Vector3.up, 0.3f);
                if (ia.Aller(ou, 1.5f, 1.2f, ou - transform.position) || Time.time - depuis > 14f) { if (Time.time - depuis > 4f || arrive > 0f && Time.time - arrive > 3f) { arrive = 0f; (Actuelle, depuis) = (Etape.Revient, Time.time); } else if (arrive <= 0f) arrive = Time.time; } break;
            case Etape.Revient:
                if (ia.Aller(poste, 1.3f, 0.6f, face * Vector3.forward) || Time.time - depuis > 25f) Actuelle = Etape.Tranquille; break;
        }
    }
    private float arrive;
}
