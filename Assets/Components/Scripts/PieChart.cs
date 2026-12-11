using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PieChart : MonoBehaviour
{
    public Image[] imagesPieChart;
    public float[] values;

    void Start()
    {
        if (values != null && values.Length > 0)
        {
            SetValues(values);
        }
    }

    /// <summary>
    /// Overload sin GC Alloc para actualizar las 3 energias directamente.
    /// </summary>
    public void SetEnergies(float kinetic, float potential, float thermal)
    {
        float total = kinetic + potential + thermal;
        if (imagesPieChart == null || imagesPieChart.Length < 3) return;

        if (total <= 0.0001f)
        {
            for (int i = 0; i < imagesPieChart.Length; i++)
            {
                imagesPieChart[i].fillAmount = 0f;
            }
            return;
        }

        float fill1 = kinetic / total;
        float fill2 = fill1 + (potential / total);
        float fill3 = 1.0f; // fill2 + (thermal / total) ~= 1.0f

        imagesPieChart[0].fillAmount = fill1;
        imagesPieChart[1].fillAmount = fill2;
        imagesPieChart[2].fillAmount = fill3;
    }

    public void SetValues(float[] valuesToSet)
    {
        if (valuesToSet == null || imagesPieChart == null) return;

        float totalAmount = 0f;
        for (int i = 0; i < valuesToSet.Length; i++)
        {
            totalAmount += valuesToSet[i];
        }

        if (totalAmount <= 0.0001f)
        {
            for (int i = 0; i < imagesPieChart.Length; i++)
            {
                imagesPieChart[i].fillAmount = 0f;
            }
            return;
        }

        float accumulated = 0f;
        for (int i = 0; i < imagesPieChart.Length && i < valuesToSet.Length; i++)
        {
            accumulated += valuesToSet[i] / totalAmount;
            imagesPieChart[i].fillAmount = accumulated;
        }
    }
}
