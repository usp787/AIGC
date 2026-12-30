using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AIGC.Tests
{
    /// <summary>
    /// The village street and the way between it and the forest: the painted layers fill the picture everywhere, the gate
    /// works in both directions with the interact key and without sending the player straight back, nothing on the way out
    /// can leave the game stuck, and the doors open and close.
    /// </summary>
#if UNITY_EDITOR
    [PrebuildSetup(typeof(VillageTestScenes)), PostBuildCleanup(typeof(VillageTestScenes))]
#endif
    public class VillageTests
    {
        private const float Gate = 75.6f, FromForestX = 72.4f, FromVillageX = 3f;
        private const float TavernDoor = 12.8f, ChurchDoor = 64.9f;
        // Edges of the open scenery in the painted street front.
        private const float TavernSide = 19.1f, ChurchSide = 60.5f;

        private readonly VillageRig rig = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return rig.Load();
        }

        [TearDown]
        public void TearDown()
        {
            if (PauseMenu.Instance != null)
                PauseMenu.Instance.Close();
            Time.timeScale = 1f;
            rig.Unload();
        }

        [UnityTest]
        public IEnumerator StartsInFrontOfTheTavernWithNothingToFight()
        {
            Assert.AreEqual(4.2f, rig.X, 0.1f);
            Assert.AreEqual(1, rig.Motor.Facing);
            Assert.IsTrue(rig.Motor.Grounded);
            Assert.IsEmpty(rig.Room.Encounters);
            Assert.IsNull(RoomTravel.Entry);
            StringAssert.Contains("gate", rig.Room.Objective);
            Assert.AreEqual(2, Object.FindObjectsByType<Bystander>(FindObjectsInactive.Exclude).Length);
            // The heroine is the only body on the street.
            Assert.AreEqual(1, Object.FindObjectsByType<Rigidbody2D>(FindObjectsInactive.Exclude).Length);

            rig.Send(null, 1);
            yield return new WaitForSeconds(1f);
            rig.Send();
            Assert.Greater(rig.X, 7f, "She walks past the notice board and its villager");
        }

        /// <summary>The village shows her larger than her body, so her steps have to follow the size and not only the speed.</summary>
        [UnityTest]
        public IEnumerator LargerHeroineKeepsHerFeetPlantedAndHerSize()
        {
            var poser = rig.Motor.GetComponentInChildren<HunterPoser>();
            float size = rig.Motor.Visual.localScale.y;
            Assert.Greater(size, 1.1f);
            var feet = new List<(bool right, bool left, bool moving, bool busy, Vector3 r, Vector3 l)>();
            new GameObject("After pose").AddComponent<AfterPose>().Do = () => feet.Add((poser.RightFootPlanted, poser.LeftFootPlanted,
                rig.Player.Dodge.Moving, rig.Player.Dodge.Busy, poser.RightBall, poser.LeftBall));

            rig.Send(null, 1);
            yield return VillageRig.Until(() => rig.Body.linearVelocity.x >= rig.Motor.RunSpeed - 0.01f, 0.5f, "No full speed");
            yield return new WaitForSeconds(0.2f);
            feet.Clear();
            yield return new WaitForSeconds(1f);
            var slides = new List<float>();
            for (int i = 1; i < feet.Count; i++)
            {
                if (feet[i - 1].right && feet[i].right)
                    slides.Add(Mathf.Abs(feet[i].r.x - feet[i - 1].r.x));
                if (feet[i - 1].left && feet[i].left)
                    slides.Add(Mathf.Abs(feet[i].l.x - feet[i - 1].l.x));
            }
            Assert.Greater(slides.Count, 12, "Planted frames");
            Assert.Less(slides.Max(), 0.02f, "The planted foot slides in a run");
            Assert.Less(slides.Average(), 0.006f, "Mean slide in a run");
            rig.Send();
            yield return new WaitForSeconds(1.2f);

            feet.Clear();
            yield return rig.Tap(Key.K);
            yield return VillageRig.Until(() => rig.Player.Dodge.Busy, 0.2f, "No dodge");
            yield return VillageRig.Until(() => !rig.Player.Dodge.Busy, 0.6f, "The dodge does not end");
            var landed = feet.SkipWhile(f => !f.moving).SkipWhile(f => f.moving).TakeWhile(f => f.busy).ToArray();
            Assert.GreaterOrEqual(landed.Length, 5, "Frames after the dash");
            foreach (var f in landed)
            {
                Assert.AreEqual(landed[0].r.x, f.r.x, 0.02f, "The leading foot slides after a dodge");
                Assert.Less(Mathf.Abs(f.r.y), 0.06f, "The leading foot is on the street");
            }

            // Defeat squashes the visual. Getting up again has to give her this size back.
            rig.Player.Health.TryDamage(new HitInfo(rig.Player.Health.Max, Vector2.zero));
            yield return new WaitForSeconds(0.1f);
            rig.Player.Health.Restore();
            Assert.AreEqual(size, rig.Motor.Visual.localScale.y, 0.001f);
        }

        [UnityTest]
        public IEnumerator PaintingAndStreetFillThePictureFromEndToEnd([Values(16f / 10f, 16f / 9f, 21f / 9f)] float aspect)
        {
            rig.Camera.aspect = aspect;
            foreach (float x in new[] { 0.5f, 40f, 74.2f })
            {
                yield return rig.StandAt(x, 1, 1.2f);
                PictureIsFilled($"standing at {x}");
                yield return rig.Tap(Key.Space);
                for (int i = 0; i < 50; i++)
                {
                    yield return null;
                    PictureIsFilled($"jumping at {x}");
                }
            }
            rig.Camera.ResetAspect();
        }

        // Every corner of the picture must land on the painted street front or, below the kerb, on the street. The sky must
        // reach behind all of it, and the hills and fields wherever the street front is open.
        private void PictureIsFilled(string when)
        {
            Bounds front = Painted("Street front").bounds, street = Painted("Cobbled street").bounds, sky = Painted("Sky").bounds;
            foreach (var corner in new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one })
            {
                var ray = rig.Camera.ViewportPointToRay(corner);
                Vector3 hit = Meets(ray, front);
                bool onPainting = hit.y >= front.min.y;
                Bounds surface = front;
                if (!onPainting)
                {
                    hit = ray.GetPoint((street.center.y - ray.origin.y) / ray.direction.y);
                    surface = street;
                }
                Assert.AreEqual(corner.y > 0.5f, onPainting, $"Kerb outside the picture {when}");
                Assert.That(hit.x, Is.InRange(surface.min.x, surface.max.x), $"Side of the {surface} visible {when}");
                if (!onPainting)
                {
                    Assert.Greater(hit.z, street.min.z, $"Front of the street visible {when}");
                    continue;
                }
                Assert.Less(hit.y, front.max.y, $"Top of the painting visible {when}");
                hit = Meets(ray, sky);
                Assert.That(hit.x, Is.InRange(sky.min.x, sky.max.x), $"Side of the sky visible {when}");
                Assert.Less(hit.y, sky.max.y, $"Top of the sky visible {when}");
            }
            // Between the tavern and the church, up to the ends of the picture.
            foreach (string name in new[] { "Hills", "Fields" })
            {
                Bounds layer = Painted(name).bounds;
                foreach (float x in new[] { TavernSide, ChurchSide })
                {
                    float view = Mathf.Clamp01(rig.Camera.WorldToViewportPoint(new Vector3(x, 4f, front.center.z)).x);
                    float hit = Meets(rig.Camera.ViewportPointToRay(new Vector3(view, 0.5f)), layer).x;
                    Assert.That(hit, Is.InRange(layer.min.x, layer.max.x), $"Side of the {name} visible {when}");
                }
            }
        }

        private static Vector3 Meets(Ray ray, Bounds layer) => ray.GetPoint((layer.center.z - ray.origin.z) / ray.direction.z);

        private static MeshRenderer Painted(string name) =>
            Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Single(r => r.name == name);

        [UnityTest]
        public IEnumerator FartherLayersMoveSlowerAndTheForgeStandsWithTheStreet()
        {
            string[] layers = { "Sky", "Hills", "Fields", "Street front", "Forge picture" };
            float[] At() => layers.Select(n => rig.Camera.WorldToViewportPoint(Painted(n).bounds.center).x).ToArray();
            yield return rig.StandAt(30f, 1, 1.2f);
            float[] before = At();
            yield return rig.StandAt(45f, 1, 1.2f);
            float[] moved = At().Zip(before, (now, then) => then - now).ToArray();

            Assert.Greater(moved[3], 0.3f, "The street passes by");
            Assert.AreEqual(moved[3], moved[4], 0.01f, "The forge stands in the street");
            Assert.That(moved[2] / moved[3], Is.InRange(0.9f, 0.99f), "Fields");
            Assert.That(moved[1] / moved[3], Is.InRange(0.45f, 0.65f), "Hills");
            Assert.That(moved[0] / moved[3], Is.InRange(0.2f, 0.4f), "Sky");
            // Blended back to front, whatever their distance to the camera.
            int[] queues = layers.Select(n => Painted(n).sharedMaterial.renderQueue).ToArray();
            CollectionAssert.IsOrdered(queues);
            CollectionAssert.AllItemsAreUnique(queues);
        }

        [UnityTest]
        public IEnumerator GateLeadsToTheForestAndBackWithoutBouncing()
        {
            yield return rig.StandAt(Gate - 2.5f);
            yield return WalksToTheExitAndUsesIt(1, "Enter the forest");
            Assert.IsTrue(RoomTravel.Busy);
            Assert.IsFalse(rig.Player.enabled, "No strikes on the way out");
            float x = rig.X;
            yield return new WaitForSeconds(0.12f);
            Assert.AreEqual(x, rig.X, 0.15f, "The body waits while the visual walks on");
            Assert.Greater(rig.Motor.Visual.position.z, 0.8f, "She walks into the arch");
            // Held through the fade, as a player would.
            yield return rig.Arrive(VillageRig.Forest);
            Assert.AreEqual(1, rig.Motor.Facing);
            rig.Send();
            yield return StaysIn(VillageRig.Forest, FromVillageX);

            // The gate asks for the key, the way back does not.
            yield return rig.WalkOut(-1);
            yield return rig.Arrive(VillageRig.Village);
            Assert.AreEqual(-1, rig.Motor.Facing);
            Assert.Less(rig.X, FromForestX + 0.1f, "She keeps walking away from the gate");
            rig.Send();
            yield return StaysIn(VillageRig.Village, FromForestX);

            yield return WalksToTheExitAndUsesIt(1, "Enter the forest");
            yield return rig.Arrive(VillageRig.Forest);
            rig.Send();
            yield return StaysIn(VillageRig.Forest, FromVillageX);
        }

        private static string Prompt => InteractionPrompt.Instance.Shown;

        // The direction stays down, also against the end wall and after the key.
        private IEnumerator WalksToTheExitAndUsesIt(int direction, string label)
        {
            string scene = rig.Scene;
            Assert.IsNull(Interaction.Current, "The exit is out of reach here");
            Assert.IsEmpty(Prompt);
            rig.Send(null, direction);
            yield return VillageRig.Until(() => Interaction.Current is RoomExit, 3f, $"Did not reach the exit of {scene}");
            // Longer than a body takes to fall asleep.
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(scene, rig.Scene);
            Assert.IsFalse(rig.Motor.Leaving || RoomTravel.Busy, "Left without the key");
            StringAssert.Contains(label, Prompt);
            StringAssert.Contains(Interaction.Keys, Prompt);
            Vector2 span = InteractionPrompt.Instance.Span;
            Assert.IsTrue(span.x >= 0f && span.y <= 1f && span.y > span.x, $"The label leaves the screen: {span}");
            yield return rig.Tap(Key.F, direction);
            Assert.IsTrue(rig.Motor.Leaving, "The key does not work");
            Assert.IsNull(Interaction.Current);
            yield return new WaitForSeconds(0.2f);
            Assert.IsEmpty(Prompt);
        }

        private IEnumerator StaysIn(string scene, float entry)
        {
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(scene, rig.Scene);
            Assert.IsFalse(RoomTravel.Busy, "Sent straight back");
            Assert.IsFalse(rig.Motor.Leaving);
            Assert.IsTrue(rig.Player.enabled);
            Assert.IsTrue(rig.Motor.Grounded);
            // The key stays down until the picture is clear, so she may have walked a few metres already.
            Assert.AreEqual(entry, rig.X, 5f);
            Assert.AreEqual(0f, rig.Motor.Visual.localPosition.z, 0.05f);
            Assert.AreEqual(0f, RoomTravel.Instance.Cover);
        }

        [UnityTest]
        public IEnumerator RetryKeepsTheEntryAndSwitchingRoomsForgetsIt()
        {
            RoomTravel.Instance.Go(VillageRig.Village, "From the forest");
            yield return VillageRig.Until(() => !RoomTravel.Busy, 5f, "Did not arrive");
            yield return rig.Find();
            Assert.AreEqual(FromForestX, rig.X, 0.1f);

            yield return rig.StandAt(50f);
            SessionControls.Retry();
            yield return null;
            yield return null;
            yield return rig.Find();
            Assert.AreEqual(VillageRig.Village, rig.Scene);
            Assert.AreEqual(FromForestX, rig.X, 0.1f);
            Assert.AreEqual(-1, rig.Motor.Facing);
            Assert.AreEqual(FromForestX, rig.Motor.Spawn.position.x, 0.01f, "A fall brings her back here too");

            // The runner's own scene is in the build list too, and staying in it starts a second run of all tests. When it
            // comes after the village, switch from the forest instead.
            int next = (SceneManager.GetActiveScene().buildIndex + 1) % SceneManager.sceneCountInBuildSettings;
            if (!SceneUtility.GetScenePathByBuildIndex(next).StartsWith("Assets/_Project/Scenes/"))
            {
                RoomTravel.Instance.Go(VillageRig.Forest, "From the village");
                yield return rig.Arrive(VillageRig.Forest);
            }
            string before = rig.Scene;
            Assert.IsNotNull(RoomTravel.Entry);
            SessionControls.SwitchRoom();
            yield return VillageRig.Until(() => rig.Scene != before, 2f, "Did not switch");
            Assert.IsNull(RoomTravel.Entry);
        }

        [UnityTest]
        public IEnumerator KeyDoesNothingDuringAStrikeADodgeAJumpAndAPause()
        {
            yield return rig.StandAt(Gate);
            yield return rig.Tap(Key.J);
            yield return VillageRig.Until(() => !rig.Player.Chain.Idle, 0.5f, "No strike");
            yield return KeyDoesNothingWhile(() => !rig.Player.Chain.Idle, "during a strike");

            yield return rig.StandAt(Gate - 1f);
            yield return rig.Tap(Key.K);
            yield return VillageRig.Until(() => rig.Player.Dodge.Busy, 0.5f, "No dodge");
            yield return KeyDoesNothingWhile(() => rig.Player.Dodge.Busy, "during a dodge");

            yield return rig.StandAt(Gate);
            yield return rig.Tap(Key.Space);
            yield return VillageRig.Until(() => !rig.Motor.Grounded, 0.5f, "No jump");
            yield return KeyDoesNothingWhile(() => !rig.Motor.Grounded, "in the air");

            PauseMenu.Instance.Open();
            yield return rig.Tap(Key.F);
            PauseMenu.Instance.Close();
            yield return null;
            yield return null;
            Assert.IsFalse(rig.Motor.Leaving, "Left during a pause");

            yield return rig.Tap(Key.F);
            Assert.IsTrue(rig.Motor.Leaving);
            yield return rig.Arrive(VillageRig.Forest);
        }

        private IEnumerator KeyDoesNothingWhile(System.Func<bool> busy, string when)
        {
            for (int i = 0; i < 3; i++)
            {
                yield return rig.Tap(Key.F);
                Assert.IsTrue(busy(), $"The case {when} ended too early");
                Assert.IsNull(Interaction.Current, $"Prompt {when}");
            }
            yield return VillageRig.Until(() => !busy(), 2f, $"The case {when} does not end");
            // The presses are not kept for later either.
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(rig.Motor.Leaving, $"Left {when}");
            Assert.IsInstanceOf<RoomExit>(Interaction.Current, $"No prompt again after waiting {when}");
        }

        [UnityTest]
        public IEnumerator BOnTheGamepadUsesWhatIsThereAndDodgesElsewhere()
        {
            rig.AddPad();
            yield return rig.StandAt(50f);
            yield return rig.TapB();
            yield return VillageRig.Until(() => rig.Player.Dodge.Busy, 0.2f, "B does not dodge on the open street");
            yield return VillageRig.Until(() => !rig.Player.Dodge.Busy, 2f, "The dodge does not end");

            var door = Door("Tavern door");
            foreach (bool open in new[] { true, false })
            {
                yield return rig.StandAt(TavernDoor);
                yield return rig.TapB();
                Assert.AreEqual(open, door.Open);
                yield return NoDodge();
            }
            // K belongs to the dodge alone.
            yield return rig.Tap(Key.K);
            yield return VillageRig.Until(() => rig.Player.Dodge.Busy, 0.2f, "K does not dodge at a door");
            Assert.IsFalse(door.Open);
            yield return VillageRig.Until(() => !rig.Player.Dodge.Busy, 2f, "The dodge does not end");

            yield return rig.StandAt(Gate);
            yield return rig.TapB();
            Assert.IsTrue(rig.Motor.Leaving);
            yield return NoDodge();
            yield return rig.Arrive(VillageRig.Forest);
        }

        private IEnumerator NoDodge()
        {
            for (int i = 0; i < 12; i++)
            {
                Assert.IsFalse(rig.Player.Dodge.Busy, "The same press also dodged");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator BThatClosesThePauseMenuDoesNotOpenTheDoor()
        {
            rig.AddPad();
            yield return rig.StandAt(TavernDoor);
            PauseMenu.Instance.Open();
            yield return null;
            yield return null;
            yield return rig.TapB();
            yield return null;
            Assert.IsFalse(PauseMenu.Instance.IsOpen);
            yield return NoDodge();
            Assert.IsFalse(Door("Tavern door").Open);
            yield return rig.TapB();
            Assert.IsTrue(Door("Tavern door").Open, "The next press works");
        }

        private static SwingDoor Door(string name) =>
            Object.FindObjectsByType<SwingDoor>(FindObjectsInactive.Exclude).Single(d => d.name == name);

        [UnityTest]
        public IEnumerator DoorsOpenAndCloseWithTheKey()
        {
            foreach (var (name, x) in new[] { ("Tavern door", TavernDoor), ("Church door", ChurchDoor) })
            {
                var door = Door(name);
                Assert.IsFalse(door.Open);
                Assert.AreEqual(0f, door.Swing);
                float dim = door.Spill.intensity, closed = Covered(door);
                yield return rig.StandAt(x);
                // A body at rest falls asleep. The prompt has to stay.
                yield return new WaitForSeconds(2f);
                StringAssert.Contains("Open the door", Prompt);

                yield return rig.Tap(Key.F);
                Assert.IsTrue(door.Open);
                Assert.That(door.Swing, Is.InRange(0.001f, 0.5f), "The door jumps open");
                yield return VillageRig.Until(() => door.Swing >= 1f, 1.5f, $"{name} does not open");
                Assert.Less(Covered(door), closed * 0.55f, $"{name} still covers the doorway");
                Assert.Greater(door.Spill.intensity, dim * 3f, "No light from inside");
                StringAssert.Contains("Close the door", Prompt);
                Assert.AreEqual(x, rig.X, 0.05f, "The door moves the player");

                yield return rig.Tap(Key.F);
                yield return VillageRig.Until(() => door.Swing <= 0f, 1.5f, $"{name} does not close");
                Assert.AreEqual(closed, Covered(door), 0.001f);
                Assert.AreEqual(dim, door.Spill.intensity, 0.001f);

                yield return rig.StandAt(x + 3f);
                Assert.IsNull(Interaction.Current);
                yield return rig.Tap(Key.F);
                Assert.IsFalse(door.Open, "Opened from afar");
                yield return new WaitForSeconds(0.2f);
                Assert.IsEmpty(Prompt);
            }
        }

        /// <summary>The pause menu switches the whole pass, an open door keeps its light, and nothing of it reaches the forest.</summary>
        [UnityTest]
        public IEnumerator StageLightingSwitchesWithoutDisturbingTheDoorsAndStaysInTheVillage()
        {
            bool preferred = StageLighting.Preferred;
            try
            {
                StageLighting.Preferred = true;
                StageLighting.Instance.Apply(true);
                var stage = StageLighting.Instance;
                var sun = stage.Dimmed.Single();
                Color ambient = RenderSettings.ambientSkyColor;
                Assert.AreEqual(0f, sun.intensity);
                Assert.IsTrue(stage.Repainted.All(r => r.Renderer.sharedMaterial == r.Material));
                Assert.IsTrue(stage.Shadowed.All(l => l.shadows == LightShadows.Soft));

                // The heroine walks out of the shade of the tavern.
                var tone = Object.FindAnyObjectByType<SunlitTone>();
                yield return rig.StandAt(13f);
                float shade = tone.Exposure;
                Vector4 inShade = Shader.GetGlobalVector("_StageTone");
                yield return rig.StandAt(38f);
                Assert.Greater(tone.Exposure, shade + 0.7f);
                Assert.Greater(Shader.GetGlobalVector("_StageTone").x, inShade.x + 0.1f);

                var door = Door("Tavern door");
                yield return rig.StandAt(TavernDoor);
                float closed = door.Spill.intensity;
                PauseMenu.Instance.Open();
                PauseMenu.Instance.Choose(PauseMenu.Option.Lighting);
                yield return null;
                yield return null;
                Assert.IsTrue(PauseMenu.Instance.IsOpen);
                Assert.IsFalse(stage.On);
                Assert.IsTrue(stage.Added.All(a => !a.activeSelf));
                Assert.IsTrue(stage.Repainted.All(r => r.Renderer.sharedMaterial != r.Material));
                Assert.IsTrue(stage.Shadowed.All(l => l.shadows == LightShadows.None));
                Assert.Greater(sun.intensity, 0.5f);
                Assert.AreNotEqual(ambient, RenderSettings.ambientSkyColor);
                Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_StageTone"));
                Assert.AreEqual(closed, door.Spill.intensity, 0.001f, "The switch lights up a closed door");
                PauseMenu.Instance.Choose(PauseMenu.Option.Lighting);
                yield return null;
                yield return null;
                Assert.IsTrue(stage.On);
                Assert.AreEqual(ambient, RenderSettings.ambientSkyColor);
                Assert.AreEqual(closed, door.Spill.intensity, 0.001f);
                PauseMenu.Instance.Close();

                RoomTravel.Instance.Go(VillageRig.Forest, "From the village");
                yield return rig.Arrive(VillageRig.Forest);
                Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_StageTone"));
                Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_StageRim"));
            }
            finally
            {
                StageLighting.Preferred = preferred;
            }
        }

        // Width of the doorway behind the leaves.
        private static float Covered(SwingDoor door) => door.Leaves.Sum(l => l.Mesh.GetComponent<Renderer>().bounds.size.x);

        [UnityTest]
        public IEnumerator FireFlickersAndHoldsStillInAPause()
        {
            var flames = Painted("Forge fire");
            var fire = Object.FindObjectsByType<FireFlicker>(FindObjectsInactive.Exclude).Single(f => f.Glow.Contains(flames));
            var light = fire.GetComponent<Light>();
            var block = new MaterialPropertyBlock();
            float Glow()
            {
                flames.GetPropertyBlock(block);
                return block.GetFloat("_Intensity");
            }
            yield return rig.StandAt(44f);
            float least = float.PositiveInfinity, most = 0f;
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                least = Mathf.Min(least, light.intensity);
                most = Mathf.Max(most, light.intensity);
                Assert.AreEqual(light.intensity / fire.Intensity, Glow() / flames.sharedMaterial.GetFloat("_Intensity"), 0.001f);
            }
            Assert.Greater(most, least * 1.1f, "The fire does not flicker");
            Assert.Greater(least, 0f);
            Assert.Greater(Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude)
                .Single(p => p.name == "Forge sparks").particleCount, 0);

            PauseMenu.Instance.Open();
            yield return null;
            float held = light.intensity;
            for (int i = 0; i < 5; i++)
                yield return null;
            Assert.AreEqual(held, light.intensity);
        }

        [UnityTest]
        public IEnumerator ExitToAMissingRoomDoesNothing()
        {
            Object.FindAnyObjectByType<RoomExit>().Destination = "NoSuchRoom";
            yield return rig.StandAt(Gate - 2f);
            rig.Send(null, 1);
            yield return new WaitForSeconds(1f);
            Assert.IsNull(Interaction.Current);
            Assert.IsEmpty(Prompt);
            yield return rig.Tap(Key.F, 1);
            Assert.IsFalse(rig.Motor.Leaving);
            Assert.IsFalse(RoomTravel.Busy);
            Assert.That(rig.X, Is.InRange(Gate, 76.7f), "The end wall stops her");
            rig.Send(null, -1);
            yield return new WaitForSeconds(0.5f);
            rig.Send();
            Assert.Less(rig.X, Gate, "She can walk back");
        }

        [UnityTest]
        public IEnumerator RetrySwitchAndPauseDuringTheFadeAreSafe()
        {
            yield return rig.StandAt(Gate);
            yield return rig.Tap(Key.F);
            Assert.IsTrue(rig.Motor.Leaving, "Did not leave");
            yield return null;
            SessionControls.Retry();
            SessionControls.SwitchRoom();
            Assert.IsFalse(RoomTravel.Instance.Go(VillageRig.Village, "From the forest"), "One way at a time");
            PauseMenu.Instance.Open();
            yield return null;
            Assert.AreEqual(VillageRig.Village, rig.Scene);
            Assert.IsTrue(RoomTravel.Busy);
            for (int i = 0; i < 10; i++)
                yield return null;
            PauseMenu.Instance.Close();
            yield return rig.Arrive(VillageRig.Forest);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(FromVillageX, rig.X, 0.2f);
            yield return StaysIn(VillageRig.Forest, FromVillageX);
        }

        [UnityTest]
        public IEnumerator PauseHeldOpenThroughTheWholeFadeStillArrives()
        {
            yield return rig.StandAt(Gate);
            yield return rig.Tap(Key.F);
            Assert.IsTrue(rig.Motor.Leaving, "Did not leave");
            PauseMenu.Instance.Open();
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((rig.Scene != VillageRig.Forest || RoomTravel.Busy) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(VillageRig.Forest, rig.Scene);
            PauseMenu.Instance.Close();
            yield return rig.Arrive(VillageRig.Forest);
            yield return StaysIn(VillageRig.Forest, FromVillageX);
        }
    }
}
