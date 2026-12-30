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
            ("ForgeFire.png", 128, 112), ("TavernDoor.png", 260, 422), ("ChurchDoor.png", 124, 482),
        };

        // The sky is solid, the fire is added as light, and a door cuts its own outline.
        static readonly string[] Opaque = { "StreetSky.png", "ForgeFire.png", "TavernDoor.png", "ChurchDoor.png" };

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
                Assert.AreEqual(!Opaque.Contains(file), ((TextureImporter)AssetImporter.GetAtPath(Root + file)).DoesSourceTextureHaveAlpha(), file);
            }

            var cobbles = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "StreetCobbles.png");
            Assert.AreEqual(1024, cobbles.width);
            Assert.AreEqual(TextureWrapMode.Repeat, cobbles.wrapMode);
        }

        [Test]
        public void StreetIsWornInBothLightsAndTheWearSpansWhatTheCameraSees()
        {
            var earth = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "StreetEarth.png");
            var wear = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "StreetWear.png");
            Assert.IsNotNull(earth, "Run tools/pipeline/build_village_wear.py");
            Assert.IsNotNull(wear, "Run tools/pipeline/build_village_wear.py");
            Assert.AreEqual(TextureWrapMode.Repeat, earth.wrapMode);
            Assert.AreEqual(new Vector2Int(8192, 512), new Vector2Int(wear.width, wear.height));
            Assert.AreEqual(TextureWrapMode.Clamp, wear.wrapMode);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "StreetWear.png");
            Assert.IsFalse(importer.sRGBTexture, "The wear map holds amounts, not colours");
            Assert.IsTrue(importer.DoesSourceTextureHaveAlpha(), "Cracks and stains are in alpha");

            foreach (string path in new[] { "Generated/Street.mat", "Stage/Generated/Cobbled street.mat" })
            {
                var street = AssetDatabase.LoadAssetAtPath<Material>(Root + path);
                Assert.AreEqual("AIGC/Village Street", street.shader.name, path);
                Assert.AreEqual(wear, street.GetTexture("_WearMap"), path);
                Assert.AreEqual(earth, street.GetTexture("_EarthMap"), path);
                Assert.IsNotNull(street.GetTexture("_ReliefMap"), $"{path} needs the height of the stones");
                Assert.Greater(street.GetFloat("_Wear"), 0f, path);
            }

            WithScenes((village, _) =>
            {
                var street = All<MeshRenderer>(village).Single(r => r.name == "Cobbled street");
                Assert.AreEqual("Street", street.sharedMaterial.name);
                Assert.AreEqual(Vector3.zero, street.transform.position, "The wear map lies in world units");
                // The map ends at the kerb. The camera sees 2 units past both ends of the lane and down to about z -5.4.
                var lane = All<BoxCollider2D>(village).Single(c => c.name == "Camera bounds").bounds;
                var area = street.sharedMaterial.GetVector("_WearArea");
                Assert.Less(area.x, lane.min.x - 2f);
                Assert.Greater(area.x + area.z, lane.max.x + 2f);
                Assert.Less(area.y, -5.5f);
                Assert.AreEqual(street.bounds.max.z, area.y + area.w, 0.001f);
            });
        }

        [Test]
        public void PeopleAreShownLargerButHardlyTallerThanTheTavernDoor()
        {
            WithScenes((village, forest) =>
            {
                PlayerMotor here = All<PlayerMotor>(village).Single(), there = All<PlayerMotor>(forest).Single();
                float size = here.Visual.localScale.y;
                Assert.Greater(size, 1.1f, "The houses tower over her at her own size");
                Assert.AreEqual(Vector3.one, there.Visual.localScale, "Only the village enlarges her");
                Assert.AreEqual(Vector3.one, here.transform.localScale, "Her body keeps its size");
                Assert.AreEqual(there.GetComponent<CapsuleCollider2D>().size, here.GetComponent<CapsuleCollider2D>().size);
                // The models hang half a body below the visual.
                float half = -here.GetComponentInChildren<HunterPoser>(true).Model.localPosition.y;
                Assert.AreEqual(-half, here.Visual.localPosition.y - half * size, 0.001f, "Her feet stay on the street");
                foreach (var villager in All<Bystander>(village))
                {
                    Assert.AreEqual(size, villager.transform.localScale.y, 0.001f, villager.name);
                    Assert.AreEqual(0f, villager.transform.position.y, 0.001f, villager.name);
                }
                // She is 1.7 m tall and never stands in the doorway. Much taller than the door would look wrong in front of it.
                var door = All<SwingDoor>(village).OrderBy(d => d.Arch.First().x).First();
                Assert.Less(1.7f * size, door.Arch.Max(p => p.y) * 1.05f, "She outgrows the door");
            });
        }

        [Test]
        public void ExitsLeadToEntriesThatExistAndNobodyArrivesInsideAnExit()
        {
            WithScenes((village, forest) =>
            {
                foreach (var (from, to, name) in new[] { (village, forest, Forest), (forest, village, Village) })
                {
                    // The forest road also leads on to the fallen trees.
                    var exit = All<RoomExit>(from).Single(e => e.Destination == name);
                    Assert.IsTrue(exit.GetComponent<Collider2D>().isTrigger);
                    Assert.AreEqual(from.name == Forest, exit.Automatic, "Only the gate asks for the key");
                    var entry = All<RoomEntry>(to).Single(e => e.Id == exit.EntryId);
                    var back = All<RoomExit>(to).Single(e => e.Destination == from.name);
                    var box = back.GetComponent<BoxCollider2D>();
                    float gap = Mathf.Abs(entry.transform.position.x - box.transform.position.x) - box.size.x / 2f;
                    // More than half a body, so no label greets the player.
                    Assert.Greater(gap, 0.8f, $"Arriving in {name} next to its exit");
                    Assert.Greater((entry.transform.position.x - back.transform.position.x) * entry.Facing, 0f,
                        "The player arrives with the exit behind them");
                }
            });
        }

        [Test]
        public void ClosedLeavesFillTheirDoorwayAndOpenOnesStayInsideIt()
        {
            WithScenes((village, _) =>
            {
                var doors = All<SwingDoor>(village);
                Assert.AreEqual(2, doors.Length);
                foreach (var door in doors)
                {
                    float left = door.Arch.First().x, right = door.Arch.Last().x, top = door.Arch.Max(p => p.y);
                    Assert.IsNotNull(door.Spill, door.name);
                    foreach (float degrees in new[] { 0f, door.OpenAngle / 2f, door.OpenAngle })
                    {
                        float width = 0f;
                        foreach (var leaf in door.Leaves)
                        {
                            var points = new Vector3[50];
                            SwingDoor.Shape(leaf, door.Arch, door.LeafHeight, degrees, door.Eye, points, new Vector2[50]);
                            // A leaf may lie a pixel or two behind the frame.
                            Assert.GreaterOrEqual(points.Min(p => p.x), left - 0.02f, $"{door.name} at {degrees}");
                            Assert.LessOrEqual(points.Max(p => p.x), right + 0.02f, $"{door.name} at {degrees}");
                            Assert.LessOrEqual(points.Max(p => p.y), top + 0.001f, $"{door.name} at {degrees}");
                            width += points.Max(p => p.x) - points.Min(p => p.x);
                        }
                        if (degrees == 0f)
                            Assert.AreEqual(right - left, width, 0.03f, $"{door.name} leaves a gap");
                        else
                            Assert.Less(width, right - left - 0.05f, $"{door.name} does not open");
                    }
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
            foreach (string path in Layers.Select(l => l.File).Concat(new[] { "StreetCobbles.png", "StreetEarth.png", "StreetWear.png", "VillageVolume.asset" }))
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
