using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Curseur de la souris, partagé par les caméras (à pied et en voiture) :
/// capturé pendant le jeu, Échap le libère, un clic le recapture.
/// Une fenêtre avec des boutons (panneau de test) peut garder la souris libre avec SourisLibre.
/// </summary>
public static class GameCursor
{
    private static bool sourisLibre;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        sourisLibre = false;
        ImageDeCapture = -1;
    }

    /// <summary>Vrai pendant qu'une fenêtre utilise la souris : un clic ne la recapture pas, et les armes ne tirent pas.</summary>
    public static bool SourisLibre
    {
        get => sourisLibre;
        set
        {
            if (sourisLibre == value) return;
            sourisLibre = value;
            SetLocked(!value);
        }
    }

    /// <summary>Image où un clic a recapturé la souris (ce clic-là ne doit pas tirer).</summary>
    public static int ImageDeCapture { get; private set; } = -1;

    public static void SetLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    /// <summary>À appeler chaque image par la caméra active.</summary>
    public static void HandleInput()
    {
        if (sourisLibre) return;
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            SetLocked(false);
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            SetLocked(true);
            ImageDeCapture = Time.frameCount;
        }
    }
}
