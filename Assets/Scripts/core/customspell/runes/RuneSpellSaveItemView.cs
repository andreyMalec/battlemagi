using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RuneSpellSaveItemView : MonoBehaviour {
    [SerializeField] private TMP_Text spellNameText;
    [SerializeField] private TMP_Text updatedAtText;
    [SerializeField] private Button openButton;
    [SerializeField] private Button loadoutSelectButton;
    [SerializeField] private GameObject loadoutSelectedImage;
    [Tooltip("Есть только в списке редактора рун, в лобби заклинания не удаляют")]
    [SerializeField] private Button deleteButton;

    public void Bind(
        RuneSpellSaveInfo info,
        Action<string> onOpen,
        Action<string, bool> onLoadoutSelectChanged,
        Action<string> onDelete
    ) {
        spellNameText.text = info.DisplayName;
        updatedAtText.text = string.IsNullOrWhiteSpace(info.UpdatedAtUtc)
            ? info.LastWriteTimeUtc.ToLocalTime().ToString("dd MMMM yy HH:mm")
            : info.UpdatedAtUtc;
        loadoutSelectedImage.SetActive(info.IsSelectedForLoadout);

        openButton.onClick.RemoveAllListeners();
        if (onOpen == null) {
            openButton.interactable = false;
        } else {
            openButton.interactable = true;
            openButton.onClick.AddListener(() => onOpen(info.FileName));
        }

        loadoutSelectButton.onClick.RemoveAllListeners();
        if (onLoadoutSelectChanged != null)
            loadoutSelectButton.onClick.AddListener(() => onLoadoutSelectChanged(info.FileName, !info.IsSelectedForLoadout));

        if (deleteButton == null)
            return;

        deleteButton.onClick.RemoveAllListeners();
        deleteButton.gameObject.SetActive(onDelete != null);
        if (onDelete != null)
            deleteButton.onClick.AddListener(() => onDelete(info.FileName));
    }
}
