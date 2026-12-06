using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Curseur de la souris, partagé par les caméras (à pied et en voiture) :
/// capturé pendant le jeu, Échap le libère, un clic le recapture.
/// </summary>
public static class GameCursor
{
    public static void SetLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    /// <summary>À appeler chaque image par la caméra active.</summary>
    public static void HandleInput()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            SetLocked(false);
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            SetLocked(true);
    }
}
