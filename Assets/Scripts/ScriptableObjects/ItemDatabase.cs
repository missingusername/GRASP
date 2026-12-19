using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "New Item Database", menuName = "Scene Constructor/Item Database")]
public class ItemDatabase : ScriptableObject
{
    [System.Serializable]
    public class ItemEntry
    {
        [Tooltip("The name displayed in the UI")]
        public string displayName;
        
        [Tooltip("The prefab to spawn")]
        public GameObject prefab;
        
        [Tooltip("The icon displayed in the UI")]
        public Sprite icon;
    }

    public List<ItemEntry> items = new List<ItemEntry>();
}
