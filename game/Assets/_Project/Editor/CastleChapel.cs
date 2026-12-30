using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AIGC.Editor.CastleInterior;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds CastleChapel.unity, the last room of the castle for now: one and a half screens of dark stone under a round
    /// window of nearly seven units. Its glass shines by itself, the fire behind it turns slowly, and it throws its picture
    /// onto the black floor, through the dust and onto whoever stands there. In front of the altar, the key lets the camera
    /// rise to the window, and the light swells. The way back is at the left end.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in CastleChapel.unity and Castle/Generated. The shared build list is preserved.
    /// </summary>
    public static class CastleChapel
    {
        public const string ScenePath = Scenes + "CastleChapel.unity";
        public const string FromGallery = "From the gallery";

        // Start tuning here. The scene keeps the camera values on "Side camera" and the light on "Scenery/Window".
        const float Axis = 13f, WestEnd = -1.2f, EastEnd = 2f * Axis - WestEnd, SpawnX = 2.6f, CandlesZ = 3.1f;
        static readonly Vector2 Limits = new(-1f, 2f * Axis + 1f);
        /// <summary>Metres that the light sinks per metre toward the camera.</summary>
        const float Fall = 1f;

        [MenuItem("Tools/AIGC/Castle/Rebuild chapel")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Castle", "Replace CastleChapel.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        public static void Rebuild()
        {
            Prepare();
            var scene = NewScene();
            var room = new GameObject("CastleChapel");
            var player = Course(room.transform, WestEnd, EastEnd, SpawnX);
            var view = View(room.transform, player.transform, new Color(0.008f, 0.008f, 0.02f), v =>
            {
                v.Usual = new RevealCamera.Framing(ForestEncounterBuilder.CameraDistance, 0.15f, 4f);
                // From the altar up to the window, a little closer than usual, with her small at the lower edge.
                v.Through = new RevealCamera.Framing(12f, 0.1f, 3f);
                v.ThroughAt = 0.3f;
                v.Shown = new RevealCamera.Framing(17f, 0.05f, -3.5f);
                v.Focus = Axis;
                v.RevealTime = 3.6f;
                v.ReturnTime = 1.2f;
                v.Limits = Limits;
            });
            var scenery = Child(room.transform, "Scenery");
            Wall(Child(scenery, "Back wall"));
            Floor(Child(scenery, "Floor"), player);
            Window(Child(scenery, "Window"), view);
            var candles = Child(scenery, "Candles");
            // In front of the columns on both sides of the altar and of the organ.
            foreach (float x in new[] { -9.6f, -4.25f, 4.25f, 9.6f })
                Candelabrum(candles, x < 0f ? "West candelabrum" : "East candelabrum", Axis + x, CandlesZ, 2.3f, 9f);
            Frame(Child(scenery, "Frame"), "ChapelPillar", 80f, Limits.x + ColumnIn, Limits.y - ColumnIn);
            Lights(Child(room.transform, "Lighting"), player.transform);

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromGallery, SpawnX, 1);
            // No key: the first pier hides the step.
            Exit<RoomExit>(passages, "To the gallery", WestEnd + 0.05f, WestEnd + 0.95f, "LongGallery", LongGallery.FromChapel, "Return to the gallery", new Vector3(WestEnd - 8f, 0f, 0f)).Automatic = true;
            var near = Block(passages, "Before the altar", Axis - 2.6f, Axis + 2.6f, 3f, 0f);
            near.isTrigger = true;
            var window = near.gameObject.AddComponent<Landmark>();
            window.Label = "Look at the window";
            window.View = view;
            State(room, player, $"The castle chapel. Press {Interaction.Keys} under the window. The way back is on the left.");
            Save(scene, ScenePath);
        }

        // ------------------------------------------------------------------------------------------------------------

        static void Wall(Transform root)
        {
            var wall = Painted("Chapel wall", "ChapelWall", 10, new Color(0.86f, 0.86f, 1.18f), new Color(0.74f, 0.72f, 1.10f), new Vector2(0f, 10f), "ChapelWallRelief");
            wall.SetFloat("_Relief", 0.8f);
            wall.SetFloat("_LampShare", 0.6f);
            wall.SetFloat("_LampKnee", 0.6f);
            wall.SetColor("_OwnLight", new Color(1.6f, 1.2f, 0.7f));
            wall.SetFloat("_Boost", 0.25f);
            wall.SetFloat("_BoostStart", 0.5f);
            Keep(wall);
            Standing(root, "Chapel wall", wall, "ChapelWall", Axis, WallZ);

            // Two rows of candles on the ledge under the window.
            var m = Of("ChapelWall");
            var halo = Halo("Ledge candle", 0.5f, 2.4f, 16);
            var flames = Enumerable.Range(0, m.points.Length / 2)
                .Select(i => new Vector3(Axis + (m.points[i * 2] - m.axis) / m.scale, (m.foot - m.points[i * 2 + 1]) / m.scale, WallZ - 0.08f)).ToArray();
            foreach (int side in new[] { -1, 1 })
            {
                var row = flames.Where(f => (f.x - Axis) * side > 0f).ToArray();
                var glows = row.Select(at => (Renderer)Glow(root, "Candle glow", halo, at, new Vector2(1.05f, 1.05f), Candle)).ToArray();
                var light = Lamp(root, "Ledge candles", new Vector3(row.Average(f => f.x), row[0].y + 0.1f, WallZ - 0.8f), Candle, 3.4f, 4f);
                Flicker(light, 0.18f, 4f, glows);
            }
        }

        static void Window(Transform root, RevealCamera view)
        {
            var m = Of("RoseWindow");
            var stone = Of("ChapelWall");
            float radius = m.Width / 2f / m.scale, height = (stone.foot - (m.top + m.bottom) / 2f) / m.scale;
            var glass = Shaded("Rose window", "AIGC/Stained Glass");
            glass.SetTexture("_BaseMap", Picture("RoseWindow"));
            glass.SetColor("_Tint", new Color(1.12f, 0.80f, 1f));
            glass.SetFloat("_Light", 1.5f);
            glass.SetFloat("_Hot", 0.9f);
            glass.SetFloat("_Gold", 0.58f);
            glass.SetFloat("_Most", 1.4f);
            glass.SetFloat("_Pure", 1.25f);
            glass.SetFloat("_Speed", 0.15f);
            glass.SetFloat("_Depth", 0.8f);
            glass.renderQueue = (int)RenderQueue.AlphaTest + 14;
            Keep(glass);
            var window = Sheet(root, "Rose window", glass, Axis - radius, Axis + radius, height - radius, height + radius, WallZ - 0.03f);

            var cast = CastLight(root, "Rose light", new Vector2(Axis - radius - 1.4f, Axis + radius + 1.4f), height + radius, new Vector2(WallZ - (height + radius) / Fall - 0.6f, WallZ - 0.2f), 14,
                new Vector3(9f, 0.42f, 1.15f), new Color(1.1f, 0.66f, 0.92f), light =>
                {
                    light.SetTexture("_Picture", Picture("RoseWindow"));
                    light.SetVector("_Window", new Vector4(Axis, height, radius, radius));
                    light.SetVector("_Way", new Vector4(0f, -Fall, WallZ));
                    light.SetColor("_Colour", new Color(1.1f, 0.82f, 1f));
                    light.SetFloat("_Fall", 0.05f);
                    light.SetFloat("_Pure", 1.35f);
                    // The same fire as in the glass, so the colours on the floor move with it.
                    light.SetFloat("_Speed", glass.GetFloat("_Speed"));
                    light.SetFloat("_Depth", glass.GetFloat("_Depth"));
                    light.SetFloat("_Sky", 0f);
                    light.DisableKeyword("_SKY");
                });

            // The colours that reach the stone around the window and whoever walks through its light: the sun in the middle,
            // flames around it, violet between their tips.
            var lamps = Child(root, "Colours of the glass");
            Light Colour(string name, float x, float y, float z, Color color, float intensity, float range) =>
                Lamp(lamps, name, new Vector3(Axis + x, y, z), color, intensity, range);
            var violet = new Color(0.56f, 0.14f, 1f);
            var flame = new Color(1f, 0.26f, 0.08f);
            var sun = new Color(1f, 0.62f, 0.16f);
            var lights = new[]
            {
                Colour("On the stone", 0f, height, WallZ - 1.6f, new Color(1f, 0.40f, 0.16f), 14f, 8.5f),
                Colour("On the stone, west", -4.6f, height - 0.6f, WallZ - 1.4f, violet, 9f, 6f),
                Colour("On the stone, east", 4.6f, height - 0.6f, WallZ - 1.4f, violet, 9f, 6f),
                Colour("On the lane", 0f, 2.7f, -1.1f, sun, 5.5f, 3.6f),
                Colour("On the lane, west", -1.9f, 2.5f, -1.1f, flame, 6f, 3.2f),
                Colour("On the lane, east", 1.9f, 2.5f, -1.1f, flame, 6f, 3.2f),
                Colour("On the lane, far west", -3.9f, 2.5f, -1.1f, violet, 7f, 3.4f),
                Colour("On the lane, far east", 3.9f, 2.5f, -1.1f, violet, 7f, 3.4f),
            };
            var glow = root.gameObject.AddComponent<WindowGlow>();
            glow.View = view;
            glow.Glass = cast.Prepend(window).ToArray();
            glow.Lamps = lights;
            Specks(root, "Dust", Halo("Rose dust", 1.7f, 1.4f, 0), new Vector3(Axis, 3.6f, 0.4f), new Vector3(2f * radius, 7f, 6f), 150, 6107, new Color(1f, 0.50f, 0.42f, 0.6f),
                new Vector2(0.02f, 0.055f), new Vector2(6f, 10f), new Vector3(0.02f, 0.03f, -0.02f), 0.14f);
        }

        static void Floor(Transform root, GameObject player)
        {
            var marble = Marble("Chapel marble", "ChapelFloor", new Vector2(CandlesZ, WallZ));
            marble.SetFloat("_Mirror", 0.7f);
            marble.SetColor("_MirrorTint", Color.white);
            marble.SetColor("_MirrorRest", new Color(0.012f, 0.014f, 0.04f));
            Keep(marble);
            var floor = Ground(root, "Chapel floor", marble, Limits.x - 12f, Limits.y + 12f, Rows, 1f, new Vector2(6.4f, 6.4f), 0f, (x, z) =>
            {
                float end = RigMath.Ease(Mathf.InverseLerp(17f, 8f, Mathf.Abs(x - Axis)));
                float v = 1.5f * Lane(z) * Mathf.Lerp(0.4f, 1f, end);
                return new Color(v, v, v, Mathf.Lerp(0.5f, 1f, end));
            });
            floor.gameObject.AddComponent<AstraGrounding>().Bodies = new[] { player.GetComponent<Health>() };
        }

        static void Lights(Transform root, Transform player)
        {
            Ambient(new Color(0.12f, 0.13f, 0.30f), new Color(0.13f, 0.11f, 0.28f), new Color(0.05f, 0.04f, 0.12f));
            var fill = Fill(root, new Color(0.58f, 0.60f, 1f), 0.45f);
            var sky = Child(root, "Direction of the light").gameObject.AddComponent<Light>();
            sky.type = LightType.Directional;
            sky.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -Fall, -1f));
            sky.enabled = false;
            var stage = Tone(root, player, sky, new Color(1.02f, 0.80f, 0.86f), new Color(1.3f, 0.36f, 0.16f));
            stage.Shade = new Color(0.62f, 0.62f, 0.92f);
            stage.SkylineZ = WallZ;
            stage.Left = Limits.x - 8f;
            stage.Softness = 4f;
            stage.Skyline = Enumerable.Range(0, Mathf.CeilToInt((Limits.y - Limits.x + 16f) / stage.Step) + 1)
                .Select(i => Mathf.Abs(stage.Left + i * stage.Step - Axis) < 3f ? 2f : 14f).ToArray();
            Volume(root, "ChapelVolume", profile =>
            {
                var bloom = Effect<Bloom>(profile);
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.8f);
                bloom.scatter.Override(0.72f);
                var color = Effect<ColorAdjustments>(profile);
                color.postExposure.Override(0.1f);
                color.contrast.Override(14f);
                color.saturation.Override(10f);
                var vignette = Effect<Vignette>(profile);
                vignette.intensity.Override(0.38f);
                vignette.smoothness.Override(0.5f);
            });
        }
    }
}
