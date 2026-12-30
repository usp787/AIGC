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
    /// The rooms from the wayside shrine to the entrance hall as saved: rooms name each other's entries, arrivals are safe, the
    /// stones of the broken bridge lead to the castle, the distance behind the shrine is one picture, the gate fits its doorway and turns inward, the floors
    /// read a picture that is complete, and the assets stay in these rooms.
    /// </summary>
    public class CastleAssetTests
    {
        const string Root = "Assets/_Project/Castle/";
        const string Scenes = "Assets/_Project/Scenes/";
        const string Gate = "GreatGate", Hall = "GrandHall", Forest = "FallenTrees", Shrine = "WaysideShrine", Overlook = "CastleOverlook";
        static readonly string[] Rooms = { Shrine, Overlook, Gate, Hall };

        [Test]
        public void EveryPassageLeadsToAnEntryThatExists()
        {
            WithScenes(find =>
            {
                foreach (var (from, to) in new[] { (Forest, Shrine), (Shrine, Forest), (Shrine, Overlook), (Overlook, Shrine), (Overlook, Gate), (Gate, Overlook), (Gate, Hall), (Hall, Gate) })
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
                        Assert.Greater((entry.transform.position.x - back.transform.position.x) * entry.Facing, 0f, "The exit lies behind her");
                        Assert.AreEqual(box.bounds.min.y + 0.82f, entry.transform.position.y, 0.01f, "Both stand on the same ground");
                    }
                    else
                    {
                        // She stands at the door that leads back.
                        Assert.Less(Mathf.Abs(entry.transform.position.x - back.transform.position.x), box.size.x / 2f);
                    }
                }
                Assert.IsTrue(new[] { Forest, Shrine, Overlook }.SelectMany(r => All<RoomExit>(find(r))).All(e => e.Automatic), "No key on the road");
                // The hall lies on the right of the gate: in from the left, out to the left.
                var hall = All<RoomExit>(find(Hall)).Single();
                Assert.IsTrue(hall.Automatic);
                Assert.Less(hall.Toward.x, hall.transform.position.x);
                Assert.IsTrue(All<RoomEntry>(find(Hall)).All(e => e.transform.position.x < 5f && e.Facing == 1));
            });
        }

        [Test]
        public void WhoComesFromTheShrineMeetsNobodyInTheForest()
        {
            WithScenes(find =>
            {
                float arrival = All<RoomEntry>(find(Forest)).Single(e => e.Id == "From the wayside shrine").transform.position.x;
                Assert.Greater(arrival - 1.2f, All<Encounter>(find(Forest)).Single().GetComponent<BoxCollider2D>().bounds.max.x);
                var leash = new SerializedObject(All<Pursuer>(find(Forest)).Single()).FindProperty("leash").vector2Value;
                Assert.Greater(arrival - 1.5f, leash.y);
            });
        }

        [Test]
        public void TheStonesOfTheBrokenBridgeLeadToTheCastleAndThePathDoesNot()
        {
            WithScenes(find =>
            {
                var room = find(Overlook);
                Bounds Solid(string name) => All<BoxCollider2D>(room).Single(b => b.name == name).bounds;
                Bounds Drawn(string name) => All<MeshRenderer>(room).Single(r => r.name == name).bounds;
                Bounds road = Solid("Road"), path = Solid("Low path"), fallen = Solid("Fallen piece"), stump = Solid("Stump"), bridge = Solid("Hanging bridge"), barrier = Solid("Barrier");
                var stones = new[] { "Hanging stone 1", "Hanging stone 2", "Hanging stone 3" };
                // A jump rises 2.53, and is about 5 long when it ends a unit higher.
                foreach (var (from, to) in new[] { (path, stump), (stump, fallen), (fallen, road) })
                    Assert.That(to.max.y - from.max.y, Is.InRange(1f, 1.7f), "A comfortable step");
                Assert.AreEqual(road.max.x, fallen.min.x, 0.01f, "No pit under the end of the bridge");
                Assert.That(stump.min.x - fallen.max.x, Is.InRange(1.2f, 2.5f), "Wide enough to fall into and to jump over");
                var way = new[] { fallen }.Concat(stones.Select(Solid)).Append(bridge).ToArray();
                for (int i = 1; i < way.Length; i++)
                {
                    Assert.That(way[i].min.x - way[i - 1].max.x, Is.InRange(2f, 3.5f), $"Jump {i}");
                    Assert.Less(Mathf.Abs(way[i].max.y - way[i - 1].max.y), 1.7f, $"Jump {i}");
                    Assert.Greater(way[i].max.y - path.max.y, 2.53f + 1f, "Not reached from the path");
                    Assert.Greater(way[i].min.y - path.max.y, 1.64f + 1f, "She walks under it");
                }
                Assert.Greater(Solid("Hanging pier").min.y - path.max.y, 1.64f + 1f);
                Assert.Greater(way[1].min.y - 1.64f, stump.max.y + 0.5f, "Room for the jump onto the stump under the first stone");
                Assert.Greater(barrier.max.y - path.max.y, 2.53f + 0.3f, "Nobody climbs over the end of the path");
                // The only way to the castle is on the hanging bridge, which leads out of the picture.
                var exit = All<RoomExit>(room).Single(e => e.Destination == Gate).GetComponent<BoxCollider2D>().bounds;
                Assert.AreEqual(bridge.max.y, exit.min.y, 0.01f);
                Assert.Less(barrier.min.x, exit.min.x - 1f);
                Assert.Greater(bridge.max.x, exit.max.x + 10f);
                Assert.Greater(path.max.x, exit.max.x);
                Assert.Less(path.min.x, fallen.min.x, "Nobody falls out of the room");
                // What she stands on is what the pictures show. The cut is flat.
                Assert.AreEqual(road.max.x, Drawn("Bridge front").max.x, 0.01f);
                foreach (string name in stones.Append("Fallen piece").Append("Barrier").Append("Hanging bridge"))
                {
                    Bounds solid = Solid(name), front = Drawn(name + " front");
                    Assert.AreEqual(solid.min.x, front.min.x, 0.01f, name);
                    Assert.AreEqual(solid.max.x, front.max.x, 0.01f, name);
                    Assert.AreEqual(solid.max.y, front.max.y, 0.01f, name);
                    // No piece is hollow: its sides reach as far back as its top.
                    Assert.AreEqual(Drawn(name + " paving").max.z, Drawn(name + " stone").max.z, 0.12f, name);
                }
                Assert.AreEqual(Drawn("Stump cut").max.z, Drawn("Stump sides").max.z, 0.01f, "Stump");
                Assert.AreEqual(stump.max.y, Drawn("Stump sides").max.y, 0.01f, "Stump");
                // Nothing tall on the path covers the castle when the camera draws back.
                foreach (var tree in All<MeshRenderer>(room).Where(r => r.transform.IsChildOf(All<Transform>(room).Single(t => t.name == "Trees")) && r.bounds.min.x > 30f))
                    Assert.Less(tree.bounds.max.y, 1f, tree.name);
                var view = All<RevealCamera>(room).Single();
                Assert.IsTrue(view.FollowHeight);
                Assert.LessOrEqual(view.Heights.x, path.max.y);
                Assert.AreEqual(road.max.y, view.Heights.y, 0.01f, "The picture stays on the way over the stones");
                foreach (string other in new[] { Shrine, Gate, Hall })
                    Assert.IsFalse(All<RevealCamera>(find(other)).Single().FollowHeight, $"{other} has one level");
            });
        }

        [Test]
        public void TheDistanceBehindTheShrineIsOnePicture()
        {
            WithScenes(find =>
            {
                var layers = All<MeshRenderer>(find(Shrine)).Where(r => r.transform.parent.name == "Painted backdrop" || r.name is "Mist mid" or "Mist far").ToArray();
                Assert.GreaterOrEqual(layers.Length, 12);
                foreach (string name in new[] { "Distant castle", "Distant fire", "Distant haze", "Far ridges", "Mid pines far", "Mid pines near" })
                    Assert.IsTrue(layers.Any(r => r.name == name), name);
                Assert.Less(layers.Max(r => r.bounds.center.z) - layers.Min(r => r.bounds.center.z), 2f, "The castle would move against the trees");
                // So close together, their order comes from numbers, and it is the order of their depths.
                var clear = layers.Where(r => r.sharedMaterial.renderQueue > 2500).OrderBy(r => r.sortingOrder).ToArray();
                for (int i = 1; i < clear.Length; i++)
                    Assert.LessOrEqual(clear[i].bounds.center.z, clear[i - 1].bounds.center.z + 0.001f, clear[i].name);
                Assert.IsTrue(clear.All(r => r.sortingOrder < 0), "Behind everything else that is transparent");
            });
        }

        [Test]
        public void TheCandlesOfTheShrineAreOutAndTheNicheIsEmpty()
        {
            WithScenes(find =>
            {
                var row = All<CandleRow>(find(Shrine)).Single();
                Assert.AreEqual(All<Landmark>(find(Shrine)).Single(), row.Mark);
                Assert.AreEqual(3, row.Flames.Length);
                Assert.IsTrue(row.Flames.All(f => f != null && !f.activeSelf && f.GetComponentInChildren<FireFlicker>(true)));
                // Over her head, so she does not cover them.
                Bounds shrine = All<MeshRenderer>(find(Shrine)).Single(r => r.name == "Wayside shrine").bounds;
                foreach (var flame in row.Flames.Select(f => f.GetComponentInChildren<MeshRenderer>(true).bounds))
                {
                    Assert.Greater(flame.min.y, 1.6f);
                    Assert.That(flame.center.x, Is.InRange(shrine.min.x, shrine.max.x));
                }
                Assert.IsEmpty(All<Encounter>(find(Shrine)).Concat(All<Encounter>(find(Overlook))), "Both rooms are safe");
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
                foreach (string name in new[] { Overlook, Gate, Hall })
                {
                    var scene = find(name);
                    var floors = All<Renderer>(scene).Where(r => r.sharedMaterial.shader.name == "AIGC/Castle Floor").ToArray();
                    Assert.IsNotEmpty(floors);
                    foreach (var floor in floors)
                        Assert.Greater(floor.sharedMaterial.renderQueue, 2500, floor.name);
                    foreach (var picture in All<Renderer>(scene).Where(r => r.sharedMaterial.shader.name == "AIGC/Village Painted Lit"))
                        Assert.LessOrEqual(picture.sharedMaterial.renderQueue, 2500, picture.name);
                    if (name == Overlook)
                    {
                        Assert.AreEqual(All<Renderer>(scene).Single(r => r.name == "Bridge rail east").bounds.center.z, floors[0].sharedMaterial.GetVector("_Planes").x, 0.01f);
                        continue;
                    }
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
                foreach (string name in Rooms)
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
            var paths = Rooms.Append(Forest).Select(n => $"{Scenes}{n}.unity").ToArray();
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
