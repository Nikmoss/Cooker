using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class Restart : MonoBehaviour
{
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame)
        {
            Plate.ClearContinuation();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
