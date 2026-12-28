using TMPro;
using UnityEngine;

public class PlayerEffectPopupView : MonoBehaviour {
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField] private PlayerEffectMaskProgress maskProgress;

    public RectTransform RectTransform => (RectTransform)transform;

    public void Set(string effectName, string effectDescription, Color color) {
        title.text = effectName;
        title.color = color;
        description.text = effectDescription;
        maskProgress.SetColor(color);
    }

    public void SetProgress(float progress01) {
        maskProgress.SetProgress(progress01);
    }
}

