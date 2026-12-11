using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Quiz con retroalimentación (verde/rojo), calificación final y botón de reintentar.
/// Va en el mismo GameObject que un GameManager cuyos Levels son:
///   [0] panel de inicio, [1..n] preguntas, [último] panel final.
///
/// La respuesta correcta de cada pregunta se detecta sola: es el botón que en el
/// Inspector tiene en su OnClick una llamada a GameManager.correctAnswer().
/// Esas llamadas se apagan en tiempo de ejecución para que el avance lo controle este script.
/// </summary>
[RequireComponent(typeof(GameManager))]
public class QuizFeedback : MonoBehaviour
{
    [Header("Feedback")]
    public Color correctColor = new Color(0.18f, 0.75f, 0.28f, 1f);
    public Color incorrectColor = new Color(0.91f, 0.25f, 0.20f, 1f);
    public float feedbackDelay = 1.5f;

    [Header("Panel final")]
    [Tooltip("Texto donde se escribe la calificación. Si está vacío se busca en el panel final.")]
    public TextMeshProUGUI scoreText;
    public string restartLabel = "Reintentar Quiz";

    [Header("Respuestas (opcional)")]
    [Tooltip("Índice del botón correcto por pregunta. Si se deja vacío se detecta desde los OnClick.")]
    public int[] correctIndices;

    private GameManager gameManager;
    private GameObject[] levels;
    private int currentLevel;
    private int score;
    private bool isAnswering;
    private int totalQuestions;

    private class ButtonInfo
    {
        public Button button;
        public Image image;
        public Color originalColor;
        public ColorBlock originalColors;
    }

    private readonly Dictionary<int, List<ButtonInfo>> questionButtons = new Dictionary<int, List<ButtonInfo>>();

    void Awake()
    {
        gameManager = GetComponent<GameManager>();
        levels = gameManager.Levels;
        if (levels == null || levels.Length < 3)
        {
            Debug.LogWarning($"[QuizFeedback] {name}: se necesitan al menos 3 paneles (inicio, pregunta, fin).", this);
            enabled = false;
            return;
        }

        totalQuestions = levels.Length - 2;
        bool detect = correctIndices == null || correctIndices.Length != totalQuestions;
        if (detect) correctIndices = new int[totalQuestions];

        // Panel de inicio
        WireButton(FirstButton(levels[0]), StartQuiz);

        // Preguntas
        for (int q = 0; q < totalQuestions; q++)
        {
            GameObject panel = levels[q + 1];
            if (panel == null) continue;

            Button[] buttons = panel.GetComponentsInChildren<Button>(true);
            var list = new List<ButtonInfo>();
            for (int b = 0; b < buttons.Length; b++)
            {
                Button btn = buttons[b];
                if (detect && CallsCorrectAnswer(btn)) correctIndices[q] = b;

                Image img = btn.GetComponent<Image>();
                list.Add(new ButtonInfo
                {
                    button = btn,
                    image = img,
                    originalColor = img != null ? img.color : Color.white,
                    originalColors = btn.colors
                });

                int capturedQ = q, capturedB = b;
                WireButton(btn, () => OnOptionSelected(capturedQ, capturedB));
            }
            questionButtons[q] = list;
        }

        // Panel final
        GameObject endPanel = levels[levels.Length - 1];
        if (endPanel != null)
        {
            if (scoreText == null) scoreText = FindScoreText(endPanel);
            SetupRestartButton(endPanel);
        }
    }

    // Quita las llamadas del Inspector (GameManager.correctAnswer, etc.) y deja solo la nuestra.
    private static void WireButton(Button btn, UnityAction action)
    {
        if (btn == null) return;
        for (int i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
        {
            if (btn.onClick.GetPersistentTarget(i) is GameManager)
                btn.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
        }
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);
    }

    private static bool CallsCorrectAnswer(Button btn)
    {
        for (int i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
        {
            if (btn.onClick.GetPersistentMethodName(i) == nameof(GameManager.correctAnswer))
                return true;
        }
        return false;
    }

    private static Button FirstButton(GameObject panel) =>
        panel != null ? panel.GetComponentInChildren<Button>(true) : null;

    private static TextMeshProUGUI FindScoreText(GameObject endPanel)
    {
        TextMeshProUGUI best = null;
        foreach (var t in endPanel.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.GetComponentInParent<Button>() != null) continue; // no usar la etiqueta de un botón
            if (best == null || t.text.Length > best.text.Length) best = t;
        }
        return best;
    }

