using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Coloca la cabeza del jugador en el punto de inicio de la escena (posición y dirección del XR Origin).
///
/// Con OpenXR y Tracking Origin = Floor, el origen es el centro del área de juego (guardián en Quest,
/// Room Setup en SteamVR). Si la persona no está parada justo en ese centro, aparece desplazada respecto
/// al punto de inicio: puede quedar pegada a una pared o del otro lado. Este componente mueve el rig una
/// sola vez, cuando el visor ya reporta su posición, para que la cabeza quede sobre el XR Origin mirando
/// hacia su frente. La altura no se toca (la da el piso real).
///
/// Lo agrega PlatformModeBootstrap en modo VR al cargar cada escena; se destruye al terminar.
/// </summary>
public class XRSpawnAligner : MonoBehaviour
{
    const float TrackingTimeout = 5f;

    XROrigin origin;
    Vector3 spawnPosition;
    Vector3 spawnForward;

    public static void AlignAll()
    {
        foreach (var o in FindObjectsOfType<XROrigin>())
            if (o.GetComponent<XRSpawnAligner>() == null)
                o.gameObject.AddComponent<XRSpawnAligner>();
    }

    void Awake()
    {
        origin = GetComponent<XROrigin>();
        spawnPosition = transform.position;
        spawnForward = Vector3.ProjectOnPlane(transform.forward, transform.up).normalized;
    }

    IEnumerator Start()
    {
        Transform cam = origin != null && origin.Camera != null ? origin.Camera.transform : null;
        if (cam == null) { Destroy(this); yield break; }

        // Esperar a que el visor reporte una posición (antes la cámara está en (0,0,0) local).
        float t = 0f;
        while (t < TrackingTimeout && (!XRSettings.isDeviceActive || cam.localPosition.sqrMagnitude < 1e-6f))
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        // Dar un par de frames para que XROrigin aplique el modo Floor.
        yield return null;
        yield return null;

        if (XRSettings.isDeviceActive && cam.localPosition.sqrMagnitude >= 1e-6f)
        {
            var up = transform.up;
            origin.MatchOriginUpCameraForward(up, spawnForward);
            Vector3 camPos = cam.position;
            Vector3 target = spawnPosition + Vector3.Project(camPos - spawnPosition, up); // misma altura de cabeza
            origin.MoveCameraToWorldLocation(target);
            Physics.SyncTransforms();
            Debug.Log($"[XRSpawnAligner] Jugador colocado en el punto de inicio de '{gameObject.scene.name}'.");
        }

        Destroy(this);
    }
}
