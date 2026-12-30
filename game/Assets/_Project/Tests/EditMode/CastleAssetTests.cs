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
    /// The castle rooms as saved: rooms name each other's entries, arrivals are safe, the gate fits its doorway and turns
    /// inward, the floors read a picture that is complete, and the assets stay in these two rooms.
    /// </summary>
    public class CastleAssetTests
    {
        const string Root = "Assets/_Project/Castle/";
        const string Scenes = "Assets/_Project/Scenes/";
        const string Gate = "GreatGate", Hall = "GrandHall", Forest = "FallenTrees";

        [Test]
        public void EveryPassageLeadsToAnEntryThatExists()
        {
            WithScenes(find =>
            {
                foreach (var (from, to) in new[] { (Forest, Gate), (Gate, Forest), (Gate, Hall), (Hall, Gate) })
                {
                    var exit = All<RoomExit>(find(from)).Single(e => e.Destination == to);
                    var entry = All<RoomEntry>(find(to)).Single(e => e.Id == exit.EntryId);
                    Assert.IsTrue(exit.GetComponent<Collider2D>().isTrigger);
                    var back = All<RoomExit>(find(to)).Single(e => e.Destination == from);
                    var box = back.GetComponent<BoxCollider2D>();
                    if (back.Automatic)
                    {
                        // No key, so there has to be room for a step back.
                        float gap = Mathf.Abs(entry.transform.position.x - back.transform.position.x) - box.size.x / 2f;
                        Assert.Greater(gap, 1.8f, $"Arriving in {to} next to its exit");
                    }
                    else
                    {
                        // She stands at the door that leads back.
                        Assert.Less(Mathf.Abs(entry.transform.position.x - back.transform.position.x), box.size.x / 2f);
                    }
                }
                Assert.IsTrue(All<RoomExit>(find(Forest)).All(e => e.Automatic), "No key in the forest");
                // The hall lies on the right of the gate: in from the left, out to the left.
                var hall = All<RoomExit>(find(Hall)).Single();
                Assert.IsTrue(hall.Automatic);
                Assert.Less(hall.Toward.x, hall.transform.position.x);
                Assert.IsTrue(All<RoomEntry>(find(Hall)).All(e => e.transform.position.x < 5f && e.Facing == 1));
            });
        }

        [Test]
        public void WhoComesFromTheCastleMeetsNobodyInTheForest()
        {
            WithScenes(find =>
            {
                float arrival = All<RoomEntry>(find(Forest)).Single(e => e.Id == "From the castle gate").transform.position.x;
                Assert.Greater(arrival - 1.2f, All<Encounter>(find(Forest)).Single().GetComponent<BoxCollider2D>().bounds.max.x);
                var leash = new SerializedObject(All<Pursuer>(find(Forest)).Single()).FindProperty("leash").vector2Value;
                Assert.Greater(arrival - 1.5f, leash.y);
            });
        }

        [Test]
        public void TheLeavesFillTheDoorwayAndTurnInward()
        {
            WithScenes(find =>
            {
                var gate = All<GreatGate>(find(Gate)).Single();
                var stone = All<MeshRenderer>(find(Gate)).Single(r => r.name == "Great gate").bounds;
                Bounds west = gate.Left.GetComponentInChildren<Renderer>().bounds, east = gate.Right.GetComponentInChildren<Renderer>().bounds;
                Assert.AreEqual(west.max.x, east.min.x, 0.002f, "The leaves meet");
                Assert.AreEqual(stone.center.x, west.max.x, 0.01f, "In the middle of the gate");
                Assert.AreEqual(west.size.x, east.size.x, 0.002f);
                Assert.Greater(west.center.z, stone.center.z, "Behind the stone");
                Assert.AreEqual(0f, west.min.y, 0.02f);
                Assert.Greater(west.size.y, 1.7f * 6f, "A door for giants");
                Assert.Greater(gate.Left.position.x, west.min.x, "It goes on behind the stone at the hinge");

                foreach (var hinge in new[] { gate.Left, gate.Right })
                {
                    var before = hinge.localRotation;
                    int side = hinge == gate.Left ? -1 : 1;
                    hinge.localRotation = Quaternion.Euler(0f, side * gate.OpenAngle, 0f);
                    Bounds open = hinge.GetComponentInChildren<Renderer>().bounds;
                    hinge.localRotation = before;
                    Assert.Greater(open.max.z, stone.center.z + 2f, "Into the castle, not onto the player");
                    Assert.Greater(open.min.z, stone.center.z, "The edge at the hinge stays behind the stone");
                }
                Assert.IsNotNull(gate.View);
                // Behind the leaves there is only black.
                var dark = All<MeshRenderer>(find(Gate)).Single(r => r.name == "Dark passage");
                Assert.AreEqual(Color.black, dark.sharedMaterial.GetColor("_BaseColor"));
                Assert.Less(dark.bounds.min.x, gate.Left.position.x);
                Assert.Greater(dark.bounds.max.x, gate.Right.position.x);
                Assert.Greater(dark.bounds.max.y, west.max.y);
                Assert.IsFalse(dark.sharedMaterial.renderQueue > 2500);
                Assert.IsNotNull(gate.Dust);
                Assert.IsFalse(gate.Dust.main.playOnAwake);
            });
        }

        [Test]
        public void EveryPictureIsDrawnBeforeTheFloorThatMirrorsIt()
        {
            WithScenes(find =>
            {
                foreach (string name in new[] { Gate, Hall })
                {
                    var scene = find(name);
                    var floors = All<Renderer>(scene).Where(r => r.sharedMaterial.shader.name == "AIGC/Castle Floor").ToArray();
                    Assert.IsNotEmpty(floors);
                    foreach (var floor in floors)
                        Assert.Greater(floor.sharedMaterial.renderQueue, 2500, floor.name);
                    foreach (var picture in All<Renderer>(scene).Where(r => r.sharedMaterial.shader.name == "AIGC/Village Painted Lit"))
                        Assert.LessOrEqual(picture.sharedMaterial.renderQueue, 2500, picture.name);
                    // The plane of the wall in the material is where the wall stands.
                    var main = floors.Single(f => f.GetComponent<AstraGrounding>());
                    string wall = name == Gate ? "West wing" : "Hall wall";
                    Assert.AreEqual(All<Renderer>(scene).Single(r => r.name == wall).bounds.center.z, main.sharedMaterial.GetVector("_Planes").y, 0.01f);
                }
            });
        }

        [Test]
        public void ScenesAreCompleteAndTheirAssetsStayInThem()
        {
            WithScenes(find =>
            {
                foreach (string name in new[] { Gate, Hall })
                {
                    var scene = find(name);
                    foreach (var t in All<Transform>(scene))
                        Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), t.name);
                    foreach (var r in All<Renderer>(scene))
                        Assert.IsTrue(r.sharedMaterials.All(m => m != null), $"{r.name} has no material");
                    foreach (var m in All<MeshFilter>(scene).Where(m => !m.GetComponentInParent<PlayerMotor>()))
                        Assert.IsNotNull(m.sharedMesh, m.name);
                    var state = All<CombatRoom>(scene).Single();
                    Assert.AreEqual("Assets/_Project/Forest/Heroine/Heroine.prefab",
                        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(state.Player.gameObject));
                    Assert.IsNotNull(state.Player.GetComponent<PlayerMotor>().Spawn);
                    var view = All<RevealCamera>(scene).Single();
                    Assert.AreEqual(0f, view.Preview, "The preview is off");
                    Assert.IsTrue(All<Landmark>(scene).All(l => l.View == view));
                }
            });
            foreach (string other in new[] { Forest, "ForestHeroine", "VillageStreet", "ForestAstra", "ForestEncounter", "CombatRoom", "FirstRoom" })
                Assert.IsFalse(AssetDatabase.GetDependencies($"{Scenes}{other}.unity").Any(a => a.StartsWith(Root)), other);
        }

        [Test]
        public void PicturesAreCompressedAndSlopesAreNoColours()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                bool data = path.EndsWith("Relief.png") || path.EndsWith("SkyHeat.png");
                Assert.AreEqual(!data, importer.sRGBTexture, path);
                Assert.IsTrue(Mathf.IsPowerOfTwo(texture.width) && Mathf.IsPowerOfTwo(texture.height), path);
                if (!path.EndsWith("SkyPalette.png"))
                    Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression, path);
            }
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        // Opens the rooms beside whatever is open and closes them again, unless they were already open.
        static void WithScenes(Action<Func<string, Scene>> check)
        {
            var paths = new[] { Gate, Hall, Forest }.Select(n => $"{Scenes}{n}.unity").ToArray();
            var opened = paths.Where(p => !SceneManager.GetSceneByPath(p).isLoaded).ToArray();
            foreach (string path in opened)
                EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                check(name => SceneManager.GetSceneByPath($"{Scenes}{name}.unity"));
            }
            finally
            {
                foreach (string path in opened)
                    EditorSceneManager.CloseScene(SceneManager.GetSceneByPath(path), true);
            }
        }
    }
}
