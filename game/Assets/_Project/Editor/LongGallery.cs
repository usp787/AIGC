using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static AIGC.Editor.CastleInterior;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds LongGallery.unity, three screens between the entrance hall and the chapel: eight bays of one painting with a
    /// tall window each. The panes are cut out, and the burning sky stands right behind them, so nothing slides against the
    /// wall when the camera catches up. Its light falls through the windows onto the runner in the colours that the sky has
    /// there. Suits of armour stand in the niches. The one in the middle is empty.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in LongGallery.unity and Castle/Generated. The shared build list is preserved.
    /// </summary>
    public static class LongGallery
    {
        public const string ScenePath = Scenes + "LongGallery.unity";
        public const string FromHall = "From the entrance hall", FromChapel = "From the chapel";

        // Start tuning here. A bay has a window in its middle and half a niche at both ends.
        const float Bay = 6.5f, Middle = 26.5f, WestEnd = -1.2f, EastEnd = 2f * Middle - WestEnd, SpawnX = 2.6f;
        static readonly Vector2 Limits = new(-1f, 2f * Middle + 1f);
        /// <summary>Niches and windows from left to right. The first and the last niche lie behind the columns that frame the room.</summary>
        static readonly float[] Niches = Enumerable.Range(-4, 9).Select(i => Middle + i * Bay).ToArray();
        static readonly float[] Windows = Enumerable.Range(-4, 8).Select(i => Middle + (i + 0.5f) * Bay).ToArray();
        /// <summary>The niche that waits for its armour.</summary>
        const int EmptyNiche = 4;
        const float ArmourHeight = 1.86f;
        /// <summary>Left, bottom, width and height of one picture of the sky.</summary>
        static readonly Vector4 SkyArea = new(-14f, -3.3f, 29.5f, 12.6f);
        /// <summary>Shift of the light per metre toward the camera.</summary>
        static readonly Vector2 Way = new(0.24f, -0.95f);
        static readonly Color Ember = new(1f, 0.40f, 0.16f);

        [MenuItem("Tools/AIGC/Castle/Rebuild long gallery")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Castle", "Replace LongGallery.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        /// <summary>Seeds the gallery and the chapel and opens the hall toward them.</summary>
        public static void Install()
        {
            Rebuild();
            CastleChapel.Rebuild();
            GrandHall.Connect();
        }

        public static void Rebuild()
        {
            Prepare();
            var scene = NewScene();
            var room = new GameObject("LongGallery");
            var player = Course(room.transform, WestEnd, EastEnd, SpawnX);
            View(room.transform, player.transform, new Color(0.02f, 0.01f, 0.012f), v =>
            {
                v.Usual = new RevealCamera.Framing(ForestEncounterBuilder.CameraDistance, 0.165f, 4.5f);
                // Nothing in here asks for another picture.
                v.Shown = v.Usual;
                v.Focus = Middle;
                v.Limits = Limits;
            });
            var scenery = Child(room.transform, "Scenery");
            Outside(Child(scenery, "Outside"));
            Wall(Child(scenery, "Back wall"));
            Armour(Child(scenery, "Armour"));
            Floor(Child(scenery, "Floor"), player);
            Candles(Child(scenery, "Candles"));
            Frame(Child(scenery, "Frame"), "HallPillar", 34f, Limits.x + ColumnIn, Limits.y - ColumnIn);
            Lights(Child(room.transform, "Lighting"), player.transform);

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromHall, SpawnX, 1);
            Entry(passages, FromChapel, 2f * Middle - SpawnX, -1);
            // No key: the columns hide the step.
            Exit<RoomExit>(passages, "To the entrance hall", WestEnd + 0.05f, WestEnd + 0.95f, "GrandHall", GrandHall.FromGallery, "Return to the hall", new Vector3(WestEnd - 8f, 0f, 0f)).Automatic = true;
            Exit<RoomExit>(passages, "To the chapel", EastEnd - 0.95f, EastEnd - 0.05f, "CastleChapel", CastleChapel.FromGallery, "Go to the chapel", new Vector3(EastEnd + 8f, 0f, 0f)).Automatic = true;
            State(room, player, "The long gallery. The hall is on the left, the chapel on the right.");
            Save(scene, ScenePath);
        }

        // ------------------------------------------------------------------------------------------------------------

        /// <summary>The sky and the other towers of the castle, flat against the back of the wall.</summary>
        static void Outside(Transform root)
        {
            var sky = Sky("Gallery sky", new Color(0.24f, 0.08f, 0.38f), new Vector2(0.30f, 0.46f));
            sky.SetFloat("_Brightness", 1.1f);
            Keep(sky);
            const float widths = 2.8f;
            // Nothing of it below the floor: it would shine through the soft edges of what stands in front of it.
            float cut = -SkyArea.y / SkyArea.w;
            Sheet(root, "Gallery sky", sky, SkyArea.x, SkyArea.x + SkyArea.z * widths, 0f, SkyArea.y + SkyArea.w, WallZ + 0.5f, new Rect(0f, cut, widths, 1f - cut));

            var towers = Painted("Gallery towers", "CastleTowers", 2, new Color(0.62f, 0.26f, 0.80f), new Color(0.46f, 0.20f, 0.56f), new Vector2(1f, 5f), "CastleTowersRelief");
            towers.SetColor("_OwnLight", new Color(2.4f, 1.2f, 0.4f));
            Rim(towers, new Vector4(Middle, 9f, 60f), new Color(1.3f, 0.36f, 0.08f), 2.5f);
            Keep(towers);
            // The picture is cut on its left, so every second one is mirrored and continues it.
            const float width = 9f, height = width * 1109f / 1083f, foot = -3.9f;
            for (int i = 0; i < 8; i++)
            {
                float x = -4f + i * (width - 0.1f);
                Sheet(root, i % 2 == 0 ? "Gallery towers" : "Gallery towers mirrored", towers, x - width / 2f, x + width / 2f, 0f, foot + height, WallZ + 0.45f,
                    i % 2 == 0 ? new Rect(0f, -foot / height, 1f, 1f + foot / height) : new Rect(1f, -foot / height, -1f, 1f + foot / height));
            }
        }

        static void Wall(Transform root)
        {
            var wall = Painted("Gallery wall", "GalleryWall", 10, new Color(0.84f, 0.76f, 0.76f), new Color(0.86f, 0.76f, 0.74f), new Vector2(0f, 10f), "GalleryWallRelief");
            wall.SetFloat("_Relief", 0.6f);
            wall.SetFloat("_LampShare", 0.40f);
            wall.SetFloat("_LampKnee", 0.8f);
            // The crimson of the curtains, where the sky shines through them.
            wall.SetColor("_OwnLight", new Color(2.6f, 1.1f, 0.8f));
            wall.SetFloat("_Boost", 0.30f);
            wall.SetFloat("_BoostStart", 0.5f);
            Rim(wall, new Vector4(Middle, 8f, 60f), new Color(1.3f, 0.36f, 0.10f), 5f);
            Keep(wall);
            // The picture is four bays wide and starts in the middle of a niche.
            var m = Of("GalleryWall");
            const int before = 6, pictures = 3;
            float left = Middle - before * Bay;
            Sheet(root, "Gallery wall", wall, left, left + pictures * 4f * Bay, 0f, m.Height / m.scale, WallZ, new Rect(0f, 0f, pictures, 1f));

            // Light on the folds beside every window.
            foreach (float x in Windows)
                Lamp(root, "Light around the window", new Vector3(x, 4.6f, WallZ - 1.1f), Ember, 5f, 4.2f);
        }

        /// <summary>On the plinths of the niches, all but one.</summary>
        static void Armour(Transform root)
        {
            var steel = Painted("Armour", "Armour", 12, new Color(0.38f, 0.30f, 0.33f), new Color(0.56f, 0.44f, 0.43f), new Vector2(1.8f, 3.7f), "ArmourRelief");
            steel.SetFloat("_Relief", 1.4f);
            steel.SetFloat("_LampShare", 1f);
            steel.SetFloat("_LampKnee", 0.7f);
            Keep(steel);
            var m = Of("Armour");
            var wall = Of("GalleryWall");
            float unit = m.half / ArmourHeight, plinth = (wall.foot - wall.points[1]) / wall.scale;
            float bottom = plinth + (m.foot - m.bottom) / unit, top = plinth + (m.foot - m.top) / unit;
            for (int i = 1; i < Niches.Length - 1; i++)
            {
                if (i == EmptyNiche)
                    continue;
                // The halberds point away from the empty niche.
                bool mirrored = i < EmptyNiche;
                float left = (mirrored ? m.axis - m.right : m.left - m.axis) / unit, right = (mirrored ? m.axis - m.left : m.right - m.axis) / unit;
                Sheet(root, mirrored ? "Armour mirrored" : "Armour", steel, Niches[i] + left, Niches[i] + right, bottom, top, WallZ - 0.04f, mirrored ? new Rect(1f, 0f, -1f, 1f) : null);
            }
        }

        static void Floor(Transform root, GameObject player)
        {
            var bodies = new[] { player.GetComponent<Health>() };
            var marble = Marble("Gallery marble", "HallFloor", new Vector2(CandlesZ, WallZ));
            var floor = Ground(root, "Gallery floor", marble, Limits.x - 14f, Limits.y + 14f, Rows, 1f, new Vector2(6.4f, 6.4f), 0f, (_, z) =>
            {
                float v = 1.5f * Lane(z);
                return new Color(v, v, v, 1f);
            });
            floor.gameObject.AddComponent<AstraGrounding>().Bodies = bodies;

            // The runner lies along the lane from one end to the other.
            const float half = 1.35f, step = 2f;
            var runner = new AstraMesh();
            int columns = Mathf.CeilToInt((Limits.y - Limits.x + 28f) / step) + 1;
            for (int i = 0; i < columns; i++)
            {
                float x = Limits.x - 14f + i * step;
                int k = runner.Point(new Vector3(x, 0.012f, -half), x / (2f * half), 0f, Color.white);
                runner.Point(new Vector3(x, 0.012f, half), x / (2f * half), 1f, Color.white);
                if (i > 0)
                    runner.Quad(k - 2, k - 1, k + 1, k);
            }
            var carpet = runner.Save(root, "Runner", Cloth(), false, Output);
            carpet.gameObject.AddComponent<AstraGrounding>().Bodies = bodies;

            CastLight(root, "Gallery light", new Vector2(Limits.x - 5f, Limits.y + 5f), 8.2f, new Vector2(-3.4f, WallZ - 0.2f), 10, new Vector3(8f, 0.10f, 0.62f), new Color(1f, 0.56f, 0.62f), light =>
            {
                var m = Of("GalleryWall");
                float high = m.Height / m.scale * 0.5f;
                light.SetTexture("_Picture", Picture("GalleryLight"));
                light.SetVector("_Window", new Vector4(Windows[0], high, Bay / 2f, high));
                light.SetVector("_Way", new Vector4(Way.x, Way.y, WallZ));
                light.SetColor("_Colour", new Color(1f, 0.92f, 0.95f));
                light.SetFloat("_Fall", 0.05f);
                light.SetFloat("_Pure", 1.15f);
                light.SetTexture("_HeatMap", Picture("SkyHeat"));
                light.SetTexture("_Palette", Picture("SkyPalette"));
                light.SetVector("_SkyArea", SkyArea);
                light.SetFloat("_Sky", 1f);
                light.EnableKeyword("_SKY");
            });
        }

        const float CandlesZ = 2.8f;

        /// <summary>Chandeliers and pairs of candelabra take turns from niche to niche.</summary>
        static void Candles(Transform root)
        {
            for (int i = 1; i < Niches.Length - 1; i++)
            {
                if (i % 2 == 0)
                {
                    Chandelier(root, "Chandelier", Niches[i]);
                    continue;
                }
                // In front of the columns beside the niche.
                foreach (int side in new[] { -1, 1 })
                    Candelabrum(root, "Candelabrum", Niches[i] + side * 1.2f, CandlesZ, 2.05f, 5f);
            }
        }

        static void Lights(Transform root, Transform player)
        {
            Ambient(new Color(0.30f, 0.17f, 0.20f), new Color(0.32f, 0.15f, 0.16f), new Color(0.13f, 0.05f, 0.06f));
            var fill = Fill(root, new Color(1f, 0.70f, 0.52f), 0.5f);
            Vector3 way = new(Way.x, Way.y, -1f);
            foreach (float x in Windows)
            {
                // From the middle of the panes to where their light meets the runner.
                var from = new Vector3(x, 4.6f, WallZ - 0.3f);
                Spot(root, "Light through the window", from, from + way * 4.8f, Ember, 85f, 40f, 11f);
            }
            // The next rooms announce themselves: gold from the hall, violet from the chapel.
            Lamp(root, "Light from the hall", new Vector3(WestEnd + 0.4f, 2.4f, 0.6f), Candle, 9f, 7f);
            Lamp(root, "Light from the chapel", new Vector3(EastEnd - 0.4f, 2.4f, 0.6f), new Color(0.62f, 0.20f, 1f), 30f, 9f);

            // She is lit where the light of a window crosses the lane.
            var sky = Child(root, "Direction of the light").gameObject.AddComponent<Light>();
            sky.type = LightType.Directional;
            sky.transform.rotation = Quaternion.LookRotation(way);
            sky.enabled = false;
            var stage = Tone(root, player, sky, new Color(1.08f, 0.88f, 0.78f), new Color(1.1f, 0.34f, 0.08f));
            stage.Shade = new Color(0.84f, 0.70f, 0.66f);
            stage.SkylineZ = WallZ;
            stage.Left = Limits.x - 8f;
            stage.Softness = 3f;
            const float sill = 1.2f, closed = 14f, halfPane = 1.05f;
            stage.Skyline = Enumerable.Range(0, Mathf.CeilToInt((Limits.y - Limits.x + 16f) / stage.Step) + 1)
                .Select(i => Windows.Any(w => Mathf.Abs(stage.Left + i * stage.Step - w) < halfPane) ? sill : closed).ToArray();
            HallAir(root);
            Specks(root, "Dust", Halo("Hall dust", 1.5f, 1.4f, 0), new Vector3(Middle, 3.2f, 0.9f), new Vector3(2f * Middle + 6f, 6f, 5f), 260, 5203, new Color(1f, 0.52f, 0.30f, 0.6f),
                new Vector2(0.02f, 0.05f), new Vector2(6f, 10f), new Vector3(0.05f, -0.03f, 0f), 0.14f);
        }
    }
}
