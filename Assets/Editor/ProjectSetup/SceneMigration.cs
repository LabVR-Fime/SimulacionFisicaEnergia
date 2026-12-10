using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Aplica a las escenas del repo los cambios de la versión EnergiaCinetica-VR (física, quiz, XR Origin).
/// Es idempotente: correrlo dos veces deja la escena igual.
/// Menú: LabVR > 0. Migrar escenas (integración).
/// </summary>
public static class SceneMigration
{
    const string MenuPath = "LabVR/0. Migrar escenas (integración)";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/1 UI Inicio.unity",
        "Assets/Scenes/2 Fisica Simulacion.unity",
    };

    // Si el centro del patinador queda 0.5 m por debajo del fondo de la rampa, se considera que cayó
    // y SkaterVRController lo regresa al inicio. (En el aula el piso está ~0.66 m bajo el fondo de la rampa.)
    const float FloorBelowRampBottom = 0.5f;

    static StringBuilder log;

    [MenuItem(MenuPath)]
    public static void MigrateAll()
    {
        log = new StringBuilder();
        foreach (var path in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            log.AppendLine($"## {path}");

            SetupXROrigins();
            SetupSkaters();
            SetupQuizzes();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneMigration]\n" + log);
    }

    // ---------- XR Origin ----------

    static void SetupXROrigins()
    {
        foreach (var origin in Object.FindObjectsOfType<XROrigin>(true))
        {
            Undo.RecordObject(origin, "Floor");
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            EditorUtility.SetDirty(origin);
            log.AppendLine($"XR Origin '{origin.name}': Tracking Origin = Floor");

            // Los controles de '2 Fisica Simulacion' quedaron apagados desde el commit a111b7b (mar 2025).
            foreach (var controller in origin.GetComponentsInChildren<ActionBasedController>(true))
            {
                if (controller.gameObject.activeSelf) continue;
                Undo.RecordObject(controller.gameObject, "Activar control");
                controller.gameObject.SetActive(true);
                log.AppendLine($"  '{controller.name}' activado");
            }

            // Que el CharacterController siga a la cabeza al moverse con el joystick (si no, la cabeza
            // atraviesa paredes porque el collider se queda en el centro del rig).
            if (origin.GetComponent<CharacterController>() != null)
            {
                foreach (var move in origin.GetComponentsInChildren<ContinuousMoveProviderBase>(true))
                {
                    var driver = move.GetComponent<CharacterControllerDriver>();
                    if (driver == null) driver = Undo.AddComponent<CharacterControllerDriver>(move.gameObject);
                    driver.locomotionProvider = move;
                    driver.minHeight = 0.5f;
                    driver.maxHeight = 2.2f;
                    EditorUtility.SetDirty(driver);
                    log.AppendLine($"  CharacterControllerDriver en '{move.name}'");
                }
            }
        }
    }

    // ---------- Física del patinador ----------

    static void SetupSkaters()
    {
        foreach (var cms in Object.FindObjectsOfType<ChangeMassScript>(true))
        {
            var go = cms.gameObject;
            log.AppendLine($"Patinador '{go.name}':");

            // 1. Física nueva activa; las anteriores se dejan en el objeto pero apagadas.
            cms.enabled = true;
            foreach (var b in go.GetComponents<MonoBehaviour>())
            {
                if (b == null) continue;
                string n = b.GetType().Name;
                if (n == "RampaDinamica" || n == "KinematicSkater")
                {
                    b.enabled = false;
                    log.AppendLine($"  {n} apagado");
                }
            }

            var rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.drag = 0f;
                EditorUtility.SetDirty(rb);
            }

            // 2. Sliders en escala 0-100 (la física los convierte: gravedad 0.1g-2g, fricción 0-0.35).
            SetSlider(cms.scaleSlider, 0f, "masa");
            SetSlider(cms.gravitySlider, 50f, "gravedad (50 = 1 g)");
            SetSlider(cms.frictionSlider, 0f, "fricción");

            // 3. Altura cero = fondo de la rampa.
            var col = go.GetComponent<Collider>();
            float radius = col != null ? col.bounds.extents.y : 0f;
            float? bottom = FindRampBottom(go, col);
            cms.puntoMasBajo = null;
            if (bottom.HasValue)
            {
                cms.alturaFondoY = bottom.Value + radius;
                log.AppendLine($"  fondo de la rampa y={bottom.Value:F4} -> alturaFondoY={cms.alturaFondoY:F4}");
            }
            else
            {
                log.AppendLine("  ¡No se encontró la rampa debajo del patinador! Revisa alturaFondoY a mano.");
            }
            EditorUtility.SetDirty(cms);

            // 4. Agarre VR: punto de agarre en el centro, con escala 1 en mundo.
            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab != null)
            {
                var attach = go.transform.Find("AttachTransform");
                if (attach == null)
                {
                    attach = new GameObject("AttachTransform").transform;
                    Undo.RegisterCreatedObjectUndo(attach.gameObject, "AttachTransform");
                    attach.SetParent(go.transform, false);
                }
                attach.localPosition = Vector3.zero;
                attach.localRotation = Quaternion.identity;
                var s = go.transform.lossyScale;
                attach.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                grab.attachTransform = attach;
                EditorUtility.SetDirty(grab);
            }

            // 5. Alineación a la rampa, respawn y vibración.
            var skater = go.GetComponent<SkaterVRController>();
            if (skater == null) skater = Undo.AddComponent<SkaterVRController>(go);
            var so = new SerializedObject(skater);
            if (bottom.HasValue)
                so.FindProperty("floorYThreshold").floatValue = cms.alturaFondoY - FloorBelowRampBottom;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"  SkaterVRController floorYThreshold={so.FindProperty("floorYThreshold").floatValue:F4}");
        }
    }

    static void SetSlider(Slider s, float value, string label)
    {
        if (s == null) return;
        s.minValue = 0f;
        s.maxValue = 100f;
        s.wholeNumbers = true;
        s.SetValueWithoutNotify(value);
        EditorUtility.SetDirty(s);
        log.AppendLine($"  slider {label}: 0-100, valor {value}");
    }

    // Busca con rayos hacia abajo la superficie más baja de la rampa sobre la que está el patinador.
    static float? FindRampBottom(GameObject skater, Collider own)
    {
        Physics.SyncTransforms();
        Vector3 start = skater.transform.position;
        if (!Physics.Raycast(start + Vector3.up * 0.01f, Vector3.down, out var first, 10f, ~0, QueryTriggerInteraction.Ignore))
            return null;

        Collider ramp = first.collider == own ? null : first.collider;
        if (ramp == null) return null;
        log.AppendLine($"  rampa detectada: '{AnimationUtility.CalculateTransformPath(ramp.transform, null)}'");

        float minY = float.MaxValue;
        Bounds b = ramp.bounds;
        for (float x = b.min.x; x <= b.max.x; x += 0.01f)
            for (float z = b.min.z; z <= b.max.z; z += 0.01f)
            {
                var ray = new Ray(new Vector3(x, b.max.y + 1f, z), Vector3.down);
                if (ramp.Raycast(ray, out var hit, b.size.y + 2f) && hit.point.y < minY)
                    minY = hit.point.y;
            }
        return minY < float.MaxValue ? minY : (float?)null;
    }

    // ---------- Quiz ----------

    static void SetupQuizzes()
    {
        var managers = Object.FindObjectsOfType<GameManager>(true)
            .Where(gm => gm.gameObject.activeInHierarchy && gm.Levels != null && gm.Levels.Length >= 3 && gm.Levels[0] != null)
            .ToList();

        foreach (var group in managers.GroupBy(gm => gm.Levels[0]))
        {
            if (!IsQuestionPanelSet(group.First())) continue;

            // El GameManager al que apuntan los botones (OnClick) es el que realmente se usa.
            var targeted = new HashSet<GameManager>();
            foreach (var panel in group.First().Levels.Where(l => l != null))
                foreach (var btn in panel.GetComponentsInChildren<Button>(true))
                    for (int i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
                        if (btn.onClick.GetPersistentTarget(i) is GameManager gm) targeted.Add(gm);

            var chosen = group.FirstOrDefault(targeted.Contains) ?? group.First();
            if (chosen.GetComponent<QuizFeedback>() == null)
                Undo.AddComponent<QuizFeedback>(chosen.gameObject);

            string path = AnimationUtility.CalculateTransformPath(chosen.transform, null);
            log.AppendLine($"Quiz: QuizFeedback en '{path}' ({chosen.Levels.Length - 2} preguntas, respuestas: {DescribeAnswers(chosen)})");
        }
    }

    static bool IsQuestionPanelSet(GameManager gm)
    {
        var parent = gm.transform.parent;
        return parent != null && parent.name.Contains("Preguntas");
    }

    static string DescribeAnswers(GameManager gm)
    {
        var parts = new List<string>();
        for (int q = 1; q < gm.Levels.Length - 1; q++)
        {
            var buttons = gm.Levels[q] != null ? gm.Levels[q].GetComponentsInChildren<Button>(true) : new Button[0];
            int idx = -1;
            for (int b = 0; b < buttons.Length && idx < 0; b++)
                for (int i = 0; i < buttons[b].onClick.GetPersistentEventCount(); i++)
                    if (buttons[b].onClick.GetPersistentMethodName(i) == nameof(GameManager.correctAnswer)) { idx = b; break; }
            parts.Add(idx >= 0 ? $"P{q}={(char)('A' + idx)}" : $"P{q}=?");
        }
        return string.Join(" ", parts);
    }
}
