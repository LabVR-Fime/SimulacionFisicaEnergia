using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Management;

/// <summary>
/// Decide al iniciar si la simulacion corre en VR o en modo escritorio (teclado y mouse).
///
/// - Android (Quest 2 / 3 / 3S standalone): XR se inicializa solo; aqui solo se coloca al jugador en el punto de inicio.
/// - PC (Windows): XR se inicializa manualmente aqui.
///     * Sin argumentos: intenta VR (OpenXR: SteamVR, Meta Link, WMR). Si no hay visor, cae a modo escritorio.
///     * "-teclado" o "-desktop": fuerza modo escritorio.
///     * "-vr": fuerza VR (sin caer a escritorio aunque falle).
///
/// Se crea solo al cargar la primera escena (RuntimeInitializeOnLoadMethod), no hace falta agregarlo a ninguna escena.
/// Sobrevive a los cambios de escena: en cada escena nueva vuelve a crear el modo escritorio o a
/// reajustar el XR Origin, segun el modo elegido al inicio.
/// </summary>
public class PlatformModeBootstrap : MonoBehaviour
{
    public static bool IsDesktopMode { get; private set; }
    static bool modeDecided;

    const float DisplayStartTimeout = 3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindObjectOfType<PlatformModeBootstrap>() != null)
            return;

        var go = new GameObject(nameof(PlatformModeBootstrap));
        DontDestroyOnLoad(go);
        go.AddComponent<PlatformModeBootstrap>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // Cada escena trae su propio XR Origin: hay que aplicarle el modo ya elegido.
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!modeDecided) return;
        if (IsDesktopMode)
            EnterDesktopMode($"escena '{scene.name}'");
        else
            OnVRSceneReady();
    }

    static void OnVRSceneReady()
    {
        ReinitializeXROrigins();
        XRSpawnAligner.AlignAll();
    }

    IEnumerator Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // En Quest el XR Plug-in Management inicializa OpenXR al arrancar.
        IsDesktopMode = false;
        modeDecided = true;
        XRSpawnAligner.AlignAll();
        yield break;
#else
        bool forceDesktop = HasArg("-teclado") || HasArg("-desktop");
        bool forceVR = HasArg("-vr");

        if (forceDesktop)
        {
            EnterDesktopMode("forzado por argumento");
            yield break;
        }

        var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        if (manager == null)
        {
            EnterDesktopMode("XR Management no configurado");
            yield break;
        }

        // Si XR ya esta activo (p. ej. "Initialize XR on Startup" encendido), no lo reinicializamos.
        if (manager.activeLoader == null)
        {
            Debug.Log("[PlatformMode] Inicializando OpenXR...");
            yield return manager.InitializeLoader();
        }

        if (manager.activeLoader == null)
        {
            if (forceVR)
                Debug.LogError("[PlatformMode] -vr: no se pudo inicializar OpenXR. Revisa que SteamVR / Meta Link este abierto y el visor conectado.");
            else
                EnterDesktopMode("no se encontro runtime OpenXR / visor");
            yield break;
        }

        manager.StartSubsystems();

        float t = 0f;
        while (!XRSettings.isDeviceActive && t < DisplayStartTimeout)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        if (XRSettings.isDeviceActive || forceVR)
        {
            IsDesktopMode = false;
            modeDecided = true;
            OnVRSceneReady();
            Debug.Log($"[PlatformMode] Modo VR activo ({XRSettings.loadedDeviceName}).");
            yield break;
        }

        manager.StopSubsystems();
        manager.DeinitializeLoader();
        EnterDesktopMode("el visor no inicio a tiempo");
#endif
    }

    /// <summary>
    /// XROrigin configura la altura (Camera Offset) en su Start(). En PC, XR se inicializa despues de cargar
    /// la escena, y si en ese Start() aun no hay subsistemas XR, XROrigin se da por inicializado sin aplicar
    /// el modo de seguimiento: el Camera Offset se queda con la altura fija de la escena (1.12 m) sumada a la
    /// altura real del visor, y el usuario aparece muy por encima del suelo.
    /// Reasignar RequestedTrackingOriginMode vuelve a ejecutar esa configuracion ya con XR activo.
    /// </summary>
    static void ReinitializeXROrigins()
    {
        foreach (var origin in FindObjectsOfType<XROrigin>())
            origin.RequestedTrackingOriginMode = origin.RequestedTrackingOriginMode;
    }

    static void EnterDesktopMode(string reason)
    {
        IsDesktopMode = true;
        modeDecided = true;
        Debug.Log($"[PlatformMode] Modo escritorio (teclado y mouse): {reason}.");

        if (FindObjectOfType<DesktopModeController>() == null)
            new GameObject(nameof(DesktopModeController)).AddComponent<DesktopModeController>();
    }

    static bool HasArg(string arg)
    {
        foreach (var a in Environment.GetCommandLineArgs())
            if (string.Equals(a, arg, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
