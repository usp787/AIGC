using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static AIGC.Editor.CastleInterior;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds GrandHall.unity, the entrance hall: the chosen painting as the back wall, the damaged saint on the middle axis
    /// with her raised hand empty, a floor of polished marble that mirrors both, chandeliers, and dark columns that frame
    /// the picture. The way to the gate is at the left end, behind the first column, and the way to the long gallery at the
    /// right end, behind the last one. In front of the saint, the key lets the camera rise along her until she is in the
    /// picture. The stairs and the doors are painted.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in GrandHall.unity and Castle/Generated. The shared build list is preserved.
    /// </summary>
    public static class GrandHall
    {
        public const string ScenePath = Scenes + "GrandHall.unity";
        public const string FromGate = "From the gate", FromGallery = "From the gallery";

        const float Axis = 18f, SaintZ = 2.3f, WestEnd = -1.2f, EastEnd = 2f * Axis - WestEnd, SpawnX = 2.6f;
        static readonly Vector2 Limits = new(-1f, 2f * Axis + 1f);
        /// <summary>Pixels of her picture per unit. At 232 she stands 9.8 units tall with her pedestal.</summary>
        const float SaintScale = 232f;

        [MenuItem("Tools/AIGC/Castle/Rebuild entrance hall")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Castle", "Replace GrandHall.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        public static void Rebuild()
        {
            Prepare();
            var scene = NewScene();
            var room = new GameObject("GrandHall");
            var player = Course(room.transform, WestEnd, EastEnd, SpawnX);
            var view = View(room.transform, player.transform, new Color(0.02f, 0.01f, 0.012f), v =>
            {
                v.Usual = new RevealCamera.Framing(ForestEncounterBuilder.CameraDistance, 0.165f, 4.5f);
                // First close to the pedestal, then up along her, until she stands over the player from foot to hand.
                v.Through = new RevealCamera.Framing(12f, 0.1f, 3f);
                v.ThroughAt = 0.3f;
                v.Shown = new RevealCamera.Framing(19f, 0.01f, -4.5f);
                v.Focus = Axis;
                v.RevealTime = 3.4f;
                v.ReturnTime = 1.2f;
                v.Limits = Limits;
            });
            var scenery = Child(room.transform, "Scenery");
            Wall(Child(scenery, "Back wall"));
            Saint(Child(scenery, "Saint"));
            Floor(Child(scenery, "Floor"), player);
            var chandeliers = Child(scenery, "Chandeliers");
            Chandelier(chandeliers, "West chandelier", Axis - 8.6f);
            Chandelier(chandeliers, "East chandelier", Axis + 8.6f);
            Frame(Child(scenery, "Frame"), "HallPillar", 34f, Limits.x + ColumnIn, Limits.y - ColumnIn);
            Lights(Child(room.transform, "Lighting"), player.transform);

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromGate, SpawnX, 1);
            // No key: the first column hides the step.
            Exit<RoomExit>(passages, "To the great gate", WestEnd + 0.05f, WestEnd + 0.95f, "GreatGate", GreatGateRoom.FromHall, "Return to the gate", new Vector3(WestEnd - 8f, 0f, 0f)).Automatic = true;
            EastPassage(passages);
            var near = Block(passages, "Before the saint", Axis - 2.6f, Axis + 2.6f, 3f, 0f);
            near.isTrigger = true;
            var saint = near.gameObject.AddComponent<Landmark>();
            saint.Label = "Look at the saint";
            saint.View = view;
            State(room, player, Hint);
            Save(scene, ScenePath);
        }

        static readonly string Hint = $"The entrance hall. The way out is on the left, the gallery on the right. Press {Interaction.Keys} in front of the saint.";

        /// <summary>The way to the long gallery and the place where she arrives from there. No key: the last column hides the step.</summary>
        static void EastPassage(Transform passages)
        {
            Entry(passages, FromGallery, 2f * Axis - SpawnX, -1);
            Exit<RoomExit>(passages, "To the gallery", EastEnd - 0.95f, EastEnd - 0.05f, "LongGallery", LongGallery.FromHall, "Go to the gallery", new Vector3(EastEnd + 8f, 0f, 0f)).Automatic = true;
        }

        /// <summary>
        /// Opens the right end of the saved hall toward the gallery: the wall moves behind the last column, and the passage
        /// and the hint are added. Everything else in the scene stays, and a second run changes nothing.
        /// </summary>
        internal static void Connect()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var room = Object.FindAnyObjectByType<CombatRoom>() ?? throw new InvalidOperationException($"{ScenePath} has no CombatRoom.");
            var passages = room.transform.Find("Passages");
            if (passages.Find("To the gallery"))
                return;
            var wall = room.transform.Find("Course/East wall");
            wall.position = new Vector3(EastEnd + 0.5f, wall.position.y, 0f);
            EastPassage(passages);
            room.TrainingHint = Hint;
            EditorUtility.SetDirty(room);
            EditorSceneManager.MarkSceneDirty(scene);
            Save(scene, ScenePath);
        }

        // ------------------------------------------------------------------------------------------------------------

        static void Wall(Transform root)
        {
            var wall = Painted("Hall wall", "HallWall", 10, new Color(0.86f, 0.82f, 0.82f), new Color(0.80f, 0.74f, 0.74f), new Vector2(0f, 13f), "HallWallRelief");
            wall.SetFloat("_Relief", 0.5f);
            wall.SetFloat("_LampShare", 0.34f);
            wall.SetFloat("_LampKnee", 0.9f);
            wall.SetColor("_OwnLight", new Color(1.5f, 1.2f, 0.8f));
            wall.SetFloat("_Boost", 0.22f);
            wall.SetFloat("_BoostStart", 0.55f);
            Keep(wall);
            Standing(root, "Hall wall", wall, "HallWall", Axis, WallZ);

            // Three flames to a candelabrum. Their light plays on the wall.
            var halo = Halo("Candle glow", 0.7f, 3f, 12);
            var m = Of("HallWall");
            for (int i = 0; i < m.points.Length; i += 2)
            {
                var at = new Vector3(Axis + (m.points[i] - m.axis) / m.scale, (m.bottom - m.points[i + 1]) / m.scale, WallZ - 0.06f);
                var glow = Glow(root, "Candle glow", halo, at, new Vector2(3.4f, 3f), Candle);
                var light = Lamp(root, "Candelabrum", at + new Vector3(0f, 0.1f, -0.75f), Candle, 2.6f, 4.5f);
                Flicker(light, 0.22f, 4.2f, glow);
            }
        }

        static void Saint(Transform root)
        {
            // Warm from the candles below, and lighter toward the raised hand, where the beam falls.
            var stone = Painted("Saint", "Saint", 20, new Color(0.70f, 0.58f, 0.54f), new Color(0.86f, 0.76f, 0.68f), new Vector2(1.5f, 9.5f), "SaintRelief");
            stone.SetFloat("_Relief", 0.9f);
            stone.SetFloat("_LampShare", 0.42f);
            stone.SetFloat("_LampKnee", 0.6f);
            stone.SetColor("_OwnLight", new Color(1.4f, 0.7f, 0.12f));
            stone.SetVector("_Sun", new Vector4(Axis - 6f, 22f, 40f));
            stone.SetColor("_RimColor", new Color(0.9f, 0.52f, 0.22f));
            stone.SetFloat("_RimWidth", 5f);
            stone.SetVector("_RimReach", new Vector4(20f, 0.5f));
            Keep(stone);
            Standing(root, "Saint", stone, "Saint", Axis, SaintZ, SaintScale, 0f, true);

            var beam = Shaded("Hall beam", "AIGC/Stage Beam");
            beam.SetColor("_Color", new Color(1f, 0.68f, 0.36f));
            beam.SetFloat("_Intensity", 0.15f);
            beam.SetFloat("_Soft", 1.2f);
            beam.SetFloat("_Dust", 0.5f);
            Keep(beam);
            var cards = new AstraMesh();
            const int rows = 10;
            int k;
            // From high on the left down over her. Behind the lane, so it never lies over the player.
            foreach (var (foot, upper, wide, narrow, strength, z) in new[] { (0.5f, -4.2f, 6.4f, 2.6f, 1f, SaintZ - 0.5f), (-0.9f, -4.9f, 2.6f, 1.0f, 0.8f, SaintZ - 0.7f), (1.6f, -3.0f, 2.0f, 0.8f, 0.7f, SaintZ - 0.6f) })
            {
                for (int i = 0; i <= rows; i++)
                {
                    float t = i / (float)rows, y = 15f * (1f - t), x = Axis + Mathf.Lerp(upper, foot, t), w = Mathf.Lerp(narrow, wide, t) * 0.5f;
                    var tint = new Color(1f, 1f, 1f, strength * RigMath.Ease(y / 3f));
                    k = cards.Point(new Vector3(x - w, y, z), 0f, t, tint);
                    cards.Point(new Vector3(x + w, y, z), 1f, t, tint);
                    if (i > 0)
                        cards.Quad(k - 2, k, k + 1, k - 1);
                }
            }
            cards.Save(root, "Hall beam", beam, false, Output).receiveShadows = false;
            Specks(root, "Dust", Halo("Hall dust", 1.5f, 1.4f, 0), new Vector3(Axis - 0.6f, 5.5f, SaintZ - 0.9f), new Vector3(6.5f, 9f, 1.4f), 110, 4401, new Color(1f, 0.78f, 0.46f, 0.55f),
                new Vector2(0.025f, 0.055f), new Vector2(6f, 10f), new Vector3(0.04f, -0.03f, 0f), 0.13f);
        }

        /// <summary>The soft darkness around the foot of the pedestal.</summary>
        static float UnderSaint(float x, float z)
        {
            float across = Mathf.Max(0f, Mathf.Abs(x - Axis) - 1.8f) / 0.9f, away = Mathf.Max(0f, Mathf.Abs(z - SaintZ - 0.2f) - 0.2f) / 0.8f;
            return 1f - 0.75f * Mathf.Exp(-across * across - away * away);
        }

        static void Floor(Transform root, GameObject player)
        {
            var bodies = new[] { player.GetComponent<Health>() };
            var floor = Ground(root, "Marble floor", Marble("Hall marble", "HallFloor", new Vector2(SaintZ, WallZ)), Axis - 24f, Axis + 24f, Rows, 1f, new Vector2(6.4f, 6.4f), 0f, (x, z) =>
            {
                // Also darker at both ends.
                float end = RigMath.Ease(Mathf.InverseLerp(21f, 12f, Mathf.Abs(x - Axis)));
                float v = 1.5f * Lane(z) * Mathf.Lerp(0.4f, 1f, end) * UnderSaint(x, z);
                return new Color(v, v, v, Mathf.Lerp(0.4f, 1f, end));
            });
            floor.gameObject.AddComponent<AstraGrounding>().Bodies = bodies;

            // From the entrance to her feet. The border lies along both sides.
            var runner = new AstraMesh();
            float[] along = { SaintZ - 0.1f, SaintZ - 0.6f, SaintZ - 1.2f, 0f, -1.2f, -2.5f, -4f, -6f, -8f, -11f };
            const float half = 1.7f;
            for (int i = 0; i < along.Length; i++)
            {
                float v = Mathf.Lerp(1f, 0.4f, RigMath.Ease(Mathf.InverseLerp(-2f, -9f, along[i]))) * UnderSaint(Axis, along[i]);
                int k = runner.Point(new Vector3(Axis - half, 0.012f, along[i]), along[i] / (2f * half), 1f, new Color(v, v, v));
                runner.Point(new Vector3(Axis + half, 0.012f, along[i]), along[i] / (2f * half), 0f, new Color(v, v, v));
                if (i > 0)
                    runner.Quad(k - 2, k - 1, k + 1, k);
            }
            var carpet = runner.Save(root, "Carpet", Cloth(), false, Output);
            carpet.gameObject.AddComponent<AstraGrounding>().Bodies = bodies;
        }

        static void Lights(Transform root, Transform player)
        {
            Ambient(new Color(0.30f, 0.20f, 0.17f), new Color(0.34f, 0.19f, 0.14f), new Color(0.13f, 0.06f, 0.05f));
            var fill = Fill(root, new Color(1f, 0.74f, 0.50f), 0.55f);
            foreach (float x in new[] { 4.5f, Axis, 2f * Axis - 4.5f })
                Lamp(root, "Candlelight on the lane", new Vector3(x, 4.2f, -0.8f), Candle, 7f, 9f);
            var beam = Spot(root, "Light on the saint", new Vector3(Axis - 5f, 14.5f, -6f), new Vector3(Axis, 6.2f, SaintZ), new Color(1f, 0.83f, 0.60f), 300f, 34f, 26f);
            beam.shadows = LightShadows.Soft;
            beam.shadowStrength = 0.8f;
            Tone(root, player, fill, new Color(1.02f, 0.88f, 0.76f), new Color(0.34f, 0.17f, 0.05f));
            HallAir(root);
        }
    }
}
