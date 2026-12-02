using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The Tutorial's own pieces: the container that teaches the bag and the first day's sale, and when the Tutorial may trade.
    public partial class GameDirector
    {
        public LootBox TutorialBox { get; private set; }

        // Rowan's sale rules also hold in the Tutorial once the diver is back on the island from Head Back (T13).
        bool CanTrade => CurrentMode == Mode.Rowan || CurrentMode == Mode.Tutorial && tutorial.Current >= TutorialSystem.Step.T13;

        // One container on day one, by the first enemy, so the diver meets it on the way out.
        void MakeTutorialBox()
        {
            var center = SafeCenter;
            var enemy = Point(PointId.EnemySpawn);
            var direction = enemy ? Vector3.ProjectOnPlane(enemy.position - center, Vector3.up).normalized : Vector3.forward;
            var at = center + Quaternion.Euler(0, 90, 0) * direction * 9;
            at.y = Ground(at + Vector3.up * 2, World.seabedY);
            var box = Instantiate(data.lootModels[1], at, Quaternion.identity, World.transform).AddComponent<LootBox>();
            box.Init(UIStrings.Containers[1], 0, false);
            box.contents.Add(data.Item("junk_botol_plastik"));
            box.contents.Add(data.Item("junk_kaleng"));
            containers.Add(box);
            TutorialBox = box;
        }
    }
}
