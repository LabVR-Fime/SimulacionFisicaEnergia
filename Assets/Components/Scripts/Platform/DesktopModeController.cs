using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Modo escritorio (sin visor). Lo crea PlatformModeBootstrap cuando no hay VR.
///
/// Reutiliza la interaccion de XR Interaction Toolkit en vez de duplicarla:
/// el control derecho se coloca en la camara y apunta hacia el mouse, y el clic izquierdo actua como gatillo.
/// Asi los botones, sliders y agarrar objetos funcionan igual que en VR (mismos eventos).
/// La linea del rayo se oculta (se veria de frente); el cursor del sistema es el puntero.
///
/// Controles:
///   WASD / flechas  mover          Shift        correr
///   Clic derecho + mouse  mirar    Clic izq.    interactuar / agarrar (mantener)
///   Rueda           acercar/alejar objeto agarrado
///   R               reiniciar skater   H   mostrar/ocultar ayuda
/// </summary>
[DefaultExecutionOrder(-30000)]
public class DesktopModeController : MonoBehaviour
{
    [SerializeField] float eyeHeight = 1.6f;
    [SerializeField] float walkSpeed = 2f;
    [SerializeField] float runSpeed = 4f;
    [SerializeField] float lookSensitivity = 0.15f;
    [SerializeField] float maxPitch = 85f;

    XROrigin origin;
    Camera cam;
    CharacterController characterController;
    ActionBasedController pointerController;
    float pitch;
    float verticalVelocity;
    bool showHelp = true;

    InputAction selectAction, activateAction, uiPressAction, translateAnchorAction;

    void Start()
    {
        origin = FindObjectOfType<XROrigin>();
        if (origin == null)
        {
            Debug.LogError("[DesktopMode] No se encontro XR Origin en la escena.");
            enabled = false;
            return;
        }

        cam = origin.Camera != null ? origin.Camera : Camera.main;
        characterController = origin.GetComponent<CharacterController>();

        DisableTracking(cam.gameObject);
        DisableLocomotion();
        SetupPointerController();
        SetupUIModule();

        pitch = 0f;
        cam.transform.localRotation = Quaternion.identity;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnDestroy()
    {
        selectAction?.Dispose();
        activateAction?.Dispose();
        uiPressAction?.Dispose();
        translateAnchorAction?.Dispose();
    }

    // ---------- Setup ----------

    static void DisableTracking(GameObject go)
    {
        // TrackedPoseDriver (Input System o legacy) moveria la camara/control con el visor.
        foreach (var b in go.GetComponents<Behaviour>())
            if (b != null && b.GetType().Name == "TrackedPoseDriver")
                b.enabled = false;
    }

    void DisableLocomotion()
    {
        foreach (var provider in FindObjectsOfType<LocomotionProvider>())
            provider.enabled = false;
    }

    void SetupPointerController()
    {
        ActionBasedController right = null;
        foreach (var c in origin.GetComponentsInChildren<ActionBasedController>(true))
        {
            if (c.name.ToLower().Contains("right")) right = c;
            else c.gameObject.SetActive(false); // control izquierdo fuera
        }

        if (right == null)
        {
            Debug.LogWarning("[DesktopMode] No se encontro 'Right Controller'; solo habra movimiento.");
            return;
        }

        pointerController = right;
        DisableTracking(right.gameObject);
        right.enableInputTracking = false;

        // Ocultar todo lo visual del control: modelos de mano y la linea del rayo. El rayo sale de la camara
        // hacia el cursor, asi que la linea se veria de frente como circulos azules/rojos alrededor del mouse.
        // El cursor del sistema funciona como puntero.
        foreach (var lineVisual in right.GetComponentsInChildren<XRInteractorLineVisual>(true))
        {
            if (lineVisual.reticle != null) lineVisual.reticle.SetActive(false);
            lineVisual.enabled = false;
        }
        foreach (var r in right.GetComponentsInChildren<Renderer>(true))
            r.enabled = false;

        // Solo el rayo; el interactor directo agarraria cosas pegadas a la camara.
        foreach (var direct in right.GetComponentsInChildren<XRDirectInteractor>(true))
            direct.gameObject.SetActive(false);

        foreach (var ray in right.GetComponentsInChildren<XRRayInteractor>(true))
        {
            ray.useForceGrab = false;      // el objeto se queda a distancia en vez de volar a la camara
            ray.allowAnchorControl = true; // rueda del mouse acerca/aleja
        }

        selectAction = new InputAction("DesktopSelect", InputActionType.Button, "<Mouse>/leftButton");
        activateAction = new InputAction("DesktopActivate", InputActionType.Button, "<Keyboard>/space");
        uiPressAction = new InputAction("DesktopUIPress", InputActionType.Button, "<Mouse>/leftButton");
        translateAnchorAction = new InputAction("DesktopTranslateAnchor", InputActionType.Value,
            "<Mouse>/scroll", processors: "scaleVector2(x=0,y=0.02)");

        right.selectAction = new InputActionProperty(selectAction);
        right.activateAction = new InputActionProperty(activateAction);
        right.uiPressAction = new InputActionProperty(uiPressAction);
        right.translateAnchorAction = new InputActionProperty(translateAnchorAction);

        selectAction.Enable();
        activateAction.Enable();
        uiPressAction.Enable();
        translateAnchorAction.Enable();
    }

    static void SetupUIModule()
    {
        // La UI se maneja con el rayo (TrackedDeviceGraphicRaycaster). Si tambien se deja el mouse directo,
        // cada clic contaria dos veces en los botones.
        foreach (var module in FindObjectsOfType<XRUIInputModule>())
        {
            module.enableMouseInput = false;
            module.enableTouchInput = false;
        }
    }

    // ---------- Loop ----------

    void Update()
    {
        if (origin == null) return;

        var mouse = Mouse.current;
        var keyboard = Keyboard.current;

        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
            origin.transform.Rotate(0f, delta.x, 0f, Space.World);
            pitch = Mathf.Clamp(pitch - delta.y, -maxPitch, maxPitch);
        }

        if (keyboard != null)
        {
            Move(keyboard);
            if (keyboard.hKey.wasPressedThisFrame) showHelp = !showHelp;
            if (keyboard.rKey.wasPressedThisFrame)
            {
                var skater = FindObjectOfType<SkaterVRController>();
                if (skater != null) skater.Respawn();
            }
        }

        UpdateCameraPose();
        UpdatePointerPose(mouse);
    }

