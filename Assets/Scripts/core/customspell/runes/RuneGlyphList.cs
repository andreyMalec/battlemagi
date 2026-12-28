using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CreateAssetMenu(fileName = "RuneGlyphList", menuName = "Glyphs/List", order = -1)]
public class RuneGlyphList : ScriptableObject {
    public int boardRadius = 5;
    public List<RuneGlyphDefinition> items = new List<RuneGlyphDefinition>();

#if UNITY_EDITOR
    private void OnValidate() {
        SyncWithFolder();
        // При перезагрузке скриптов часть рун может быть еще не загружена, поэтому сверяем список еще раз
        EditorApplication.delayCall -= SyncWithFolder;
        EditorApplication.delayCall += SyncWithFolder;
    }

    private void SyncWithFolder() {
        // Отложенный вызов может прийти после выгрузки ассета
        if (this == null)
            return;

        var listAssetPath = AssetDatabase.GetAssetPath(this);
        if (string.IsNullOrEmpty(listAssetPath))
            return;

        var folderPath = System.IO.Path.GetDirectoryName(listAssetPath);
        var folderItems = AssetDatabase.FindAssets("t:RuneGlyphDefinition", new[] { folderPath })
            .Select(guid => AssetDatabase.LoadAssetAtPath<RuneGlyphDefinition>(AssetDatabase.GUIDToAssetPath(guid)));

        var synced = items.Concat(folderItems)
            .Where(item => item != null && item.enabled)
            .Distinct()
            .ToList();
        if (!synced.SequenceEqual(items))
            items = synced;
    }
#endif
}