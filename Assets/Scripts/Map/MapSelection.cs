using UnityEngine;

public class MapSelection : MonoBehaviour {
    public static MapSelection Instance;

    public MapRegistry mapRegistry;
    private int _selectedIndex = 0;

    public int SelectedIndex => _selectedIndex;
    public MapDefinition SelectedMap => GetMap(_selectedIndex);
    public int MapCount => mapRegistry != null && mapRegistry.maps != null
        ? mapRegistry.maps.Length : 0;

    void Awake() {
        if (Instance == null) {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else Destroy(gameObject);
    }

    public MapDefinition GetMap(int index) {
        if (mapRegistry == null || mapRegistry.maps == null) return null;
        if (index < 0 || index >= mapRegistry.maps.Length) return null;
        return mapRegistry.maps[index];
    }

    public void SelectMap(int index) {
        if (GetMap(index) == null) return;
        _selectedIndex = index;
        Debug.Log($"[AlbaMod] Map selected: {mapRegistry.maps[index].mapName}");
    }

    public void SelectRandom() {
        if (MapCount == 0) return;
        SelectMap(Random.Range(0, MapCount));
    }
}
