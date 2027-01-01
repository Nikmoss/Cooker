using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class Restart : MonoBehaviour
{
    // A held key must not restart each newly loaded scene again.
    bool backspaceHeld = true;

    void Update()
    {
        bool pressed = Keyboard.current != null && Keyboard.current.backspaceKey.isPressed;
        bool edge = pressed && !backspaceHeld;
        backspaceHeld = pressed;
        if (!edge) return;

        Plate.ClearContinuation();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