    void Move(Keyboard keyboard)
    {
        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input, 1f);

        float speed = keyboard.leftShiftKey.isPressed ? runSpeed : walkSpeed;
        Transform t = origin.transform;
        Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(t.right, Vector3.up).normalized;
        Vector3 motion = (forward * input.y + right * input.x) * speed * Time.deltaTime;

        if (characterController != null && characterController.enabled)
        {
            verticalVelocity = characterController.isGrounded ? -0.5f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
            motion.y = verticalVelocity * Time.deltaTime;
            characterController.Move(motion);
        }
        else
        {
            t.position += motion;
        }
    }

    void UpdateCameraPose()
    {
        Transform offset = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : null;
        float offsetY = offset != null ? offset.localPosition.y : 0f;
        cam.transform.localPosition = new Vector3(0f, eyeHeight - offsetY, 0f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void UpdatePointerPose(Mouse mouse)
    {
        if (pointerController == null) return;

        Vector2 screen = mouse != null ? mouse.position.ReadValue() : new Vector2(Screen.width / 2f, Screen.height / 2f);
        Ray ray = cam.ScreenPointToRay(screen);
        pointerController.transform.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, cam.transform.up));
    }

    void OnGUI()
    {
        if (!showHelp) return;

        const string help =
            "<b>Modo escritorio</b>\n" +
            "WASD / flechas: mover   (Shift: correr)\n" +
            "Clic derecho + mouse: mirar\n" +
            "Clic izquierdo: botones, sliders, agarrar (mantener)\n" +
            "Rueda: acercar / alejar objeto agarrado\n" +
            "R: reiniciar skater    H: ocultar ayuda";

        var style = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 14,
            richText = true,
            padding = new RectOffset(10, 10, 8, 8)
        };
        style.normal.textColor = Color.white;
        GUI.Box(new Rect(10, 10, 390, 130), help, style);
    }
}
