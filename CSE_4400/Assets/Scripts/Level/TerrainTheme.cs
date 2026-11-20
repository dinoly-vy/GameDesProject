using UnityEngine;

// The painted sprites one forest uses for its terrain; ForestTerrain picks from it by shape and sides.
// Filled in by Tools > Art > Setup Forest Art.
[CreateAssetMenu(menuName = "Level/Terrain Theme")]
public class TerrainTheme : ScriptableObject
{
    // Seamless soil drawn under the edge frames
    public Sprite soil;
    // Material drawing that soil on world-space meshes (texture repeats every 4 units, aligned across blocks)
    public Material soilMaterial;
    // Material drawing the pack's road strip on ForestRoad meshes
    public Material roadMaterial;
    // Material drawing the grass top of a ForestRoad over the soil
    public Material groundCapMaterial;
    // Edge frames by side mask: Top = 1, Bottom = 2, Left = 4, Right = 8 (index 0 unused)
    public Sprite[] edges = new Sprite[16];
    // Frame of a 1-unit-wide column
    public Sprite pillar;
    // Thin floating platform, 1 unit tall
    public Sprite strip;

    // Edge frame for a block showing these sides
    public Sprite Edge(bool top, bool bottom, bool left, bool right)
    {
        int mask = (top ? 1 : 0) | (bottom ? 2 : 0) | (left ? 4 : 0) | (right ? 8 : 0);
        return mask > 0 && mask < edges.Length ? edges[mask] : null;
    }
}
