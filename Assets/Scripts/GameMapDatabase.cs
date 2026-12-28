using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class GameMapDatabase : MonoBehaviour {
    public static GameMapDatabase instance;
    [Tooltip("Карты выбираются по индексу, поэтому тестовые должны идти последними")]
    public GameMap[] gameMaps;

    public IEnumerable<GameMap> SelectableMaps =>
        gameMaps.Where(it => !it.isTest || GameConfig.Instance.showTestMaps);

    private void Awake() {
        if (instance == null) {
            instance = this;
            DontDestroyOnLoad(gameObject);
        } else {
            Destroy(gameObject);
        }
    }
}