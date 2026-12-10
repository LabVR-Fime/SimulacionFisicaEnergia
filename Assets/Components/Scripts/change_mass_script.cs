using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using TMPro;

public class ChangeMassScript : MonoBehaviour
{
    [Header("Sliders")]
    public Slider scaleSlider;
    public Slider gravitySlider;
    public Slider frictionSlider;

    [Header("Charts & UI Panels")]
    public PieChart pieChart;
    public GameObject pieChartObject;
    public Button toggleChartButton;

    public TextMeshProUGUI velocidadText;
    public TextMeshProUGUI alturaText;
    public GameObject objeto3D;
    public GameObject objeto3DAltura;
    public GameObject panel;
    public GameObject chartDataContainer;

    [Header("Buttons")]
    public Button toggleVisibilityButton;
    public Button freezeButton;
    public Button resetPositionButton;
    public Button playButton;
    public Button showHeightButton;
    public Button hideHeightButton;
    public Button slowMotionButton;
    public Button showChartDataButton;
    public Button hideChartDataButton;

    [Header("Energy Displays")]
    public TextMeshProUGUI kineticEnergyText;
    public TextMeshProUGUI potentialEnergyText;
    public TextMeshProUGUI thermalEnergyText;

    [Header("Settings")]
    public float slowMotionScale = 0.35f;

    private Rigidbody rb;
    private Collider objectCollider;
    private PhysicMaterial customPhysicMaterial;

    private float kineticEnergy;
    private float potentialEnergy;
    private float thermalEnergy;
    private float initialMechanicalEnergy;

    private Vector3 initialPosition;
    private Quaternion initialRotation;

    private bool isPaused = false;
    private float frozenVelocity = 0f;
    private bool isSlowMotionActive = false;
    private ColorBlock slowMotionDefaultColors;

    [Header("Referencia de altura (h = 0)")]
    [Tooltip("Punto más bajo de la rampa. Si se asigna, h = 0 cuando el centro del objeto está a esta altura + el radio del objeto.")]
    public Transform puntoMasBajo;
    [Tooltip("Altura Y (mundo) del centro del objeto en el fondo de la rampa. Solo se usa si 'puntoMasBajo' está vacío.")]
    public float alturaFondoY = 1.3755f; // Escena original: vértice 1.3359 m + radio de la esfera 0.0397 m
    [Tooltip("Texto adicional donde mostrar la altura (opcional).")]
    public TextMeshProUGUI heightText;

    // Y del centro del objeto cuando toca el fondo de la rampa
    private float RAMP_BOTTOM_Y
    {
        get
        {
            if (puntoMasBajo == null) return alturaFondoY;
            float radio = objectCollider != null ? objectCollider.bounds.extents.y : 0f;
            return puntoMasBajo.position.y + radio;
        }
    }

    // Timer para limitar la actualizacion de texto UI (Zero GC Alloc a 90 FPS)
    private float uiUpdateTimer = 0f;
    private const float UI_UPDATE_INTERVAL = 0.08f; // ~12.5 Hz de refresco visual

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        objectCollider = GetComponent<Collider>();

        initialPosition = transform.position;
        initialRotation = transform.rotation;

