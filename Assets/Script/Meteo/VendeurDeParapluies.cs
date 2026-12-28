using UnityEngine;

/// <summary>À poser sur un habitant qui vend quelque chose à un carrefour : dès qu'il pleut, il propose des parapluies (docs/METEO.md, partie 9). La pluie finie, il reprend ses affaires.</summary>
[RequireComponent(typeof(Reconnaissance))]
[DisallowMultipleComponent]
public class VendeurDeParapluies : MonoBehaviour
{
    public const string Article = "un parapluie";
    private Reconnaissance lui;
    private float prochain;
    public bool EnVend { get; private set; }

    private void Awake() => lui = GetComponent<Reconnaissance>();
    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1f;
        bool pleut = Meteo.Actif && Meteo.Etat.pluie > 0.5f;
        if (pleut == EnVend) return;
        EnVend = pleut;
        lui.Proposer(pleut ? Article : null, ParapluieDuJoueur.Prix, "Huit dinars, et tu restes sec. Le soleil, c'est pas moi qui le vends.");
        // Il montre l'exemple
        if (!TryGetComponent<Parapluie>(out var p)) p = gameObject.AddComponent<Parapluie>();
        if (pleut) { if (!p.Possede) p.Donner(2); ouvre = true; } else { ouvre = false; p.Fermer(); }
    }
    private bool ouvre;
    private void LateUpdate() { if (ouvre && TryGetComponent<Parapluie>(out var p) && p.Actuelle == Parapluie.Etape.Range && p.Possede && Time.frameCount % 20 == 0) p.Ouvrir(); }
}
