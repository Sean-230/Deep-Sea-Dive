using System.Linq;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // An empty transform that marks a place. +Z of the transform is the direction faced there.
    public class WorldPoint : MonoBehaviour
    {
        public PointId id;
        public string zone;     // "", "near" or "far" (GDD 18)
        public string what;     // EnemySpawn: the creature id from the map JSON

        public static WorldPoint[] All(GameObject root, PointId id) =>
            root.GetComponentsInChildren<WorldPoint>(true).Where(p => p.id == id).OrderBy(p => p.name, System.StringComparer.Ordinal).ToArray();

        public static WorldPoint Find(GameObject root, PointId id) => All(root, id).FirstOrDefault();
    }
}
