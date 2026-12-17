
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Enciende y apaga la linterna del jugador al que pertenece. La tecla sale de
/// ControlesJugadores (F, Retroceso para el J2 en teclado compartido, Y en mando):
/// con RawInputHub activo Unity no recibe el teclado, asi que no se puede leer
/// Keyboard.current directamente.
/// </summary>
public class Linterna : MonoBehaviour
{
    public GameObject luz;

    private PlayerMovement jugador;

    void Awake()
    {
        jugador = GetComponentInParent<PlayerMovement>();
    }

    void Update()
    {
        if (luz == null)
            return;

        if (PulsadoEsteFrame())
            luz.SetActive(!luz.activeSelf);
    }

    private bool PulsadoEsteFrame()
    {
        if (jugador != null)
            return jugador.Entrada.linterna;

        // Linterna suelta, sin jugador: teclado de Unity.
        return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
    }
}
