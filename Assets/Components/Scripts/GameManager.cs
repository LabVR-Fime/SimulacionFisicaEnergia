using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameManager : MonoBehaviour
{
    [Header("Quiz Panels (Inicio -> Preguntas -> Fin)")]
    public GameObject[] Levels;

    [Header("Feedback Settings")]
    public Color correctColor = new Color(0.18f, 0.75f, 0.28f, 1f); // Verde esmeralda (#2ecc71)
    public Color incorrectColor = new Color(0.91f, 0.25f, 0.20f, 1f); // Rojo carmesí (#e74c3c)
    public float feedbackDelay = 1.5f;

    [Header("Final Score Display")]
    public TextMeshProUGUI scoreText;

    private int currentLevel = 0;
    private int score = 0;
    private const int TOTAL_QUESTIONS = 3;
    private bool isAnswering = false;

    // Índice de la respuesta correcta para cada nivel de pregunta:
    // Nivel 1 (Pregunta 1): Botón A (índice 0)
    // Nivel 2 (Pregunta 2): Botón C (índice 2)
    // Nivel 3 (Pregunta 3): Botón A (índice 0)
    private readonly int[] correctIndices = new int[] { 0, 2, 0 };

    // Estructura para respaldar los colores originales de cada botón
    private class QuestionButtonInfo
    {
        public Button button;
        public Image buttonImage;
        public Color originalColor;
        public ColorBlock originalColorBlock;
    }

    private Dictionary<int, List<QuestionButtonInfo>> questionButtonsMap = new Dictionary<int, List<QuestionButtonInfo>>();

    void Start()
    {
        InitializeQuizPanels();
    }

    private void InitializeQuizPanels()
    {
        questionButtonsMap.Clear();

        if (Levels == null || Levels.Length == 0) return;

        // 1. Configurar botón de inicio en Level 0 si existe
        if (Levels.Length > 0 && Levels[0] != null)
        {
            Button startBtn = Levels[0].GetComponentInChildren<Button>(true);
            if (startBtn != null)
            {
                startBtn.onClick.RemoveAllListeners();
                startBtn.onClick.AddListener(StartQuiz);
            }
        }

        // 2. Configurar botones de cada pregunta (Levels 1 a TOTAL_QUESTIONS)
        for (int q = 0; q < TOTAL_QUESTIONS; q++)
        {
            int levelIndex = q + 1;
            if (levelIndex >= Levels.Length || Levels[levelIndex] == null) continue;

            Button[] buttons = Levels[levelIndex].GetComponentsInChildren<Button>(true);
            List<QuestionButtonInfo> buttonList = new List<QuestionButtonInfo>();

            for (int b = 0; b < buttons.Length; b++)
            {
                Button btn = buttons[b];
                Image img = btn.GetComponent<Image>();
                Color originalCol = img != null ? img.color : Color.white;

                buttonList.Add(new QuestionButtonInfo
                {
                    button = btn,
                    buttonImage = img,
                    originalColor = originalCol,
                    originalColorBlock = btn.colors
                });

                int capturedQ = q;
                int capturedB = b;

                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => OnOptionSelected(capturedQ, capturedB));
            }

            questionButtonsMap[q] = buttonList;
        }

        // 3. Autodetectar scoreText y configurar botón de reinicio en el último panel
        if (Levels.Length > 0 && Levels[Levels.Length - 1] != null)
        {
            GameObject endPanel = Levels[Levels.Length - 1];

            if (scoreText == null)
            {
                TextMeshProUGUI[] texts = endPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in texts)
                {
                    if (t.name.ToLower().Contains("question") || t.name.ToLower().Contains("score") || t.name.ToLower().Contains("text"))
                    {
                        scoreText = t;
                        break;
                    }
                }
            }

            SetupRestartButton(endPanel);
        }
    }

    private void SetupRestartButton(GameObject endPanel)
    {
        Button existingBtn = endPanel.GetComponentInChildren<Button>(true);
        if (existingBtn != null)
        {
            existingBtn.onClick.RemoveAllListeners();
            existingBtn.onClick.AddListener(RestartQuiz);
            return;
        }

        // Si no existe, clonar el botón del panel de inicio para heredar estilo VR perfecto
        if (Levels.Length > 0 && Levels[0] != null)
        {
            Button startBtn = Levels[0].GetComponentInChildren<Button>(true);
            if (startBtn != null)
            {
                GameObject restartBtnObj = Instantiate(startBtn.gameObject, endPanel.transform);
                restartBtnObj.name = "Restart Button";
                RectTransform rt = restartBtnObj.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchoredPosition = new Vector2(-0.26f, -16.6f);
                }

                TextMeshProUGUI tmp = restartBtnObj.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null) tmp.text = "Reintentar Quiz";

                Text legacyText = restartBtnObj.GetComponentInChildren<Text>(true);
                if (legacyText != null) legacyText.text = "Reintentar Quiz";

                Button btn = restartBtnObj.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(RestartQuiz);
                }
            }
        }
    }

    public void StartQuiz()
    {
        score = 0;
        currentLevel = 0;
        isAnswering = false;

        ResetAllButtonVisuals();

        // Asegurar que solo el panel 1 quede activo al comenzar
        if (Levels != null && Levels.Length > 1)
        {
            if (Levels[0] != null) Levels[0].SetActive(false);
            currentLevel = 1;
            if (Levels[1] != null) Levels[1].SetActive(true);
        }
    }

    private void OnOptionSelected(int questionIndex, int buttonIndex)
    {
        if (isAnswering) return;
        isAnswering = true;

        if (!questionButtonsMap.ContainsKey(questionIndex))
        {
            isAnswering = false;
            return;
        }

        List<QuestionButtonInfo> buttons = questionButtonsMap[questionIndex];
        int correctIndex = correctIndices[questionIndex];
        bool isCorrect = (buttonIndex == correctIndex);

        if (isCorrect)
        {
            score++;
        }

        // Desactivar interacción temporal para evitar spam
        foreach (var info in buttons)
        {
            info.button.interactable = false;
        }

        // Aplicar colores de feedback
        if (isCorrect)
        {
            // Seleccionó la correcta -> pintar verde
            SetButtonVisualColor(buttons[buttonIndex], correctColor);
        }
        else
        {
            // Seleccionó la incorrecta -> pintar rojo la elegida y verde la correcta
            if (buttonIndex >= 0 && buttonIndex < buttons.Count)
            {
                SetButtonVisualColor(buttons[buttonIndex], incorrectColor);
            }

            if (correctIndex >= 0 && correctIndex < buttons.Count)
            {
                SetButtonVisualColor(buttons[correctIndex], correctColor);
            }
        }

        StartCoroutine(TransitionRoutine(questionIndex));
    }

    private void SetButtonVisualColor(QuestionButtonInfo info, Color targetColor)
    {
        if (info.buttonImage != null)
        {
            info.buttonImage.color = targetColor;
        }

        ColorBlock cb = info.button.colors;
        cb.disabledColor = targetColor;
        cb.normalColor = targetColor;
        info.button.colors = cb;
    }

    private IEnumerator TransitionRoutine(int questionIndex)
    {
        yield return new WaitForSeconds(feedbackDelay);

        // Ocultar pregunta actual
        if (currentLevel < Levels.Length && Levels[currentLevel] != null)
        {
            Levels[currentLevel].SetActive(false);
        }

        currentLevel++;

        // Mostrar siguiente pregunta o panel final
        if (currentLevel < Levels.Length && Levels[currentLevel] != null)
        {
            Levels[currentLevel].SetActive(true);

            // Si llegamos al panel final, actualizar el puntaje
            if (currentLevel == Levels.Length - 1)
            {
                DisplayFinalScore();
            }
        }

        isAnswering = false;
    }

    private void DisplayFinalScore()
    {
        if (scoreText == null) return;

        int percentage = Mathf.RoundToInt(((float)score / TOTAL_QUESTIONS) * 100f);
        string feedbackMsg;

        if (score == TOTAL_QUESTIONS)
        {
            feedbackMsg = "<color=#2ecc71>¡Puntaje perfecto! Dominás los conceptos de energía cinética y conservación.</color>";
        }
        else if (score >= 2)
        {
            feedbackMsg = "<color=#f39c12>¡Muy buen trabajo! Comprendés la relación entre masa, velocidad y energía.</color>";
        }
        else
        {
            feedbackMsg = "<color=#e74c3c>Repasá cómo la masa y la fricción afectan la energía cinética en la rampa.</color>";
        }

        scoreText.text = $"¡Felicidades!\nFinalizaste el Quiz\n\n<b>Calificación: {score} / {TOTAL_QUESTIONS} ({percentage}%)</b>\n<size=75%>{feedbackMsg}</size>";
    }

    private void ResetAllButtonVisuals()
    {
        foreach (var kvp in questionButtonsMap)
        {
            foreach (var info in kvp.Value)
            {
                if (info.button != null)
                {
                    info.button.interactable = true;
                    info.button.colors = info.originalColorBlock;
                }
                if (info.buttonImage != null)
                {
                    info.buttonImage.color = info.originalColor;
                }
            }
        }
    }

    public void RestartQuiz()
    {
        if (Levels != null && currentLevel < Levels.Length && Levels[currentLevel] != null)
        {
            Levels[currentLevel].SetActive(false);
        }

        StartQuiz();
    }

    /// <summary>
    /// Compatibilidad hacia atrás con eventos OnClick existentes en la escena
    /// </summary>
    public void correctAnswer()
    {
        if (currentLevel == 0)
        {
            StartQuiz();
        }
    }
}
