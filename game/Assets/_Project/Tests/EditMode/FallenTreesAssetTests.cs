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
    /// The fallen trees as saved: the measures of the course, both rooms name each other's entries, nothing in front hides a
    /// landing, and the room's own assets stay in it.
    /// </summary>
    public class FallenTreesAssetTests
    {
        const string Root = "Assets/_Project/Forest/FallenTrees/";
        const string Scenes = "Assets/_Project/Scenes/";
        const string Here = "FallenTrees", Forest = "ForestHeroine";

        [Test]
        public void GapsStepsAndHeadroomMatchTheReachOfThePlayer()
        {
            WithScenes((room, _) =>
            {
                Bounds west = Solid(room, "Western road"), first = Solid(room, "First trunk"), second = Solid(room, "Second trunk"),
                    east = Solid(room, "Eastern road"), low = Solid(room, "Low path"), middle = Solid(room, "Middle rock"), last = Solid(room, "Eastern rock");
                Assert.AreEqual(3f, first.min.x - west.max.x, 0.01f);
                Assert.AreEqual(4.5f, second.min.x - first.max.x, 0.01f);
                Assert.AreEqual(7.5f, east.min.x - second.max.x, 0.01f);
                Assert.AreEqual(second.max.y, east.max.y, 0.01f, "The widest gap is level");
                // She is 1.64 tall. A single jump rises 2.4.
                foreach (var trunk in new[] { first, second })
                    Assert.Greater(trunk.min.y - low.max.y, 1.64f + 0.3f, "Headroom on the low path");
                foreach (var (from, to) in new[] { (low, middle), (middle, first), (middle, second), (low, last), (last, east) })
                    Assert.That(to.max.y - from.max.y, Is.InRange(1f, 2f), "A comfortable climb");
                Assert.LessOrEqual(low.min.x, west.min.x);
                Assert.GreaterOrEqual(low.max.x, east.max.x, "The low path runs under everything, so nobody falls out of the room");
            });
        }

        [Test]
        public void GoblinStaysOnTheBankAndTheFightStartsAfterTheLanding()
        {
            WithScenes((room, _) =>
            {
                Bounds bank = Solid(room, "Eastern road");
                var goblin = All<Pursuer>(room).Single();
                var leash = new SerializedObject(goblin).FindProperty("leash").vector2Value;
                Assert.Greater(leash.x, bank.min.x + 1f);
                Assert.Less(leash.y, 46f);
                Assert.That(goblin.transform.position.x, Is.InRange(leash.x, leash.y));
                var fight = All<Encounter>(room).Single();
                Assert.AreEqual(goblin.GetComponent<Health>(), fight.Enemies.Single());
                Bounds trigger = fight.GetComponent<BoxCollider2D>().bounds;
                Assert.GreaterOrEqual(trigger.min.x, bank.min.x + 2f);
                Assert.Greater(trigger.min.y, bank.max.y, "Not from the low path");
            });
        }

        [Test]
        public void PassagesLeadToEntriesOutsideExitsAndOutsideTheForestFight()
        {
            WithScenes((room, forest) =>
            {
                foreach (var (from, to) in new[] { (room, forest), (forest, room) })
                {
                    var exit = All<RoomExit>(from).Single(e => e.Destination == to.name);
                    var entry = All<RoomEntry>(to).Single(e => e.Id == exit.EntryId);
                    var back = All<RoomExit>(to).Single(e => e.Destination == from.name).GetComponent<BoxCollider2D>();
                    float gap = Mathf.Abs(entry.transform.position.x - back.transform.position.x) - back.size.x / 2f;
                    // No key, so there has to be room for a step back.
                    Assert.IsTrue(exit.Automatic, $"{from.name} asks for the key");
                    Assert.Greater(gap, 1.8f, $"Arriving in {to.name} next to its exit");
                    Assert.Greater((entry.transform.position.x - back.transform.position.x) * entry.Facing, 0f, "The exit lies behind the player");
                }
                var arrival = All<RoomEntry>(forest).Single(e => e.Id == "From the fallen trees").transform.position;
                Assert.Greater(arrival.x - 0.5f, All<Encounter>(forest).Single().GetComponent<BoxCollider2D>().bounds.max.x, "Nobody shoots at an arrival");
                Assert.AreEqual(1.9f + 0.82f, arrival.y, 0.01f);
            });
        }

        [Test]
        public void NothingInFrontHidesALanding()
        {
            WithScenes((room, _) =>
            {
                // Seen from the camera's rest position over each surface, no front foliage may rise far above it.
                var eyes = new[] { (Solid(room, "Western road"), 0f), (Solid(room, "First trunk"), 0f), (Solid(room, "Second trunk"), 0f),
                    (Solid(room, "Eastern road"), 0f), (Solid(room, "Middle rock"), 0f), (Solid(room, "Eastern rock"), 0f) };
                foreach (string name in new[] { "Ferns", "Tufts" })
                {
                    var foliage = All<MeshFilter>(room).Single(m => m.name == name).sharedMesh.vertices;
                    foreach (var (ground, _) in eyes)
                    {
                        float eye = ground.max.y + 0.82f + 2.9f, highest = float.NegativeInfinity;
                        foreach (var v in foliage)
                        {
                            if (v.z > -0.3f || v.x < Mathf.Max(ground.min.x, 0f) || v.x > Mathf.Min(ground.max.x, 46f))
                                continue;
                            highest = Mathf.Max(highest, eye + (v.y - eye) * 20f / (20f + v.z));
                        }
                        Assert.Less(highest, ground.max.y + 0.2f, $"{name} in front of the surface at {ground.center.x}");
                    }
                }
            });
        }

        [Test]
        public void SceneIsCompleteAndItsAssetsStayInIt()
        {
            WithScenes((room, _) =>
            {
                foreach (var t in All<Transform>(room))
                    Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), t.name);
                foreach (var r in All<Renderer>(room))
                    Assert.IsTrue(r.sharedMaterials.All(m => m != null), $"{r.name} has no material");
                var state = All<CombatRoom>(room).Single();
                Assert.AreEqual("Assets/_Project/Forest/Heroine/Heroine.prefab",
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(state.Player.gameObject));
                Assert.IsNotNull(state.Player.GetComponent<PlayerMotor>().Spawn);
                Assert.IsNotNull(state.ExitReached);
                Assert.AreEqual("AIGC/Fading Rock", All<HiddenRoom>(room).Single().Covers.Single().sharedMaterial.shader.name);
            });
            foreach (string other in new[] { Forest, "VillageStreet", "ForestAstra", "ForestEncounter", "CombatRoom", "FirstRoom" })
                Assert.IsFalse(AssetDatabase.GetDependencies($"{Scenes}{other}.unity").Any(a => a.StartsWith(Root)), other);
        }

        static Bounds Solid(Scene scene, string name)
        {
            var box = All<BoxCollider2D>(scene).Single(b => b.name == name);
            Assert.IsFalse(box.isTrigger, name);
            return new Bounds(box.transform.position + (Vector3)box.offset, box.size);
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        // Opens both rooms beside whatever is open and closes them again, unless they were already open.
        static void WithScenes(Action<Scene, Scene> check)
        {
            var paths = new[] { Scenes + Here + ".unity", Scenes + Forest + ".unity" };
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
