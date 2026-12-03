using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;

// The landmarks, plants and animals of the four dive maps: they are there, they block no spawn point, and the dives stay fast.
// Headless: -executeMethod GameVerify.RunLife -gameOut <folder>
public static partial class GameVerify
{
    public static void RunLife()
    {
        SessionState.SetBool(Flag + ".life", true);
        Run();
    }

    static IEnumerator LifeChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        for (int i = 0; i < 4; i++)
        {
            Note(UIStrings.Maps[i]);
            foreach (var c in ui.View<MapView>().cards) c.unlocked = true;
            ui.SetDay(1, 1);
            yield return Sail(i);
            foreach (var e in game.Enemies) if (e) e.enabled = false;
            var life = game.World.transform.Find("Life");
            var marks = life.Cast<Transform>().Where(t => t.name.StartsWith("Landmark_")).ToList();
            Check(marks.Count >= 2, "landmarks: " + string.Join(", ", marks.Select(m => m.name.Substring(9))));
            Check(life.GetComponentsInChildren<FishSchool>().Length >= 2 && life.GetComponentsInChildren<Drifter>().Length >= 3, "schools and animals");
            var solid = life.GetComponentsInChildren<MeshCollider>();
            var blocked = WorldPoint.All(game.World.gameObject, PointId.JunkSpawn).Concat(WorldPoint.All(game.World.gameObject, PointId.TankSpawn))
                .Concat(WorldPoint.All(game.World.gameObject, PointId.EnemySpawn)).Where(p => Physics.OverlapSphere(p.transform.position, 1.2f).Any(solid.Contains)).Select(p => p.name).ToList();
            Check(blocked.Count == 0, "no landmark stands on a spawn point " + string.Join(", ", blocked));
            int tris = life.GetComponentsInChildren<MeshFilter>().Sum(f => (int)f.sharedMesh.GetIndexCount(0) / 3);
            Check(tris < 400000, $"triangles of the new life: {tris}");
            ui.Hud.gameObject.SetActive(false);
            int n = 0;
            foreach (var m in marks.Take(3))
            {
                var r = m.GetComponent<Renderer>();
                var at = r ? r.bounds.center : m.position + Vector3.up * 1.5f;
                float far = r ? Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) + 7 : 11;
                foreach (var turn in new[] { 20f, 200f })
                    yield return Under($"life{i + 1}_{m.name.Substring(9).Replace(' ', '_')}_{n++ % 2}", at + Quaternion.Euler(0, turn, 0) * Vector3.forward * far + Vector3.up * 2.5f, at);
            }
            yield return Under($"life{i + 1}_dive", new Vector3(6, -4, 2), new Vector3(18, -10, 9));
            yield return Under($"life{i + 1}_wide", new Vector3(-8, game.World.seabedY * 0.55f, -10), new Vector3(16, game.World.seabedY + 2, 10));
            yield return Under($"life{i + 1}_low", i == 3 ? new Vector3(18, -44, 22) : new Vector3(0, game.World.seabedY + 3.5f, 0), new Vector3(-14, game.World.seabedY + 2.5f, 12));
            var giant = life.Find("Giant");
            if (giant) yield return Under("life4_giant", giant.position + giant.right * 17 + giant.forward * 14 + Vector3.up * 1, giant.position + giant.forward * 8);
            float start = Time.realtimeSinceStartup;
            for (int f = 0; f < 60; f++) yield return null;
            Note($"60 frames took {(Time.realtimeSinceStartup - start) / 60 * 1000:0.0} ms each");
            ui.Hud.gameObject.SetActive(true);
            ui.Do(UIAction.HeadBack);
            yield return AnswerHeadBack();
            yield return Wait(5);
            ui.Do(UIAction.SummaryContinue);
            yield return Wait(5);
        }
        yield return Pause("Quit to Menu");
        yield return Menu("after the maps");
    }
}
