using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/** Вопрос поверх экрана рун. Последний вариант - отмена, он же срабатывает по Esc */
public class RuneConfirmDialog : MonoBehaviour {
    [Serializable]
    private class Option {
        public Button button;
        public TMP_Text label;
    }

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text body;
    [SerializeField] private List<Option> options = new List<Option>();

    public bool IsOpen => gameObject.activeSelf;

    public void Show(string titleText, string bodyText, params (string label, Action action)[] choices) {
        title.text = titleText;
        body.text = bodyText;
        for (var i = 0; i < options.Count; i++) {
            var option = options[i];
            option.button.gameObject.SetActive(i < choices.Length);
            option.button.onClick.RemoveAllListeners();
            if (i >= choices.Length)
                continue;

            var choice = choices[i];
            option.label.text = choice.label;
            option.button.onClick.AddListener(() => {
                // Закрываем первым: действие может открыть следующий вопрос
                Close();
                choice.action?.Invoke();
            });
        }

        gameObject.SetActive(true);
    }

    public void Close() {
        gameObject.SetActive(false);
    }
}
