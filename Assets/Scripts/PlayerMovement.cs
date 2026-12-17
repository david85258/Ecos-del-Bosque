
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float speed = 5f;

    [Header("Salto")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Camara")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float sensibilidadMin = 0.1f;
    [SerializeField] private float sensibilidadMax = 0.75f;

    [Header("Animacion")]
    [Tooltip("Si se deja vacio, se busca en los hijos (el modelo).")]
    public Animator rubenAnimator;
    [Tooltip("Suavizado del parametro Speed, para que no salte entre quieto, andar y correr.")]
    [SerializeField] private float suavizadoVelocidad = 0.1f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private CharacterController controller;
    private float xRotation = 0f;
    private float verticalVelocity;
    private float mouseSensitivity;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        mouseSensitivity = Mathf.Lerp(sensibilidadMin, sensibilidadMax, Ajustes.GetSensibilidad());

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (rubenAnimator == null)
            rubenAnimator = GetComponentInChildren<Animator>();

        // Quien mueve al jugador es el CharacterController. Si el Animator aplicara
        // el root motion de los clips, el modelo se iria separando del jugador.
        if (rubenAnimator != null)
            rubenAnimator.applyRootMotion = false;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        HandleMovement();
        HandleLook();
        HandleCursor();
    }

    private void HandleMovement()
    {
        Vector2 input = Vector2.zero;
        bool jumpPressed = false;
        float speedfinal = speed;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed) input.y += 1;
            if (Keyboard.current.sKey.isPressed) input.y -= 1;
            if (Keyboard.current.dKey.isPressed) input.x += 1;
            if (Keyboard.current.aKey.isPressed) input.x -= 1;
            if (Keyboard.current.shiftKey.isPressed) speedfinal = speed * 2;

            input = input.normalized;
            jumpPressed = Keyboard.current.spaceKey.wasPressedThisFrame;
        }

        bool grounded = controller.isGrounded;

        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (grounded && jumpPressed)
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speedfinal;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);

        ActualizarAnimacion();
    }

    /// <summary>Speed = velocidad horizontal real / velocidad de andar:
    /// 0 quieto, 1 andando, 2 corriendo (umbrales del blend tree "Locomocion").</summary>
    private void ActualizarAnimacion()
    {
        if (rubenAnimator == null || speed <= 0f)
            return;

        Vector3 velocidad = controller.velocity;
        velocidad.y = 0f;
        rubenAnimator.SetFloat(SpeedHash, velocidad.magnitude / speed, suavizadoVelocidad, Time.deltaTime);
    }

    private void HandleLook()
    {
        if (Mouse.current == null || !playerCamera ||
            Cursor.lockState != CursorLockMode.Locked)
            return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();

        float mouseX = mouseDelta.x * mouseSensitivity;
        float mouseY = mouseDelta.y * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        playerCamera.localRotation =
            Quaternion.Euler(xRotation, 0f, 0f);
    }

    private void HandleCursor()
    {
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
