using UnityEditor;
using UnityEngine;

[CreateAssetMenu(fileName = "New Map", menuName = "Game/Map")]
public class GameMap : ScriptableObject {
    public string mapName;
    public bool activeCTF = true;
    public string sceneName;

    [Tooltip("Тестовая карта: матч не заканчивается по счету, достижения и аналитика отключены")]
    public bool isTest;

#if UNITY_EDITOR
    [SerializeField] SceneAsset sceneAsset;
    private void OnValidate() {
        if (sceneAsset)
            sceneName = sceneAsset.name;
    }
#endif
}