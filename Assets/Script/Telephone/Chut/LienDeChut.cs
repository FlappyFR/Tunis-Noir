using System.Collections.Generic;
using UnityEngine;

/// <summary>Un autocollant, un mur, un papier : E l'ouvre dans Chut. Soit un canal, soit le contact d'un marchand. Glisser le prefab Assets/Environment/Chut/Autocollant dans la ville.</summary>
[DisallowMultipleComponent]
public class LienDeChut : MonoBehaviour
{
    [Tooltip("Le canal qu'il ouvre. Vide : le contact d'un marchand.")] public FicheCanal canal;
    [Tooltip("Nom unique dans la ville : un papier ne donne son contact qu'une fois.")] public string cle = "";

    [Tooltip("Ce qui est écrit dessus.")] public UnityEngine.UI.Text texte;

    private static readonly List<LienDeChut> tous = new List<LienDeChut>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    [System.Serializable] private class Donnees { public List<string> lus = new List<string>(); }
    private string Cle => cle != "" ? cle : $"{transform.position.x:0},{transform.position.y:0},{transform.position.z:0}";

    /// <summary>Déjà ouvert par le joueur.</summary>
    public bool Lu => canal != null ? CanauxDeChut.EstRejoint(canal) || System.Linq.Enumerable.Contains(CanauxDeChut.Invitations, canal) : EtatTelephone.Actuel.Lire<Donnees>("chut_papiers").lus.Contains(Cle);

    private void Start() { if (texte != null) texte.text = canal != null ? $"<size=150>chut</size>\n{canal.nom}" : "<size=66>tu cherches ?</size>\nchut : écris-moi"; }

    public static LienDeChut Proche(Vector3 p, float portee)
    {
        LienDeChut choix = null;
        foreach (var l in tous)
        {
            float d = Vector3.Distance(l.transform.position, p);
            if (d < portee && !l.Lu) (portee, choix) = (d, l);
        }
        return choix;
    }

    public void Ouvrir(Telephone t)
    {
        if (Lu) return;
        if (canal != null) CanauxDeChut.Inviter(canal.cle);
        else
        {
            var donnees = EtatTelephone.Actuel.Lire<Donnees>("chut_papiers");
            donnees.lus.Add(Cle);
            EtatTelephone.Actuel.Ecrire("chut_papiers", donnees);
            MessagerieChut.Ajouter();
        }
        if (t != null && t.Sortir()) t.Ouvrir("chut");
    }
}
