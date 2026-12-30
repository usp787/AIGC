using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds GrandHall.unity, the entrance hall: the chosen painting as the back wall, the damaged saint on the middle axis
    /// with her raised hand empty, a floor of polished marble that mirrors both, chandeliers, and dark columns that frame
    /// the picture. The way in and out is at the left end, behind the first column. In front of the saint, the key lets the
    /// camera rise along her until she is in the picture.
    /// The stairs, the gallery and the doors are painted. They show where later rooms lead.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in GrandHall.unity and Castle/Generated. The shared build list is preserved.
    /// </summary>
    public static class GrandHall
    {
        public const string ScenePath = Scenes + "GrandHall.unity";
        public const string FromGate = "From the gate";

        const float Axis = 18f, WallZ = 5f, SaintZ = 2.3f, WestEnd = -1.2f, EastEnd = 34.2f, SpawnX = 2.6f;
        /// <summary>Distance of the columns in the foreground from the middle.</summary>
        const float ColumnX = 14.7f;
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
                v.Limits = new Vector2(-1f, 2f * Axis + 1f);
            });
            var scenery = Child(room.transform, "Scenery");
            Wall(Child(scenery, "Back wall"));
            Saint(Child(scenery, "Saint"));
            Floor(Child(scenery, "Floor"), player);
            Chandeliers(Child(scenery, "Chandeliers"));
            Frame(Child(scenery, "Frame"));
            Lights(Child(room.transform, "Lighting"), player.transform);

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromGate, SpawnX, 1);
            // No key: the first column hides the step.
            Exit<RoomExit>(passages, "To the great gate", WestEnd + 0.05f, WestEnd + 0.95f, "GreatGate", GreatGateRoom.FromHall, "Return to the gate", new Vector3(WestEnd - 8f, 0f, 0f)).Automatic = true;
            var near = Block(passages, "Before the saint", Axis - 2.6f, Axis + 2.6f, 3f, 0f);
            near.isTrigger = true;
            var saint = near.gameObject.AddComponent<Landmark>();
            saint.Label = "Look at the saint";
            saint.View = view;
            State(room, player, $"The entrance hall. The way out is on the left. Press {Interaction.Keys} in front of the saint.");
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

        /// <summary>The polished floor. The planes are the depth of the thing in front of the wall, and of the wall.</summary>
        static Material Marble(string name, Vector2 planes)
        {
            var marble = Shaded(name, "AIGC/Castle Floor");
            marble.SetTexture("_BaseMap", Picture("HallFloor"));
            marble.SetTexture("_ReliefMap", Picture("HallFloorRelief"));
            marble.SetColor("_BaseColor", Color.white);
            marble.SetFloat("_Relief", 0f);
            marble.SetFloat("_Smoothness", 0.72f);
            marble.SetFloat("_Contact", 0.8f);
            marble.SetFloat("_Mirror", 0.62f);
            marble.SetColor("_MirrorTint", new Color(1f, 0.90f, 0.86f));
            marble.SetColor("_MirrorRest", new Color(0.05f, 0.022f, 0.02f));
            marble.SetVector("_Planes", planes);
            marble.SetFloat("_Blur", 0.0026f);
            marble.SetFloat("_Fade", 11f);
            marble.DisableKeyword("_PUDDLES");
            marble.SetFloat("_Puddles", 0f);
            Keep(marble);
            return marble;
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
            float[] rows = { WallZ + 0.3f, 4f, 3.1f, 2.7f, 2.3f, 1.8f, 1.2f, 0.6f, 0f, -1f, -2f, -3f, -4.5f, -6f, -8f, -10f };
            var floor = Ground(root, "Marble floor", Marble("Hall marble", new Vector2(SaintZ, WallZ)), Axis - 24f, Axis + 24f, rows, 1f, new Vector2(6.4f, 6.4f), 0f, (x, z) =>
            {
                // Darker at the wall, toward the camera and at both ends.
                float lane = z > 1f ? Mathf.Lerp(1f, 0.6f, (z - 1f) / 4f) : Mathf.Lerp(1f, 0.35f, RigMath.Ease(Mathf.InverseLerp(-2f, -9f, z)));
                float end = RigMath.Ease(Mathf.InverseLerp(21f, 12f, Mathf.Abs(x - Axis)));
                float v = 1.5f * lane * Mathf.Lerp(0.4f, 1f, end) * UnderSaint(x, z);
                return new Color(v, v, v, Mathf.Lerp(0.4f, 1f, end));
            });
            floor.gameObject.AddComponent<AstraGrounding>().Bodies = bodies;

            // From the entrance to her feet. The border lies along both sides.
            var cloth = Shaded("Hall carpet", "AIGC/Village Street");
            cloth.SetTexture("_BaseMap", Picture("Carpet"));
            cloth.SetColor("_BaseColor", new Color(1.5f, 1.25f, 1.2f));
            cloth.SetFloat("_Relief", 0f);
            cloth.SetFloat("_Smoothness", 0.05f);
            cloth.SetFloat("_Earth", 0.05f);
            cloth.SetFloat("_Contact", 0.75f);
            cloth.SetFloat("_Wear", 0f);
            Keep(cloth);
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
            var carpet = runner.Save(root, "Carpet", cloth, false, Output);
            carpet.gameObject.AddComponent<AstraGrounding>().Bodies = bodies;
        }

        static void Chandeliers(Transform root)
        {
            var gold = Painted("Chandelier", "Chandelier", 30, new Color(0.52f, 0.42f, 0.36f), new Color(0.40f, 0.31f, 0.27f), new Vector2(7f, 12f));
            gold.SetFloat("_LampShare", 0.25f);
            gold.SetFloat("_Boost", 0.4f);
            gold.SetFloat("_BoostStart", 0.75f);
            Keep(gold);
            var m = Of("Chandelier");
            var halo = Halo("Chandelier glow", 0.34f, 2.2f, 31);
            var flame = Halo("Flame", 2.6f, 1.5f, 32);
            const float unit = 168f, foot = 7.1f, z = 0.9f;
            foreach (int side in new[] { -1, 1 })
            {
                float x = Axis + side * 8.6f;
                var hanging = Child(root, side < 0 ? "West chandelier" : "East chandelier");
                Standing(hanging, "Chandelier", gold, "Chandelier", x, z, unit, foot);
                var glows = Enumerable.Range(0, m.points.Length / 2).SelectMany(i =>
                {
                    var at = new Vector3(x + (m.points[i * 2] - m.axis) / unit, foot + (m.bottom - m.points[i * 2 + 1]) / unit + 0.05f, z - 0.03f);
                    return new Renderer[]
                    {
                        Glow(hanging, "Chandelier glow", halo, at, Vector2.one * 0.95f, Candle),
                        Glow(hanging, "Flame", flame, at + Vector3.up * 0.04f, new Vector2(0.075f, 0.21f), new Color(1f, 0.72f, 0.34f)),
                    };
                }).ToArray();
                var light = Lamp(hanging, "Chandelier light", new Vector3(x, foot + 1.4f, z - 0.5f), Candle, 26f, 13f);
                Flicker(light, 0.12f, 3.6f, glows);
            }
        }

        /// <summary>Columns close to the camera, like the sides of a stage. They come into the picture at both ends of the walk.</summary>
        static void Frame(Transform root)
        {
            var dark = Painted("Frame columns", "HallPillar", 40, new Color(0.62f, 0.52f, 0.50f), new Color(0.78f, 0.66f, 0.60f), new Vector2(0f, 9f));
            dark.SetFloat("_LampShare", 0.15f);
            Keep(dark);
            // So close that their feet and heads lie outside the picture.
            foreach (float x in new[] { Axis - ColumnX, Axis + ColumnX })
                Standing(root, "Frame columns", dark, "HallPillar", x, -8f, 34f);
        }

        static void Lights(Transform root, Transform player)
        {
            Ambient(new Color(0.30f, 0.20f, 0.17f), new Color(0.34f, 0.19f, 0.14f), new Color(0.13f, 0.06f, 0.05f));
            // A weak light from the front keeps the bodies readable between the lamps.
            var fill = Child(root, "Fill").gameObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(1f, 0.74f, 0.50f);
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.Soft;
            fill.shadowStrength = 0.7f;
            fill.lightmapBakeType = LightmapBakeType.Realtime;
            fill.transform.rotation = Quaternion.Euler(58f, 160f, 0f);
            foreach (float x in new[] { 4.5f, Axis, 2f * Axis - 4.5f })
                Lamp(root, "Candlelight on the lane", new Vector3(x, 4.2f, -0.8f), Candle, 7f, 9f);
            var beam = Spot(root, "Light on the saint", new Vector3(Axis - 5f, 14.5f, -6f), new Vector3(Axis, 6.2f, SaintZ), new Color(1f, 0.83f, 0.60f), 300f, 34f, 26f);
            beam.shadows = LightShadows.Soft;
            beam.shadowStrength = 0.8f;
            Tone(root, player, fill, new Color(1.02f, 0.88f, 0.76f), new Color(0.34f, 0.17f, 0.05f));
            Volume(root, "HallVolume", profile =>
            {
                var bloom = Effect<Bloom>(profile);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.7f);
                bloom.scatter.Override(0.7f);
                var color = Effect<ColorAdjustments>(profile);
                color.postExposure.Override(0.12f);
                color.contrast.Override(12f);
                color.saturation.Override(6f);
                var vignette = Effect<Vignette>(profile);
                vignette.intensity.Override(0.36f);
                vignette.smoothness.Override(0.5f);
            });
        }
    }
}