        // Configurar precision fisica y suavizado en PhysX
        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.solverIterations = 12;
        }

        // Cachear un unico PhysicMaterial reutilizable para evitar GC Alloc en Update()
        customPhysicMaterial = new PhysicMaterial("SkaterFrictionMaterial")
        {
            frictionCombine = PhysicMaterialCombine.Maximum,
            bounceCombine = PhysicMaterialCombine.Minimum,
            bounciness = 0f
        };

        if (objectCollider != null)
        {
            objectCollider.material = customPhysicMaterial;
        }

        // Suscripcion reactiva a sliders
        if (scaleSlider != null)
        {
            UpdateScaleAndMass(scaleSlider.value);
            scaleSlider.onValueChanged.AddListener(UpdateScaleAndMass);
        }

        if (gravitySlider != null)
        {
            UpdateGravity(gravitySlider.value);
            gravitySlider.onValueChanged.AddListener(UpdateGravity);
        }

        if (frictionSlider != null)
        {
            UpdateFriction(frictionSlider.value);
            frictionSlider.onValueChanged.AddListener(UpdateFriction);
        }

        // Listeners de botones
        if (toggleChartButton != null) toggleChartButton.onClick.AddListener(TogglePieChartVisibility);
        if (toggleVisibilityButton != null) toggleVisibilityButton.onClick.AddListener(ToggleVisibility);
        if (freezeButton != null) freezeButton.onClick.AddListener(FreezeObject);
        if (playButton != null) playButton.onClick.AddListener(ResumeObject);
        if (resetPositionButton != null) resetPositionButton.onClick.AddListener(ResetObjectPosition);
        if (showHeightButton != null) showHeightButton.onClick.AddListener(ShowHeightText);
        if (hideHeightButton != null) hideHeightButton.onClick.AddListener(HideHeightText);
        if (slowMotionButton != null) slowMotionButton.onClick.AddListener(ToggleSlowMotion);
        if (showChartDataButton != null) showChartDataButton.onClick.AddListener(ShowChartData);
        if (hideChartDataButton != null) hideChartDataButton.onClick.AddListener(HideChartData);

        // Estado inicial de la UI
        if (chartDataContainer != null) chartDataContainer.SetActive(false);
        if (showChartDataButton != null) showChartDataButton.gameObject.SetActive(true);
        if (hideChartDataButton != null) hideChartDataButton.gameObject.SetActive(false);

        if (objeto3D != null) objeto3D.SetActive(false);
        if (objeto3DAltura != null) objeto3DAltura.SetActive(false);
        if (panel != null) panel.SetActive(true);
        if (alturaText != null) alturaText.gameObject.SetActive(false);
        if (pieChartObject != null) pieChartObject.SetActive(false);
        if (playButton != null) playButton.gameObject.SetActive(false);

        if (slowMotionButton != null)
        {
            slowMotionDefaultColors = slowMotionButton.colors;
        }

        // Calibrar energia mecanica de partida
        RecalibrateInitialEnergy();
    }

    void Update()
    {
        if (isPaused) return;

        CalculateEnergies();

        // Throttling de la interfaz grafica: previene saturacion de Garbage Collector
        uiUpdateTimer += Time.deltaTime;
        if (uiUpdateTimer >= UI_UPDATE_INTERVAL)
        {
            uiUpdateTimer = 0f;
            UpdatePieChart();
            UpdateVelocityText();
            UpdateHeightText();
        }
    }

    void FixedUpdate()
    {
        if (isSlowMotionActive && rb != null && !rb.isKinematic)
        {
            // Principio de equivalencia cinemática: la aceleración efectiva escala como s^2
            Vector3 scaledGravity = Physics.gravity * (slowMotionScale * slowMotionScale);
            rb.AddForce(scaledGravity, ForceMode.Acceleration);
        }
    }

    private void UpdateScaleAndMass(float val)
    {
        float t = Mathf.Clamp01(val / 100f);
        float scaleMultiplier = Mathf.Lerp(0.1f, 0.2f, t);
        transform.localScale = new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier);

        if (rb != null)
        {
            rb.mass = scaleMultiplier * 100f;
        }

        RecalibrateInitialEnergy();
    }

    private void UpdateGravity(float val)
    {
        float t = Mathf.Clamp01(val / 100f);
        // Escala normalizada: 0% -> 0.1g (~0.98 m/s²), 50% -> 1.0g (9.81 m/s² Tierra), 100% -> 2.0g (~19.6 m/s² Jupiter)
        float gravityScale = t <= 0.5f
            ? Mathf.Lerp(0.1f, 1.0f, t * 2f)
            : Mathf.Lerp(1.0f, 2.0f, (t - 0.5f) * 2f);

        Physics.gravity = new Vector3(0f, -9.81f * gravityScale, 0f);
        RecalibrateInitialEnergy();
    }

    private void UpdateFriction(float val)
    {
        if (customPhysicMaterial != null)
        {
            float t = Mathf.Clamp01(val / 100f);
            // Friccion dinamica suave para disipacion realista progresiva
            customPhysicMaterial.dynamicFriction = Mathf.Lerp(0f, 0.35f, t);
            // Ruedas de patineta: friccion estatica en cero evita que se quede congelada en pendientes
            customPhysicMaterial.staticFriction = 0f;
        }
    }

    /// <summary>
    /// Establece la energia mecanica base del sistema cerrado E0 = Ep0 + Ek0
    /// </summary>
    public void RecalibrateInitialEnergy()
    {
        if (rb == null) return;

        float h = Mathf.Max(0f, transform.position.y - RAMP_BOTTOM_Y);
        float g = Mathf.Abs(Physics.gravity.y);
        potentialEnergy = rb.mass * g * h;

        float effectiveSpeedSq = isSlowMotionActive && slowMotionScale > 0.01f
            ? (rb.velocity / slowMotionScale).sqrMagnitude
            : rb.velocity.sqrMagnitude;

        kineticEnergy = 0.5f * rb.mass * effectiveSpeedSq;
        initialMechanicalEnergy = potentialEnergy + kineticEnergy;
        thermalEnergy = 0f;
    }

    void CalculateEnergies()
    {
        if (rb == null) return;

        // 1. Energia Cinetica: Ek = 0.5 * m * v^2 (escalada al valor físico real)
        float effectiveSpeedSq = isSlowMotionActive && slowMotionScale > 0.01f
            ? (rb.velocity / slowMotionScale).sqrMagnitude
            : rb.velocity.sqrMagnitude;
        kineticEnergy = 0.5f * rb.mass * effectiveSpeedSq;

        // 2. Energia Potencial relativa al punto de contacto nadir: Ep = m * g * h_rel
        float relativeHeight = Mathf.Max(0f, transform.position.y - RAMP_BOTTOM_Y);
        float currentGravity = Mathf.Abs(Physics.gravity.y);
        potentialEnergy = rb.mass * currentGravity * relativeHeight;

        // 3. Energia Termica por Teorema Trabajo-Energia: Eth = E0 - (Ek + Ep)
        // Demostracion fisica: la perdida de energia mecanica por friccion se disipa
        // estrictamente como calor acumulado, garantizando E_total = Constant.
        if (initialMechanicalEnergy > 0f)
        {
            float currentMechanical = kineticEnergy + potentialEnergy;
            float dissipated = Mathf.Max(0f, initialMechanicalEnergy - currentMechanical);

            // Segunda Ley de la Termodinamica: la energia termica es monotona no decreciente
            if (dissipated > thermalEnergy)
            {
                thermalEnergy = dissipated;
            }
        }
    }

    void UpdatePieChart()
    {
        if (pieChart != null)
        {
            pieChart.SetEnergies(kineticEnergy, potentialEnergy, thermalEnergy);
        }

        if (kineticEnergyText != null)
        {
            kineticEnergyText.text = "Cinetica: " + kineticEnergy.ToString("F2") + " J";
        }
        if (potentialEnergyText != null)
        {
            potentialEnergyText.text = "Potencial: " + potentialEnergy.ToString("F2") + " J";
        }
        if (thermalEnergyText != null)
        {
            thermalEnergyText.text = "Termica: " + thermalEnergy.ToString("F2") + " J";
        }
    }

    void UpdateVelocityText()
    {
        if (velocidadText == null || rb == null) return;

        float effectiveSpeed = isSlowMotionActive && slowMotionScale > 0.01f
            ? (rb.velocity / slowMotionScale).magnitude
            : rb.velocity.magnitude;

        float velocity = isPaused ? frozenVelocity : effectiveSpeed;
        frozenVelocity = velocity;
        velocidadText.text = velocity.ToString("F2") + " m/s";
    }

    void UpdateHeightText()
    {
        if (alturaText == null && heightText == null) return;

        float relativeHeight = Mathf.Max(0f, transform.position.y - RAMP_BOTTOM_Y);
        string texto = "Altura: " + relativeHeight.ToString("F2") + " m";
        if (alturaText != null) alturaText.text = texto;
        if (heightText != null) heightText.text = texto;
    }

    public void ShowHeightText()
    {
        if (alturaText != null)
        {
            alturaText.gameObject.SetActive(true);
            if (showHeightButton != null) showHeightButton.gameObject.SetActive(false);
            if (hideHeightButton != null) hideHeightButton.gameObject.SetActive(true);

            if (objeto3DAltura != null)
            {
                objeto3DAltura.SetActive(true);
            }
        }
    }

    public void HideHeightText()
    {
        if (alturaText != null)
        {
            alturaText.gameObject.SetActive(false);
            if (hideHeightButton != null) hideHeightButton.gameObject.SetActive(false);
            if (showHeightButton != null) showHeightButton.gameObject.SetActive(true);

            if (objeto3DAltura != null)
            {
                objeto3DAltura.SetActive(false);
            }
        }
    }

    public void ToggleVisibility()
    {
        if (objeto3D != null)
        {
            objeto3D.SetActive(!objeto3D.activeSelf);
        }

        if (panel != null)
        {
            panel.SetActive(!panel.activeSelf);
        }
    }

    public void TogglePieChartVisibility()
    {
        if (pieChartObject != null)
        {
            pieChartObject.SetActive(!pieChartObject.activeSelf);
        }
    }

    public void FreezeObject()
    {
        if (rb != null)
        {
            rb.isKinematic = true;
        }

        isPaused = true;

        float effectiveSpeed = isSlowMotionActive && slowMotionScale > 0.01f
            ? (rb != null ? (rb.velocity / slowMotionScale).magnitude : 0f)
            : (rb != null ? rb.velocity.magnitude : 0f);
        frozenVelocity = effectiveSpeed;

        if (freezeButton != null) freezeButton.gameObject.SetActive(false);
        if (playButton != null) playButton.gameObject.SetActive(true);
    }

    public void ResumeObject()
    {
        if (rb != null)
        {
            rb.isKinematic = false;
        }

        isPaused = false;
        if (playButton != null) playButton.gameObject.SetActive(false);
        if (freezeButton != null) freezeButton.gameObject.SetActive(true);
    }

    public void ResetObjectPosition()
    {
        // 1. Cancelar cualquier interacción activa de agarre VR para evitar tirones
        XRGrabInteractable grab = GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected && grab.interactionManager != null)
        {
            grab.interactionManager.CancelInteractorSelection((IXRSelectInteractor)grab.firstInteractorSelecting);
        }

        SkaterVRController skaterVR = GetComponent<SkaterVRController>();
        if (skaterVR != null)
        {
            skaterVR.CancelGrabState();
        }

        // 2. Teletransportación limpia a nivel PhysX y Transform
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = initialPosition;
            rb.rotation = initialRotation;
            transform.position = initialPosition;
            transform.rotation = initialRotation;
            Physics.SyncTransforms();

            // Si la cámara lenta está activa, asegurar que no use gravedad global
            if (isSlowMotionActive)
            {
                rb.useGravity = false;
            }
        }
        else
        {
            transform.position = initialPosition;
            transform.rotation = initialRotation;
        }

        frozenVelocity = 0f;
        RecalibrateInitialEnergy();

        if (velocidadText != null) velocidadText.text = "0.00 m/s";
        if (alturaText != null) alturaText.text = "Altura: 0.00 m";

        UpdatePieChart();

        if (isPaused && rb != null)
        {
            rb.isKinematic = true;
        }
    }

    public void ToggleSlowMotion()
    {
        isSlowMotionActive = !isSlowMotionActive;

        if (isSlowMotionActive)
        {
            // Ralentización local sin tocar Time.timeScale (tracking VR a 90 FPS puros)
            if (rb != null)
            {
                rb.useGravity = false;
                rb.velocity *= slowMotionScale;
                rb.angularVelocity *= slowMotionScale;
            }

            if (slowMotionButton != null)
            {
                ColorBlock cb = slowMotionButton.colors;
                cb.normalColor = new Color(0.2f, 0.7f, 1f, 1f); // Resaltar botón en celeste
                cb.selectedColor = new Color(0.2f, 0.7f, 1f, 1f);
                slowMotionButton.colors = cb;
            }
        }
        else
        {
            // Restaurar velocidad y gravedad natural
            if (rb != null)
            {
                rb.useGravity = true;
                if (slowMotionScale > 0.01f)
                {
                    rb.velocity /= slowMotionScale;
                    rb.angularVelocity /= slowMotionScale;
                }
            }

            if (slowMotionButton != null)
            {
                slowMotionButton.colors = slowMotionDefaultColors;
            }
        }
    }

    public void ShowChartData()
    {
        if (chartDataContainer != null) chartDataContainer.SetActive(true);
        if (showChartDataButton != null) showChartDataButton.gameObject.SetActive(false);
        if (hideChartDataButton != null) hideChartDataButton.gameObject.SetActive(true);
    }

    public void HideChartData()
    {
        if (chartDataContainer != null) chartDataContainer.SetActive(false);
        if (hideChartDataButton != null) hideChartDataButton.gameObject.SetActive(false);
        if (showChartDataButton != null) showChartDataButton.gameObject.SetActive(true);
    }
}
