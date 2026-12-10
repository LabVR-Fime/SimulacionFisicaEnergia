using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(Rigidbody))]
public class SkaterVRController : MonoBehaviour
{
    [Header("Surface Alignment")]
    [Tooltip("Habilita la inclinación suave del skater según la curvatura de la rampa.")]
    [SerializeField] private bool enableSurfaceAlignment = true;
    [SerializeField] private float rayDistance = 0.5f;
    [SerializeField] private float alignmentSpeed = 12f;
    [SerializeField] private LayerMask surfaceLayerMask = ~0;

    [Header("Auto Respawn")]
    [Tooltip("Reinicia automáticamente el skater si cae al suelo o sale de la rampa.")]
    [SerializeField] private bool enableAutoRespawn = true;
    [SerializeField] private float floorYThreshold = 0.65f;
    [SerializeField] private float maxDistance = 6.0f;
    [SerializeField] private float respawnDelay = 1.0f;

    [Header("Haptics")]
    [SerializeField] private float grabHapticIntensity = 0.5f;
    [SerializeField] private float grabHapticDuration = 0.1f;

    private Rigidbody rb;
    private XRGrabInteractable grabInteractable;
    private ChangeMassScript changeMassScript;

    private Vector3 spawnPosition;
    private Quaternion spawnRotation;

    private bool isGrabbed = false;
    private float timeOutOfBounds = 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grabInteractable = GetComponent<XRGrabInteractable>();
        changeMassScript = GetComponent<ChangeMassScript>();
    }

    void Start()
    {
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;

        if (grabInteractable != null)
        {
            grabInteractable.selectEntered.AddListener(OnGrabbed);
            grabInteractable.selectExited.AddListener(OnReleased);
        }
    }

    void OnDestroy()
    {
        if (grabInteractable != null)
        {
            grabInteractable.selectEntered.RemoveListener(OnGrabbed);
            grabInteractable.selectExited.RemoveListener(OnReleased);
        }
    }

    void Update()
    {
        if (enableAutoRespawn && !isGrabbed)
        {
            CheckOutOfBounds();
        }
    }

    void FixedUpdate()
    {
        if (enableSurfaceAlignment && !isGrabbed && rb != null && !rb.isKinematic)
        {
            AlignWithSurface();
        }
    }

    private void AlignWithSurface()
    {
        Vector3 origin = transform.position + Vector3.up * 0.05f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayDistance, surfaceLayerMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 normal = hit.normal;

            Vector3 velocity = rb.velocity;
            Vector3 forward = velocity.sqrMagnitude > 0.04f ? velocity.normalized : transform.forward;
            Vector3 projectedForward = Vector3.ProjectOnPlane(forward, normal).normalized;

            if (projectedForward != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(projectedForward, normal);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * alignmentSpeed);
            }
        }
    }

    private void CheckOutOfBounds()
    {
        bool outOfBounds = transform.position.y < floorYThreshold ||
                           Vector3.Distance(transform.position, spawnPosition) > maxDistance;

        if (outOfBounds)
        {
            timeOutOfBounds += Time.deltaTime;
            if (timeOutOfBounds >= respawnDelay)
            {
                Respawn();
            }
        }
        else
        {
            timeOutOfBounds = 0f;
        }
    }

    public void Respawn()
    {
        timeOutOfBounds = 0f;
        isGrabbed = false;

        if (changeMassScript != null)
        {
            changeMassScript.ResetObjectPosition();
        }
        else
        {
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }

    public void CancelGrabState()
    {
        isGrabbed = false;
        timeOutOfBounds = 0f;
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        isGrabbed = true;
        timeOutOfBounds = 0f;

        if (args.interactorObject is XRBaseControllerInteractor controllerInteractor)
        {
            controllerInteractor.SendHapticImpulse(grabHapticIntensity, grabHapticDuration);
        }
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        isGrabbed = false;

        // Recalibrar la energia mecanica inicial al punto donde el usuario suelta el objeto
        if (changeMassScript != null)
        {
            changeMassScript.RecalibrateInitialEnergy();
        }
    }
}