    private void SetupRestartButton(GameObject endPanel)
    {
        Button existing = FirstButton(endPanel);
        if (existing != null)
        {
            WireButton(existing, RestartQuiz);
            return;
        }

        Button startBtn = FirstButton(levels[0]);
        if (startBtn == null) return;

        GameObject clone = Instantiate(startBtn.gameObject, endPanel.transform);
        clone.name = "Restart Button";
        var rt = clone.GetComponent<RectTransform>();
        var endRt = endPanel.GetComponent<RectTransform>();
        if (rt != null && endRt != null)
        {
            // Abajo al centro del panel final
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, endRt.rect.height * 0.08f);
        }

        var tmp = clone.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp != null) tmp.text = restartLabel;
        var legacy = clone.GetComponentInChildren<Text>(true);
        if (legacy != null) legacy.text = restartLabel;

        Button btn = clone.GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(RestartQuiz);
        }
    }

    public void StartQuiz()
    {
        score = 0;
        isAnswering = false;
        ResetButtonVisuals();

        for (int i = 0; i < levels.Length; i++)
            if (levels[i] != null) levels[i].SetActive(i == 1);
        currentLevel = 1;
    }

    public void RestartQuiz()
    {
        StopAllCoroutines();
        StartQuiz();
    }

    private void OnOptionSelected(int q, int b)
    {
        if (isAnswering || !questionButtons.TryGetValue(q, out var buttons)) return;
        isAnswering = true;

        int correct = correctIndices[q];
        bool isCorrect = b == correct;
        if (isCorrect) score++;

        foreach (var info in buttons) info.button.interactable = false;

        if (b >= 0 && b < buttons.Count) Paint(buttons[b], isCorrect ? correctColor : incorrectColor);
        if (!isCorrect && correct >= 0 && correct < buttons.Count) Paint(buttons[correct], correctColor);

        StartCoroutine(NextAfterDelay());
    }

    private IEnumerator NextAfterDelay()
    {
        yield return new WaitForSeconds(feedbackDelay);

        if (levels[currentLevel] != null) levels[currentLevel].SetActive(false);
        currentLevel++;
        if (currentLevel < levels.Length && levels[currentLevel] != null)
        {
            levels[currentLevel].SetActive(true);
            if (currentLevel == levels.Length - 1)
            {
                ShowScore();
                OpenDoor(true);
            }
        }
        isAnswering = false;
    }

    private static void Paint(ButtonInfo info, Color c)
    {
        if (info.image != null) info.image.color = c;
        ColorBlock cb = info.button.colors;
        cb.normalColor = c;
        cb.disabledColor = c;
        info.button.colors = cb;
    }

    private void ResetButtonVisuals()
    {
        foreach (var list in questionButtons.Values)
            foreach (var info in list)
            {
                info.button.interactable = true;
                info.button.colors = info.originalColors;
                if (info.image != null) info.image.color = info.originalColor;
            }
    }

    private void ShowScore()
    {
        if (scoreText == null) return;

        int pct = Mathf.RoundToInt(100f * score / totalQuestions);
        string msg;
        if (score == totalQuestions)
            msg = "<color=#2ecc71>¡Puntaje perfecto! Dominas los conceptos de energía cinética y conservación.</color>";
        else if (score * 3 >= totalQuestions * 2)
            msg = "<color=#f39c12>¡Muy buen trabajo! Comprendes la relación entre masa, velocidad y energía.</color>";
        else
            msg = "<color=#e74c3c>Repasa cómo la masa y la fricción afectan la energía cinética en la rampa.</color>";

        scoreText.text = $"¡Felicidades!\nFinalizaste el Quiz\n\n<b>Calificación: {score} / {totalQuestions} ({pct}%)</b>\n<size=75%>{msg}</size>";
    }

    // La puerta (GameManager.Door) se abre al terminar el quiz y se queda abierta.
    private void OpenDoor(bool open)
    {
        if (gameManager.Door == null) return;
        Vector3 e = gameManager.Door.transform.eulerAngles;
        gameManager.Door.transform.eulerAngles = new Vector3(e.x, open ? gameManager.DoorOpenAngleY : 0f, e.z);
    }
}
