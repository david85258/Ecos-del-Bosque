using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
using System.Threading;
using Linearstar.Windows.RawInput;
using Linearstar.Windows.RawInput.Native;
#endif

/// <summary>Codigos de tecla virtual de Windows que usa el juego.</summary>
public static class VKey
{
    public const int Backspace = 0x08, Enter = 0x0D, Escape = 0x1B, Space = 0x20;
    public const int Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
    public const int Digit1 = 0x31, Digit2 = 0x32;
    public const int A = 0x41, D = 0x44, E = 0x45, F = 0x46, S = 0x53, W = 0x57;
    public const int Numpad0 = 0x60, Numpad1 = 0x61, Numpad2 = 0x62;
    public const int F1 = 0x70;
    public const int LeftShift = 0xA0, RightShift = 0xA1, LeftCtrl = 0xA2, RightCtrl = 0xA3;
}

/// <summary>
/// Varios ratones y teclados por separado en Windows (sacado del proyecto IA Test).
/// RawInput.Sharp (licencia zlib, en Assets/Plugins/RawInputSharp) registra los dispositivos y
/// decodifica WM_INPUT; aqui solo esta la ventana invisible que recibe esos mensajes en un hilo
/// propio y el estado por dispositivo que consulta el juego.
/// Se puede llamar a <see cref="Update"/> varias veces por frame: solo procesa la primera.
/// </summary>
public static class RawInputHub
{
    /// <summary>Pasalo como dispositivo para combinar todos los ratones o teclados.</summary>
    public static readonly IntPtr AnyDevice = new IntPtr(-1);

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    public static bool IsSupported => true;
#else
    public static bool IsSupported => false;
#endif

    public static bool IsRunning { get; private set; }

    /// <summary>Dispositivos que han enviado algo desde que arranco, en orden de aparicion.</summary>
    public static IReadOnlyList<IntPtr> Mice => s_Mice;
    public static IReadOnlyList<IntPtr> Keyboards => s_Keyboards;

    struct RawEvent
    {
        public bool IsMouse;
        public IntPtr Device;
        public Vector2 Delta;
        public int Key;
        public bool Down;
    }

    static readonly object s_Lock = new object();
    static List<RawEvent> s_Incoming = new List<RawEvent>();
    static List<RawEvent> s_Processing = new List<RawEvent>();

    // Estado del frame actual (solo hilo principal).
    static readonly List<IntPtr> s_Mice = new List<IntPtr>();
    static readonly List<IntPtr> s_Keyboards = new List<IntPtr>();
    static readonly Dictionary<IntPtr, Vector2> s_MouseDelta = new Dictionary<IntPtr, Vector2>();
    static readonly Dictionary<IntPtr, HashSet<int>> s_Held = new Dictionary<IntPtr, HashSet<int>>();
    static readonly Dictionary<IntPtr, HashSet<int>> s_Pressed = new Dictionary<IntPtr, HashSet<int>>();
    static readonly Dictionary<IntPtr, string> s_Names = new Dictionary<IntPtr, string>();
    static int s_LastUpdateFrame = -1;
    static float s_NextRegisterCheck;
    static bool s_WasFocused;

    // Cada cuanto se comprueba que Unity no nos haya quitado el Raw Input (segundos).
    const float RegisterCheckInterval = 0.5f;

    public static void Update()
    {
        if (!IsRunning || s_LastUpdateFrame == Time.frameCount) return;
        s_LastUpdateFrame = Time.frameCount;

        s_MouseDelta.Clear();
        foreach (var set in s_Pressed.Values) set.Clear();

        lock (s_Lock)
        {
            (s_Incoming, s_Processing) = (s_Processing, s_Incoming);
        }

        // Raw Input llega aunque la ventana no tenga el foco: sin foco no se juega.
        // El primer frame con foco tambien se descarta: lo que llega es lo que se hizo fuera
        // (p.ej. mover el raton para volver a la ventana) y haria saltar la camara.
        bool focused = Application.isFocused;
        bool justFocused = focused && !s_WasFocused;
        s_WasFocused = focused;
        if (!focused || justFocused)
        {
            ReleaseAllKeys();
            s_Processing.Clear();
            if (justFocused)
                s_NextRegisterCheck = 0f; // al recuperar el foco Unity suele quitarnos el registro
            return;
        }

        foreach (var e in s_Processing)
        {
            if (e.IsMouse)
            {
                if (!s_Mice.Contains(e.Device)) s_Mice.Add(e.Device);
                s_MouseDelta[e.Device] = s_MouseDelta.TryGetValue(e.Device, out var acc) ? acc + e.Delta : e.Delta;
            }
            else
            {
                if (!s_Keyboards.Contains(e.Device)) s_Keyboards.Add(e.Device);
                var held = GetSet(s_Held, e.Device);
                if (e.Down)
                {
                    if (held.Add(e.Key)) GetSet(s_Pressed, e.Device).Add(e.Key); // ignora la autorrepeticion
                }
                else
                {
                    held.Remove(e.Key);
                }
            }
        }
        s_Processing.Clear();

        if (Time.unscaledTime >= s_NextRegisterCheck)
        {
            s_NextRegisterCheck = Time.unscaledTime + RegisterCheckInterval;
            EnsureRegistered();
        }
    }

