
using UnityEngine;
using UnityEngine.InputSystem;

public class Linterna : MonoBehaviour
{
    public GameObject luz;

    void Update()
    {
        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            luz.SetActive(!luz.activeSelf);
        }
    }
}
