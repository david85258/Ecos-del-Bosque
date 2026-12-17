using System;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

/// <summary>
/// Para que un jugador pueda usar el touchpad del portatil mientras el otro usa un raton.
/// Windows, por defecto, apaga el touchpad si hay un raton conectado y lo ignora mientras se
/// teclea (para no mover el cursor con la palma). Con dos jugadores en el mismo portatil eso
/// lo deja inservible, asi que durante la partida se cambian esos dos ajustes y al salir se
/// devuelven como estaban. El cambio no se guarda en el perfil de Windows (solo dura la sesion).
/// Requiere Windows 10 1903 o posterior con touchpad de precision; si no, no hace nada.
/// </summary>
public static class Touchpad
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    const uint SPI_GETTOUCHPADPARAMETERS = 0x00AE;
    const uint SPI_SETTOUCHPADPARAMETERS = 0x00AF;
    const uint VERSION = 1; // TOUCHPAD_PARAMETERS_LATEST_VERSION
    const uint MAS_SENSIBLE = 0; // TOUCHPAD_SENSITIVITY_LEVEL_MOST_SENSITIVE: no ignora nada al teclear

    // Bits de flags1 / flags2 (campos de bits de TOUCHPAD_PARAMETERS)
    const uint TOUCHPAD_PRESENTE = 1u << 0;
    const uint ACTIVO_CON_RATON = 1u << 0;

    [StructLayout(LayoutKind.Sequential)]
    struct TOUCHPAD_PARAMETERS
    {
        public uint versionNumber;
        public uint maxSupportedContacts;
        public uint legacyTouchpadFeatures;
        public uint flags1; // touchpadPresent, legacyTouchpadPresent, externalMousePresent, touchpadEnabled, ...
        public uint flags2; // allowActiveWhenMousePresent, feedbackEnabled, tapEnabled, ...
        public uint sensitivityLevel;
        public uint cursorSpeed;
        public uint feedbackIntensity;
        public uint clickForceSensitivity;
        public uint rightClickZoneWidth;
        public uint rightClickZoneHeight;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfoW(uint action, uint param, ref TOUCHPAD_PARAMETERS valor, uint winIni);

    static TOUCHPAD_PARAMETERS original;
    static bool cambiado;

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    static void EnganchaEditor()
    {
        // Si se para el Play o se recompila sin pasar por OnDestroy, se devuelve igual.
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Restaurar;
        UnityEditor.EditorApplication.playModeStateChanged += s =>
        {
            if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode) Restaurar();
        };
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void EnganchaSalida()
    {
        Application.quitting -= Restaurar;
        Application.quitting += Restaurar;
    }

    /// <summary>Deja el touchpad activo aunque haya raton y sin ignorarlo al teclear.</summary>
    public static void MantenerActivo()
    {
        if (cambiado || !Leer(out TOUCHPAD_PARAMETERS p) || (p.flags1 & TOUCHPAD_PRESENTE) == 0)
            return;

        if ((p.flags2 & ACTIVO_CON_RATON) != 0 && p.sensitivityLevel == MAS_SENSIBLE)
            return; // ya esta bien

        TOUCHPAD_PARAMETERS nuevo = p;
        nuevo.flags2 |= ACTIVO_CON_RATON;
        nuevo.sensitivityLevel = MAS_SENSIBLE;
        if (Escribir(nuevo))
        {
            original = p;
            cambiado = true;
        }
    }

    /// <summary>Devuelve los ajustes del touchpad como estaban antes de MantenerActivo.</summary>
    public static void Restaurar()
    {
        if (!cambiado)
            return;
        cambiado = false;
        Escribir(original);
    }

    static bool Leer(out TOUCHPAD_PARAMETERS p)
    {
        p = new TOUCHPAD_PARAMETERS { versionNumber = VERSION };
        try
        {
            return SystemParametersInfoW(SPI_GETTOUCHPADPARAMETERS, (uint)Marshal.SizeOf<TOUCHPAD_PARAMETERS>(), ref p, 0);
        }
        catch (Exception)
        {
            return false; // Windows antiguo
        }
    }

    static bool Escribir(TOUCHPAD_PARAMETERS p)
    {
        p.versionNumber = VERSION;
        try
        {
            // winIni = 0: no se guarda en el perfil, solo dura hasta cerrar sesion.
            bool ok = SystemParametersInfoW(SPI_SETTOUCHPADPARAMETERS, (uint)Marshal.SizeOf<TOUCHPAD_PARAMETERS>(), ref p, 0);
            if (!ok)
                Debug.LogWarning("Touchpad: Windows no ha dejado cambiar los ajustes del touchpad (error " + Marshal.GetLastWin32Error() + ").");
            return ok;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Touchpad: " + e.Message);
            return false;
        }
    }
#else
    public static void MantenerActivo() { }
    public static void Restaurar() { }
#endif
}
