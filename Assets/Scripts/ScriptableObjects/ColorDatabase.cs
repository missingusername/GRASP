using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "New Color Database", menuName = "Scene Constructor/Color Database")]
public class ColorDatabase : ScriptableObject
{
    [System.Serializable]
    public struct ColorEntry
    {
        public string name;
        public Color color;
    }

    public List<ColorEntry> entries = new List<ColorEntry>();
}
