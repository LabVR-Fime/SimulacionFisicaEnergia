using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SliderValueDisplay : MonoBehaviour
{
    [SerializeField] private Slider _slider;
    [SerializeField] private TextMeshProUGUI _sliderText;

    void Start()
    {
        if (_slider != null && _sliderText != null)
        {
            _sliderText.text = _slider.value.ToString("0.00");
            _slider.onValueChanged.AddListener((v) => {
                _sliderText.text = v.ToString("0.00");
            });
        }
    }
}
