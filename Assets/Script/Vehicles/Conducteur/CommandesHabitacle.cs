using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Touches et boutons utilisables au volant, en plus de la conduite (voir docs/VOITURE.md, partie 9). Ne fait que demander des gestes à GestesHabitacle.
/// « Maintenu » = plus de 0,4 s ; une touche qui a aussi une action longue fait donc son action courte au relâchement.
/// </summary>
[DefaultExecutionOrder(-7)]
[RequireComponent(typeof(GestesHabitacle))]
[DisallowMultipleComponent]
public class CommandesHabitacle : MonoBehaviour
{
    [Tooltip("Au-delà, la touche est « maintenue », en secondes.")] [SerializeField] private float maintien = 0.4f;

    /// <summary>Une touche avec une action courte et une action longue.</summary>
    private class Touche
    {
        public readonly InputAction action;
        private float depuis;
        private bool active, longue, avecModificateur;
        public bool Courte { get; private set; }
        public bool Longue { get; private set; }
        public bool Tenue { get; private set; }
        public bool Appuyee { get; private set; }
        /// <summary>Le modificateur (Maj, LB) était enfoncé au moment de l'appui.</summary>
        public bool Modifiee => avecModificateur;

        public Touche(string nom, params string[] touches)
        {
            action = new InputAction(nom, InputActionType.Button);
            foreach (var t in touches) action.AddBinding(t);
        }

        public void Lire(float maintien, bool modificateur, bool permis)
        {
            Courte = Longue = Appuyee = false;
            if (!permis) { active = Tenue = false; return; }
            if (action.WasPressedThisFrame()) { active = Appuyee = true; longue = false; depuis = 0f; avecModificateur = modificateur; }
            if (!active) return;
            if (action.IsPressed())
            {
                depuis += Time.deltaTime;
                if (!longue && depuis > maintien) longue = Longue = true;
            }
            else { active = false; Courte = !longue; }
            Tenue = active && longue;
        }
    }

    private GestesHabitacle gestes;
    private Touche radio, ceinture, phares, gauche, droite, vitre, essuie, haut, bas, dpadGauche, dpadDroite;
    private Touche[] toutes;
    private InputAction klaxon, molette, maj, epaule;
    private float reste;

    private void Awake()
    {
        gestes = GetComponent<GestesHabitacle>();
        toutes = new[]
        {
            radio = new Touche("Radio", "<Keyboard>/r"), ceinture = new Touche("Ceinture", "<Keyboard>/x"), phares = new Touche("Phares", "<Keyboard>/l"),
            // Virgule et point, selon ce qui est écrit sur la touche (sur un clavier français, le point est avec le point-virgule)
            gauche = new Touche("ClignotantGauche", "<Keyboard>/#(,)"), droite = new Touche("ClignotantDroit", "<Keyboard>/#(;)", "<Keyboard>/#(.)"),
            vitre = new Touche("Vitre", "<Keyboard>/b"), essuie = new Touche("EssuieGlaces", "<Keyboard>/o"),
            haut = new Touche("CroixHaut", "<Gamepad>/dpad/up"), bas = new Touche("CroixBas", "<Gamepad>/dpad/down"),
            dpadGauche = new Touche("CroixGauche", "<Gamepad>/dpad/left"), dpadDroite = new Touche("CroixDroite", "<Gamepad>/dpad/right"),
        };
        klaxon = new InputAction("Klaxon", InputActionType.Button);
        klaxon.AddBinding("<Keyboard>/h");
        klaxon.AddBinding("<Gamepad>/leftStickPress");
        molette = new InputAction("VolumeRadio", InputActionType.Value, "<Mouse>/scroll/y");
        maj = new InputAction("Maj", InputActionType.Button);
        maj.AddBinding("<Keyboard>/leftShift");
        maj.AddBinding("<Keyboard>/rightShift");
        epaule = new InputAction("LB", InputActionType.Button, "<Gamepad>/leftShoulder");
    }

    private void OnEnable() { foreach (var t in toutes) t.action.Enable(); klaxon.Enable(); molette.Enable(); maj.Enable(); epaule.Enable(); }
    private void OnDisable() { foreach (var t in toutes) t.action.Disable(); klaxon.Disable(); molette.Disable(); maj.Disable(); epaule.Disable(); }
    private void OnDestroy() { foreach (var t in toutes) t.action.Dispose(); klaxon.Dispose(); molette.Dispose(); maj.Dispose(); epaule.Dispose(); }

    private void Update()
    {
        bool permis = gestes.Possible && Time.timeScale > 0f, majuscule = maj.IsPressed(), lb = epaule.IsPressed();
        // Téléphone ouvert : la croix de la manette et la molette sont à lui
        bool telephone = CommandesTelephone.Actif;
        foreach (var t in toutes) t.Lire(maintien, t == radio ? majuscule : lb, permis && !(telephone && (t == haut || t == bas || t == dpadGauche || t == dpadDroite)));
        gestes.Klaxon(permis && klaxon.IsPressed());
        gestes.Vitre(permis && (vitre.Tenue || vitre.Longue || (!bas.Modifiee && (bas.Tenue || bas.Longue))));
        if (!permis) { reste = 0f; return; }

        if (radio.Courte) gestes.Station(radio.Modifiee ? -1 : 1);
        if (radio.Longue) gestes.Radio();
        if (ceinture.Appuyee) gestes.Ceinture();
        if (phares.Appuyee) gestes.Phares();
        if (essuie.Appuyee) gestes.EssuieGlaces();
        // Les deux clignotants ensemble : feux de détresse
        if (gauche.Appuyee) { if (droite.action.IsPressed()) gestes.Detresse(); else gestes.Clignotant(-1); }
        else if (droite.Appuyee) { if (gauche.action.IsPressed()) gestes.Detresse(); else gestes.Clignotant(1); }

        // Manette
        if (dpadDroite.Modifiee ? dpadDroite.Appuyee : dpadDroite.Courte) { if (dpadDroite.Modifiee) gestes.Clignotant(1); else gestes.Station(1); }
        if (dpadGauche.Modifiee ? dpadGauche.Appuyee : dpadGauche.Courte) { if (dpadGauche.Modifiee) gestes.Clignotant(-1); else gestes.Station(-1); }
        if (dpadDroite.Longue && !dpadDroite.Modifiee) gestes.Radio();
        if (dpadGauche.Longue && !dpadGauche.Modifiee) gestes.Ceinture();
        if (haut.Modifiee) { if (haut.Appuyee) gestes.EssuieGlaces(); }
        else { if (haut.Courte) gestes.Volume(1); if (haut.Longue) gestes.Phares(); }
        if (bas.Modifiee) { if (bas.Appuyee) gestes.Detresse(); }
        else if (bas.Courte) gestes.Volume(-1);

        // Molette : un cran de bouton par cran de molette, quelle que soit la souris
        float m = telephone ? 0f : molette.ReadValue<float>();
        if (m != 0f)
        {
            reste += Mathf.Abs(m) >= 60f ? m / 120f : m;
            int plus = (int)reste;
            if (plus != 0) { reste -= plus; gestes.Volume(plus); }
        }
    }
}
