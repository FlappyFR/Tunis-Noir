using UnityEngine;

/// <summary>Un contact présent dans la ville se sert de son propre téléphone : il le sort, regarde qui appelle, le porte à l'oreille, puis le range.</summary>
[DisallowMultipleComponent]
public class PersonneAuTelephone : MonoBehaviour
{
    private TelephoneEnMain main;
    private AudioSource sonnerie;
    private float attente = -1f, fin = -1f;
    private bool regarde;

    public TelephoneEnMain Main => main;

    /// <summary>Ce contact, s'il est à moins de 30 m, debout et capable de répondre. Sinon null.</summary>
    public static PersonneAuTelephone De(FicheContact c, Vector3 joueur)
    {
        var p = PersonneDuRepertoire.De(c);
        if (p == null || (p.transform.position - joueur).sqrMagnitude > 900f || !p.TryGetComponent<CorpsPNJ>(out var corps) || !corps.Debout || !corps.Valide) return null;
        if (p.TryGetComponent<EtatBlesse>(out var e) && !e.PeutAgir) return null;
        return p.TryGetComponent<PersonneAuTelephone>(out var t) ? t : p.gameObject.AddComponent<PersonneAuTelephone>();
    }

    private void Awake() => main = TryGetComponent<TelephoneEnMain>(out var m) ? m : gameObject.AddComponent<TelephoneEnMain>();

    /// <summary>On l'appelle. Il décroche dans ce délai, en secondes : le téléphone est à l'oreille à la fin.</summary>
    public void Sonner(float dans)
    {
        (attente, regarde, fin) = (dans, false, -1f);
        var sons = ReglagesTelephone.ParDefaut.sonneries;
        if (sons == null || sons.Length == 0) return;
        if (sonnerie == null) sonnerie = SonsDuJeu.Boucle(transform, Vector3.up, null, 0.6f, 14f, "Son téléphone");
        sonnerie.clip = sons[Mathf.Abs(name.GetHashCode()) % sons.Length].son;
        sonnerie.volume = 0.5f;
        sonnerie.Play();
    }

    /// <summary>C'est lui qui appelle : il compose, puis il le porte à l'oreille.</summary>
    public void Appeler() { (attente, regarde, fin) = (1.6f, false, -1f); }

    public void Parler() { Taire(); (attente, fin) = (-1f, -1f); main.Sortir(); main.Tenir(TelephoneEnMain.Maniere.Oreille); }

    public void Raccrocher()
    {
        Taire();
        attente = -1f;
        if (!main.MainPrise) return;
        main.Tenir(TelephoneEnMain.Maniere.Ecran);
        fin = 0.8f;
    }

    private void Taire() { if (sonnerie != null) sonnerie.Stop(); }
    private void OnDisable() => Taire();

    private void Update()
    {
        if (attente > 0f)
        {
            attente -= Time.deltaTime;
            if (!regarde && attente < 1.6f) { regarde = true; main.Sortir(); }
            if (attente < 0.35f) { attente = -1f; main.Tenir(TelephoneEnMain.Maniere.Oreille); }
        }
        if (fin > 0f && (fin -= Time.deltaTime) <= 0f) main.Ranger();
    }
}
