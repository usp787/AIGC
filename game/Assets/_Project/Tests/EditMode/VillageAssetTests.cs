using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AIGC.Tests
{
    /// <summary>
    /// The village street as saved: the painted layers keep their full size, both rooms name each other's entries, nobody
    /// arrives inside an exit, and the village art stays out of the other rooms.
    /// </summary>
    public class VillageAssetTests
    {
        const string Root = "Assets/_Project/Village/";
        const string Scenes = "Assets/_Project/Scenes/";
        const string Village = "VillageStreet", Forest = "ForestHeroine";

        // Pixels per layer. Their places in VillageStreet.cs and in build_village_backdrop.py count on these sizes.
        static readonly (string File, int Width, int Height)[] Layers =
        {
            ("StreetFront.png", 8956, 1168), ("StreetFields.png", 4540, 332), ("StreetHills.png", 5588, 272),
            ("StreetSky.png", 5400, 820), ("Forge.png", 960, 792), ("ForgeSmoke.png", 400, 372),
        };

        [Test]
        public void LayersAndCobblesImportAtFullSize()
        {
            foreach (var (file, width, height) in Layers)
            {
                var layer = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + file);
                Assert.IsNotNull(layer, $"{file} is missing. Run tools/pipeline/build_village_backdrop.py");
                Assert.AreEqual(new Vector2Int(width, height), new Vector2Int(layer.width, layer.height), file);
                Assert.AreEqual(TextureWrapMode.Clamp, layer.wrapMode, file);
                Assert.Greater(layer.mipmapCount, 1, file);
                Assert.AreEqual(file != "StreetSky.png", ((TextureImporter)AssetImporter.GetAtPath(Root + file)).DoesSourceTextureHaveAlpha(), file);
            }

            var cobbles = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "StreetCobbles.png");
            Assert.AreEqual(1024, cobbles.width);
            Assert.AreEqual(TextureWrapMode.Repeat, cobbles.wrapMode);
        }

        [Test]
        public void ExitsLeadToEntriesThatExistAndNobodyArrivesInsideAnExit()
        {
            WithScenes((village, forest) =>
            {
                foreach (var (from, to, name) in new[] { (village, forest, Forest), (forest, village, Village) })
                {
                    var exit = All<RoomExit>(from).Single();
                    Assert.AreEqual(name, exit.Destination);
                    Assert.IsTrue(exit.GetComponent<Collider2D>().isTrigger);
                    var entry = All<RoomEntry>(to).Single(e => e.Id == exit.EntryId);
                    var back = All<RoomExit>(to).Single();
                    var box = back.GetComponent<BoxCollider2D>();
                    float gap = Mathf.Abs(entry.transform.position.x - box.transform.position.x) - box.size.x / 2f;
                    Assert.Greater(gap, 1.5f, $"Arriving in {name} next to its exit");
                    Assert.Greater((entry.transform.position.x - back.transform.position.x) * entry.Facing, 0f,
                        "The player arrives with the exit behind them");
                }
            });
        }

        [Test]
        public void SavedScenesHaveNoMissingScriptsAndThePlayerIsTheHeroine()
        {
            WithScenes((village, forest) =>
            {
                foreach (var scene in new[] { village, forest })
                {
                    foreach (var t in All<Transform>(scene))
                        Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), $"{scene.name}: {t.name}");
                }
                var room = All<CombatRoom>(village).Single();
                Assert.IsNotNull(room.Player);
                Assert.AreEqual("Assets/_Project/Forest/Heroine/Heroine.prefab",
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(room.Player.gameObject));
                Assert.IsNotNull(room.Player.GetComponent<PlayerMotor>().Spawn);
            });
        }

        [Test]
        public void VillageArtStaysInTheVillage()
        {
            var village = AssetDatabase.GetDependencies(Scenes + Village + ".unity");
            foreach (string path in Layers.Select(l => l.File).Append("StreetCobbles.png").Append("VillageVolume.asset"))
                CollectionAssert.Contains(village, Root + path);
            foreach (string other in new[] { Forest, "ForestAstra", "ForestEncounter", "CombatRoom", "FirstRoom" })
                Assert.IsFalse(AssetDatabase.GetDependencies($"{Scenes}{other}.unity").Any(a => a.StartsWith(Root)), other);
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        // Opens both rooms beside whatever is open and closes them again, unless they were already open.
        static void WithScenes(Action<Scene, Scene> check)
        {
            var paths = new[] { Scenes + Village + ".unity", Scenes + Forest + ".unity" };
            var opened = paths.Where(p => !SceneManager.GetSceneByPath(p).isLoaded).ToArray();
            foreach (string path in opened)
                EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                check(SceneManager.GetSceneByPath(paths[0]), SceneManager.GetSceneByPath(paths[1]));
            }
            finally
            {
                foreach (string path in opened)
                    EditorSceneManager.CloseScene(SceneManager.GetSceneByPath(path), true);
            }
        }
    }
}
