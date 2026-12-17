using System;
using UnityEngine;

/// <summary>
/// Inventario compartido por los dos jugadores: si uno coge la llave la tienen los dos.
/// Cada IconoObjeto (uno por jugador) escucha <see cref="Cambiado"/> y lo muestra en su HUD.
/// Se vacia al empezar partida (GestorJugadores).
/// </summary>
public static class Inventario
{
    public static string NombreObjeto { get; private set; }
    public static int Cantidad { get; private set; }

    /// <summary>Imagen del objeto (la renderiza el IconoObjeto del jugador que lo cogio).</summary>
    public static Texture Icono { get; private set; }

    public static event Action Cambiado;

    public static bool Tiene(string nombre) => Cantidad > 0 && NombreObjeto == nombre;

    /// <summary>Suma uno si es el mismo objeto; si es otro, lo sustituye.</summary>
    public static void Anadir(string nombre, Texture icono)
    {
        if (Tiene(nombre))
        {
            Cantidad++;
        }
        else
        {
            NombreObjeto = nombre;
            Cantidad = 1;
        }

        if (icono)
            Icono = icono;

        Cambiado?.Invoke();
    }

    public static void Quitar()
    {
        NombreObjeto = null;
        Cantidad = 0;
        Icono = null;
        Cambiado?.Invoke();
    }
}
