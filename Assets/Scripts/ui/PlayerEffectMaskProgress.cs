using UnityEngine;
using UnityEngine.UI;

public class PlayerEffectMaskProgress : MonoBehaviour {
    [SerializeField] private Image colorMask;

    public void SetColor(Color color) {
        colorMask.color = color;
    }

    public void SetProgress(float progress01) {
        colorMask.fillAmount = Mathf.Clamp01(progress01);
    }
}