    public static Vector2 GetMouseDelta(IntPtr device)
    {
        if (device != AnyDevice)
            return s_MouseDelta.TryGetValue(device, out var d) ? d : Vector2.zero;
        var sum = Vector2.zero;
        foreach (var d in s_MouseDelta.Values) sum += d;
        return sum;
    }

    /// <summary>
    /// Si el "raton" es un touchpad. Los touchpads de precision de Windows llegan sin handle (0);
    /// los antiguos (Synaptics, ELAN...) llegan como un raton mas y se reconocen por el nombre.
    /// </summary>
    public static bool IsTouchpad(IntPtr device)
    {
        if (device == IntPtr.Zero) return true;
        if (device == AnyDevice) return false;
        string name = GetDeviceName(device);
        return name.IndexOf("touch", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("synaptics", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("elan", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool IsKeyHeld(IntPtr keyboard, int vk) => Query(s_Held, keyboard, vk);
    public static bool WasKeyPressed(IntPtr keyboard, int vk) => Query(s_Pressed, keyboard, vk);

    /// <summary>Devuelve un teclado (distinto de <paramref name="exclude"/>) en el que se ha pulsado algo este frame.</summary>
    public static bool TryGetKeyboardWithPress(IntPtr exclude, out IntPtr keyboard)
    {
        foreach (var kv in s_Pressed)
        {
            if (kv.Key != exclude && kv.Value.Count > 0)
            {
                keyboard = kv.Key;
                return true;
            }
        }
        keyboard = IntPtr.Zero;
        return false;
    }

    static bool Query(Dictionary<IntPtr, HashSet<int>> sets, IntPtr device, int vk)
    {
        if (device != AnyDevice)
            return sets.TryGetValue(device, out var set) && set.Contains(vk);
        foreach (var set in sets.Values)
            if (set.Contains(vk)) return true;
        return false;
    }

    static HashSet<int> GetSet(Dictionary<IntPtr, HashSet<int>> sets, IntPtr device)
    {
        if (!sets.TryGetValue(device, out var set))
            sets[device] = set = new HashSet<int>();
        return set;
    }

    static void ReleaseAllKeys()
    {
        foreach (var set in s_Held.Values) set.Clear();
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    const uint WM_DESTROY = 0x0002;
    const uint WM_CLOSE = 0x0010;
    const uint WM_INPUT = 0x00FF;
    const uint WM_APP_REREGISTER = 0x8000 + 1;
    const int VK_SHIFT = 0x10, VK_CONTROL = 0x11;
    const int SCAN_RIGHT_SHIFT = 0x36;
    const int SM_CXSCREEN = 0, SM_CYSCREEN = 1, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;
    static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

    delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
        public uint lPrivate;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassExW(ref WNDCLASSEX wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool UnregisterClassW(string className, IntPtr hInstance);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateWindowExW(uint exStyle, string className, string windowName, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr hInstance, IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern int GetMessageW(out MSG msg, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG msg);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int exitCode);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);

    static readonly HidUsageAndPage[] s_Usages = { HidUsageAndPage.Mouse, HidUsageAndPage.Keyboard };

    static Thread s_Thread;
    static volatile IntPtr s_Hwnd;
    static string s_ClassName;
    static WndProc s_WndProc; // referencia viva para que el GC no recoja el callback
    static readonly List<RawInputDeviceRegistration> s_PreviousRegistrations = new List<RawInputDeviceRegistration>();
    static ManualResetEvent s_Ready;
    static readonly Dictionary<IntPtr, Vector2Int> s_LastAbsolute = new Dictionary<IntPtr, Vector2Int>();

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    static void HookEditorEvents()
    {
        // Hay que soltar la ventana nativa antes de recargar scripts o el callback quedaria colgando.
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Stop;
        UnityEditor.EditorApplication.playModeStateChanged += s =>
        {
            if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode) Stop();
        };
    }
#endif

    public static void Start()
    {
        if (s_Thread != null) return;

        // Guardamos a quien iba el raton/teclado (normalmente Unity) para devolverselo al parar.
        s_PreviousRegistrations.Clear();
        try
        {
            foreach (var r in RawInputDevice.GetRegisteredDevices())
                if (IsOurUsage(r.UsagePage, r.Usage)) s_PreviousRegistrations.Add(r);
        }
        catch (Exception e)
        {
            Debug.LogWarning("RawInputHub: no se pudieron leer los registros previos: " + e.Message);
        }

        // Con "Enter Play Mode Options" sin recarga de dominio los estaticos sobreviven entre
        // sesiones de Play: se reinicia todo lo que dependa del tiempo o del frame.
        s_LastUpdateFrame = -1;
        s_NextRegisterCheck = 0f;
        s_WasFocused = Application.isFocused;

        s_ClassName = "RawInputHub_" + Guid.NewGuid().ToString("N");
        s_Ready = new ManualResetEvent(false);
        s_Thread = new Thread(ThreadMain) { IsBackground = true, Name = "RawInputHub" };
        s_Thread.Start();
        s_Ready.WaitOne(2000);

        if (!IsRunning)
            Debug.LogWarning("RawInputHub: no se pudo registrar Raw Input; se usara la entrada normal de Unity.");
    }

    public static void Stop()
    {
        if (s_Thread == null) return;

        foreach (var usage in s_Usages)
        {
            try
            {
                int i = s_PreviousRegistrations.FindIndex(r => r.UsagePage == usage.UsagePage && r.Usage == usage.Usage);
                if (i >= 0) RawInputDevice.RegisterDevice(new[] { s_PreviousRegistrations[i] });
                else RawInputDevice.UnregisterDevice(usage);
            }
            catch (Exception e)
            {
                Debug.LogWarning("RawInputHub: no se pudo restaurar el registro de " + usage + ": " + e.Message);
            }
        }

        if (s_Hwnd != IntPtr.Zero)
            PostMessageW(s_Hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        s_Thread.Join(1000);
        s_Thread = null;
        s_Hwnd = IntPtr.Zero;
        IsRunning = false;

        lock (s_Lock) s_Incoming.Clear();
        s_Mice.Clear();
        s_Keyboards.Clear();
        s_MouseDelta.Clear();
        s_Held.Clear();
        s_Pressed.Clear();
        s_Names.Clear();
        s_LastAbsolute.Clear();
    }

    public static string GetDeviceName(IntPtr device)
    {
        if (device == IntPtr.Zero) return "Touchpad";
        if (s_Names.TryGetValue(device, out var cached)) return cached;

        string name;
        try
        {
            var info = RawInputDevice.FromHandle((RawInputDeviceHandle)device);
            name = !string.IsNullOrWhiteSpace(info.ProductName) ? info.ProductName.Trim()
                : !string.IsNullOrWhiteSpace(info.ManufacturerName) ? info.ManufacturerName.Trim()
                : info.VendorId != 0 ? $"VID {info.VendorId:X4} / PID {info.ProductId:X4}"
                : "Integrado";
        }
        catch (Exception)
        {
            name = "Integrado";
        }
        return s_Names[device] = name;
    }

    /// <summary>
    /// Unity puede volver a registrarse y quitarnos los mensajes (el editor lo hace siempre que la
    /// vista Game recupera el foco); si pasa, los recuperamos.
    /// </summary>
    static void EnsureRegistered()
    {
        if (s_Hwnd == IntPtr.Zero) return;
        int ours = 0;
        try
        {
            foreach (var r in RawInputDevice.GetRegisteredDevices())
                if (IsOurUsage(r.UsagePage, r.Usage) && r.HwndTarget == s_Hwnd) ours++;
        }
        catch (Exception)
        {
            return;
        }

        if (ours < s_Usages.Length)
        {

            ReleaseAllKeys(); // nos podemos haber perdido algun "tecla soltada"
            PostMessageW(s_Hwnd, WM_APP_REREGISTER, IntPtr.Zero, IntPtr.Zero);
        }
    }

    static bool IsOurUsage(ushort page, ushort usage)
    {
        foreach (var u in s_Usages)
            if (u.UsagePage == page && u.Usage == usage) return true;
        return false;
    }

    static void RegisterTo(IntPtr hwnd)
    {
        foreach (var usage in s_Usages)
            RawInputDevice.RegisterDevice(usage, RawInputDeviceFlags.InputSink, hwnd);
    }

    static void ThreadMain()
    {
        IntPtr hInstance = GetModuleHandleW(null);
        s_WndProc = WindowProc;
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_WndProc),
            hInstance = hInstance,
            lpszClassName = s_ClassName,
        };

        if (RegisterClassExW(ref wc) == 0)
        {
            s_Ready.Set();
            return;
        }

        IntPtr hwnd = CreateWindowExW(0, s_ClassName, "RawInputHub", 0, 0, 0, 0, 0,
            HWND_MESSAGE, IntPtr.Zero, hInstance, IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
        {
            UnregisterClassW(s_ClassName, hInstance);
            s_Ready.Set();
            return;
        }

        s_Hwnd = hwnd;
        try
        {
            RegisterTo(hwnd);
            IsRunning = true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("RawInputHub: " + e.Message);
        }
        s_Ready.Set();

        while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }

        UnregisterClassW(s_ClassName, hInstance);
    }

    [AOT.MonoPInvokeCallback(typeof(WndProc))]
    static IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_INPUT:
                try { HandleRawInput(lParam); }
                catch (Exception) { /* una excepcion aqui tumbaria el proceso */ }
                break;
            case WM_APP_REREGISTER:
                try { RegisterTo(hwnd); }
                catch (Exception) { }
                return IntPtr.Zero;
            case WM_CLOSE:
                DestroyWindow(hwnd);
                return IntPtr.Zero;
            case WM_DESTROY:
                PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    static void HandleRawInput(IntPtr lParam)
    {
        var data = RawInputData.FromHandle(lParam);
        IntPtr device = RawInputDeviceHandle.GetRawValue(data.Header.DeviceHandle);
        RawEvent e;

        switch (data)
        {
            case RawInputMouseData mouseData:
            {
                var m = mouseData.Mouse;
                Vector2 delta;
                if ((m.Flags & RawMouseFlags.MoveAbsolute) != 0)
                {
                    // Algunos touchpads/escritorio remoto mandan posiciones absolutas (0..65535).
                    bool virtualDesktop = (m.Flags & RawMouseFlags.VirtualDesktop) != 0;
                    float w = GetSystemMetrics(virtualDesktop ? SM_CXVIRTUALSCREEN : SM_CXSCREEN);
                    float h = GetSystemMetrics(virtualDesktop ? SM_CYVIRTUALSCREEN : SM_CYSCREEN);
                    var pos = new Vector2Int(m.LastX, m.LastY);
                    delta = s_LastAbsolute.TryGetValue(device, out var last)
                        ? new Vector2((pos.x - last.x) * w / 65535f, (pos.y - last.y) * h / 65535f)
                        : Vector2.zero;
                    s_LastAbsolute[device] = pos;
                }
                else
                {
                    delta = new Vector2(m.LastX, m.LastY);
                }

                if (delta == Vector2.zero) return;
                delta.y = -delta.y; // Raw Input: y hacia abajo. Lo pasamos a y hacia arriba como Unity.
                e = new RawEvent { IsMouse = true, Device = device, Delta = delta };
                break;
            }

            case RawInputKeyboardData keyboardData:
            {
                var k = keyboardData.Keyboard;
                int vk = k.VirutalKey; // (sic) asi se llama en la libreria
                if (vk == 0xFF) return; // parte de secuencias E1 (Pausa), no es una tecla real
                if (vk == VK_CONTROL)
                    vk = (k.Flags & RawKeyboardFlags.KeyE0) != 0 ? VKey.RightCtrl : VKey.LeftCtrl;
                else if (vk == VK_SHIFT)
                    vk = k.ScanCode == SCAN_RIGHT_SHIFT ? VKey.RightShift : VKey.LeftShift;
                e = new RawEvent { Device = device, Key = vk, Down = (k.Flags & RawKeyboardFlags.Up) == 0 };
                break;
            }

            default:
                return;
        }

        lock (s_Lock) s_Incoming.Add(e);
    }
#else
    public static void Start() { }
    public static void Stop() { }
    public static string GetDeviceName(IntPtr device) => "Desconocido";
    static void EnsureRegistered() { }
#endif
}
