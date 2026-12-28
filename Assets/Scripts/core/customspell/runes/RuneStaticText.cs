using TMPro;
using UnityEngine;

/** Постоянная надпись экрана рун из таблицы Runes */
[RequireComponent(typeof(TMP_Text))]
public class RuneStaticText : MonoBehaviour, LanguageAware {
    [SerializeField] private string key;

    private void Start() {
        Refresh();
    }

    public void OnLanguageChanged(Language language) {
        Refresh();
    }

    private void Refresh() {
        GetComponent<TMP_Text>().text = R.Rune(key);
    }
}
