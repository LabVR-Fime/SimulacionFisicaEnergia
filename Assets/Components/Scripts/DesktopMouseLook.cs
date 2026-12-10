using UnityEngine;
using UnityEngine.InputSystem;

public class DesktopMouseLook : MonoBehaviour
{
    [Header("References")]
    public Transform playerBody;       // Objeto que rota en horizontal (ej. XR Origin o Player)
    public Transform cameraTransform;  // La cámara (Main Camera dentro de Camera Offset)

    [Header("Input Action")]
    public InputActionProperty lookAction; // Arrastra aquí la acción "Look"

    [Header("Settings")]
    public float sensitivity = 0.2f;
    public float maxLookAngle = 85f;

    private float xRotation = 0f;

    void OnEnable()
    {
        lookAction.action.Enable();
        Cursor.lockState = CursorLockMode.Locked; // Bloquea cursor al centro
        Cursor.visible = false;
    }

    void OnDisable()
    {
        lookAction.action.Disable();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        // Leer movimiento del mouse (Vector2)
        Vector2 delta = lookAction.action.ReadValue<Vector2>();

        // Rotación horizontal (yaw) para el cuerpo
        playerBody.Rotate(Vector3.up * delta.x * sensitivity);

        // Rotación vertical (pitch) para la cámara
        xRotation -= delta.y * sensitivity;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);

        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
