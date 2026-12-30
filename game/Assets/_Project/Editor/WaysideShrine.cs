using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds WaysideShrine.unity, a short and safe room between the fallen trees and the overlook: the last quiet place of the
    /// forest, with an old shrine whose niche is empty, and the first sight of the castle through a gap in the trees. In front
    /// of the shrine, the key lights its candles while the camera comes closer.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in WaysideShrine.unity, Castle/Generated and Castle/Generated/Shrine. The shared build list is preserved.
    /// </summary>
    public sealed class WaysideShrine : ForestKit
    {
        public const string ScenePath = Scenes + "WaysideShrine.unity";
        public const string FromFallenTrees = "From the fallen trees", FromOverlook = "From the overlook";
        const string Folder = CastleKit.Output + "/Shrine";

        // Start tuning here. The scene keeps the camera values on "Side camera".
        const float RoomWidth = 30f, SpawnX = 3.4f, ArrivalX = RoomWidth - 3.4f;
        /// <summary>The shrine stands on a knoll behind the road, so nobody in front of it covers the niche.</summary>
        const float ShrineX = 14.6f, ShrineZ = 2.35f, Knoll = 0.55f, ShrineScale = 475f;
        /// <summary>
        /// Middle of the gap in the trees at the depth of the castle. The distance is laid out at these depths, and then drawn
        /// together on the canvas. See <see cref="Distance"/>.
        /// </summary>
        const float CastleX = 45f, CastleZ = 150f, CastleScale = 62f;
        /// <summary>Depth of the first layer of the distance, and from one layer to the next.</summary>
        const float Canvas = 32f, Layer = 0.15f;

        WaysideShrine() : base(Folder, 60221) { }

        [MenuItem("Tools/AIGC/Castle/Rebuild wayside shrine")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Castle", "Replace WaysideShrine.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        /// <summary>Seeds the shrine and the overlook, and leads the fallen trees and the great gate to them.</summary>
        public static void Install()
        {
            Rebuild();
            CastleOverlook.Rebuild();
            Connect();
        }

        /// <summary>
        /// Points the passages of the fallen trees and of the great gate to the two rooms between them. It replaces the passage
        /// objects and the hint after the fight. Nothing else in these scenes changes, and a scene that is already connected
        /// is not written again.
        /// </summary>
        public static void Connect()
        {
            void Change(string path, Func<CombatRoom, bool> connected, Action<CombatRoom> change)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var room = Object.FindAnyObjectByType<CombatRoom>() ?? throw new InvalidOperationException($"{path} has no CombatRoom.");
                if (connected(room))
                    return;
                change(room);
                EditorSceneManager.MarkSceneDirty(scene);
                Save(scene, path);
            }
            void Drop(Transform parent, string name)
            {
                if (parent.Find(name) is { } old)
                    Object.DestroyImmediate(old.gameObject);
            }
            Change(FallenTrees.ScenePath, room => room.transform.Find(FallenTrees.EastPassageName) != null, room =>
            {
                Drop(room.transform, "Castle passage");
                FallenTrees.EastPassage(room.transform);
                room.ClearedHint = FallenTrees.ClearedHint;
                EditorUtility.SetDirty(room);
            });
            Change(GreatGateRoom.ScenePath, room => room.transform.Find("Passages/To the overlook") != null, room =>
            {
                var passages = room.transform.Find("Passages");
                Drop(passages, "To the fallen trees");
                GreatGateRoom.WestExit(passages);
                foreach (var entry in passages.GetComponentsInChildren<RoomEntry>().Where(e => e.Id == "From the forest"))
                {
                    entry.name = entry.Id = GreatGateRoom.FromOverlook;
                    EditorUtility.SetDirty(entry);
                }
            });
        }

        public static void Rebuild()
        {
            Prepare();
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(CastleKit.Output, "Shrine");
            var scene = NewScene();
            ForestEncounterBuilder.ConfigureLighting();
            var room = new GameObject("WaysideShrine");
            var player = Course(room.transform, 0f, RoomWidth, SpawnX);
            var view = View(room.transform, player.transform, RenderSettings.fogColor, v =>
            {
                v.Usual = new RevealCamera.Framing(ForestEncounterBuilder.CameraDistance, 0.24f, 5f);
                v.Shown = new RevealCamera.Framing(9f, 0.05f, 2.5f);
                v.Focus = ShrineX;
                v.RevealTime = 1.6f;
                v.Limits = new Vector2(0f, RoomWidth);
            }, 400f);
            var build = new WaysideShrine();
            build.LoadForest();
            var scenery = Child(room.transform, "Scenery");
            build.Distance(scenery, new Vector3(RoomWidth / 2f, view.Usual.Height(ForestEncounterBuilder.FieldOfView), -view.Usual.Distance));
            build.Road(scenery, new[] { player.GetComponent<Health>() });
            build.Trees(Child(scenery, "Trees"));
            build.Undergrowth(Child(scenery, "Undergrowth"));
            var flames = build.Shrine(Child(scenery, "Shrine"));
            build.Light(scenery, scene.GetRootGameObjects());

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromFallenTrees, SpawnX, 1);
            Entry(passages, FromOverlook, ArrivalX, -1);
            // No key in the forest. A big trunk hides each step.
            Exit<RoomExit>(passages, "To the fallen trees", 0.05f, 0.95f, "FallenTrees", FallenTrees.FromShrine, "Return to the fallen trees", new Vector3(-8f, 0f, 0f)).Automatic = true;
            Exit<RoomExit>(passages, "To the overlook", RoomWidth - 0.95f, RoomWidth - 0.05f, "CastleOverlook", CastleOverlook.FromShrine, "Go on to the overlook",
                new Vector3(RoomWidth + 8f, 0f, 0f)).Automatic = true;

            var near = Block(passages, "Before the shrine", ShrineX - 1.9f, ShrineX + 1.9f, 3f, 0f);
            near.isTrigger = true;
            var mark = near.gameObject.AddComponent<Landmark>();
            mark.Label = "Look at the shrine";
            mark.View = view;
            var candles = near.gameObject.AddComponent<CandleRow>();
            candles.Mark = mark;
            candles.Flames = flames;
            State(room, player, $"An old shrine by the road. Press {Interaction.Keys} in front of it.");
            Save(scene, ScenePath);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Far away

        /// <summary>
        /// The sheets of the forest with a gap, and the castle in it under the first glow of its sky.
        /// The layers are placed at the depths they belong to, and then moved toward the eye, all to nearly the same depth. Seen
        /// from the middle of the room, each keeps its place and size. So the distance is one picture: the castle stays where
        /// it is between the trees while the camera follows the player and while it catches up after a stop.
        /// </summary>
        void Distance(Transform scenery, Vector3 eye)
        {
            const float middle = RoomWidth / 2f;
            float Share(float z, int layer) => (Canvas + layer * Layer - eye.z) / (z - eye.z);
            Vector3 At(float x, float y, float z, int layer) => eye + (new Vector3(x, y, z) - eye) * Share(z, layer);
            // Sheets this close to each other are not sorted well by their distance, so they are numbered.
            void Far(Transform parent, string name, string material, float x, float y, float z, float width, float height, int layer) =>
                Scenic(parent, name, material, At(x, y, z, layer), width * Share(z, layer), height * Share(z, layer)).sortingOrder = -layer;

            var air = Child(scenery, "Atmosphere");
            Scenic(air, "Mist near", "MistNear", new Vector3(middle, 10f, 9.5f), 200f, 60f);
            Far(air, "Mist mid", "MistMid", middle, 15f, 21f, 240f, 80f, 3);
            Far(air, "Mist far", "MistFar", middle, 20f, 40f, 300f, 100f, 6);
            var painted = Child(scenery, "Painted backdrop");
            const int hazeLayer = 7, castleLayer = 8, fireLayer = 9, ridgeLayer = 10;
            Far(painted, "Far ridges", "BackdropFarNeon", middle, -10f, 180f, 274f, 127.6f, ridgeLayer);
            foreach (var (x, y) in new[] { (-19f, 0.5f), (4f, -0.1f), (52f, 0.5f) })
                Far(painted, "Mid pines far", "BackdropMidPinesFarNeon", x, y, 36f, 35f, 19.7f, x is 4f ? 5 : 4);
            foreach (var (x, y, turned) in new[] { (-14f, 1f, false), (6.4f, 0.4f, true), (39f, 0.2f, false), (61f, 1.2f, true) })
                Far(painted, "Mid pines near", "BackdropMidPinesNearNeon", x, y, 17f, turned ? -24f : 24f, 13.5f, turned ? 2 : 1);

            // A patch of the burning sky that runs out into the moonlit haze on all sides.
            var fire = Sky("Distant fire", new Color(0.16f, 0.12f, 0.34f), new Vector2(0.02f, 0.3f));
            fire.SetFloat("_Brightness", 0.95f);
            fire.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            fire.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            fire.SetFloat("_ZWrite", 0f);
            fire.renderQueue = (int)RenderQueue.AlphaTest + 1;
            Keep(fire);
            var patch = new AstraMesh();
            const float wide = 62f, high = 34f, low = -9f;
            const int across = 28, up = 18;
            for (int i = 0; i <= across; i++)
            {
                for (int j = 0; j <= up; j++)
                {
                    float u = i / (float)across, v = j / (float)up;
                    // Hottest low behind the castle.
                    float far = new Vector2((u - 0.5f) * 2f, (v - 0.34f) * (v > 0.34f ? 1.5f : 2.9f)).magnitude;
                    int k = patch.Point(At(CastleX + (u - 0.5f) * wide, low + v * high, CastleZ + 14f, fireLayer), 0.32f + u * 0.42f, 0.24f + v * 0.5f,
                        new Color(1f, 1f, 1f, 0.92f * RigMath.Ease(Mathf.InverseLerp(1f, 0.12f, far))));
                    if (i > 0 && j > 0)
                        patch.Quad(k - up - 2, k - 1, k, k - up - 1);
                }
            }
            patch.Save(painted, "Distant fire", fire, false, Folder).receiveShadows = false;

            // A belt of haze takes its foot. It thins out downward as well, above the painted woods in the valley.
            var haze = Mist("Distant haze", new Color(0.42f, 0.53f, 0.62f, 1f), 0.95f, new Vector2(7f, 1.4f), 0.03f, 0.15f, 3);
            haze.SetFloat("_Foot", 0.42f);
            Keep(haze);
            void Sheets(string name, Material material, float left, float right, float bottom, float top, float z, int layer)
            {
                Vector3 a = At(left, bottom, z, layer), b = At(right, top, z, layer);
                Sheet(painted, name, material, a.x, b.x, a.y, b.y, a.z);
            }
            Sheets("Distant haze", haze, CastleX - 60f, CastleX + 60f, -17f, 4.5f, CastleZ - 4f, hazeLayer);
            var castle = Painted("Distant castle", "CastleVista", 2, new Color(0.34f, 0.27f, 0.62f), new Color(0.20f, 0.13f, 0.36f),
                new Vector2(At(0f, -4f, CastleZ, castleLayer).y, At(0f, 14f, CastleZ, castleLayer).y), "CastleVistaRelief");
            castle.SetColor("_OwnLight", new Color(2.2f, 1.2f, 0.4f));
            float share = Share(CastleZ, castleLayer);
            Rim(castle, eye + (new Vector3(CastleX + 12f, 16f, CastleZ + 40f) - eye) * share, new Color(1.3f, 0.42f, 0.10f), 4f);
            castle.SetVector("_RimReach", new Vector4(26f * share, 0.45f));
            Keep(castle);
            var m = Of("CastleVista");
            const float foot = -7.5f, keepX = CastleX + 4f;
            Sheets("Distant castle", castle, keepX + (m.left - m.axis) / CastleScale, keepX + (m.right - m.axis) / CastleScale, foot, foot + m.Height / CastleScale, CastleZ, castleLayer);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Ground and growth

        const float West = -12f, East = RoomWidth + 12f;

        void Road(Transform scenery, Health[] bodies)
        {
            var root = Child(scenery, "Ground");
            Surface(root, "Road", West, East, 0f, false, bodies);
            Earth(root, "Road", West, East, 0f);

            // The knoll of the shrine: a mossy rise behind the lane.
            var knoll = new AstraMesh();
            const int across = 34, back = 12;
            const float left = ShrineX - 4.4f, right = ShrineX + 4.6f, front = 0.95f, rear = 5f;
            for (int i = 0; i <= across; i++)
            {
                for (int j = 0; j <= back; j++)
                {
                    float x = Mathf.Lerp(left, right, i / (float)across), z = Mathf.Lerp(front, rear, j / (float)back);
                    float side = Mathf.Abs(x - ShrineX - 0.1f) + 0.35f * AstraForest.Wave(x * 0.9f + z);
                    float rise = RigMath.Ease(Mathf.InverseLerp(4.1f, 1.9f, side)) * RigMath.Ease(Mathf.InverseLerp(front, 1.95f, z + 0.3f * AstraForest.Wave(x * 1.3f)));
                    float y = -0.3f + rise * (Knoll + 0.32f + 0.14f * AstraForest.Wave(x * 1.7f + z * 2f));
                    int k = knoll.Point(new Vector3(x, y, z), 0f, 0f, Grey(AstraForest.Shade(x + z) * Mathf.Lerp(0.95f, 0.7f, j / (float)back)));
                    if (i > 0 && j > 0)
                        Facing(knoll, k - back - 2, k - back - 1, k, k - 1, Vector3.up);
                }
            }
            knoll.Save(root, "Knoll", materials["Lichen"], true, Folder);
        }

        void Trees(Transform root)
        {
            // Dark trunks close to the camera hide both ways out. They start below the picture.
            Fir(root, 1.9f, -3.2f, -3.3f, 0.57f, -0.7f, 12f, true, false);
            Fir(root, 28.1f, -3.2f, -3.3f, 0.52f, 0.6f, 12f, true, false);
            Fir(root, 5.7f, 0f, 4.9f, 0.33f, 0.35f, 12f, false, false);
            // The oldest tree of the room leans over the shrine.
            Fir(root, 11.4f, 0f, 5.6f, 0.5f, 0.42f, 13.5f, false, false);
            Fir(root, 24.9f, 0f, 5.2f, 0.34f, 0.5f, 12f, false, false);
            Fir(root, 30.4f, 0f, 4.7f, 0.36f, -0.3f, 12f, false, false);
            Fir(root, -1.6f, 0f, 4.5f, 0.36f, 0.2f, 12f, false, false);
            // Where the castle shows, only a stump is left.
            Fir(root, 20.4f, 0f, 5.4f, 0.32f, 0.5f, 1.5f, false, true);
        }

        void Undergrowth(Transform root)
        {
            var verge = new AstraMesh();
            Verge(verge, West, East, x => Front(x, false) - 0.18f, 0f, false, 0.8f, 1f);
            Verge(verge, West, ShrineX - 3f, x => 3.45f + AstraForest.Wave(x), 0f, true, 1.85f, 2.9f);
            // Lower behind the shrine and in the gap.
            Verge(verge, ShrineX - 3.2f, 24f, x => 4.1f + AstraForest.Wave(x), 0f, true, 1.1f, 1.7f);
            Verge(verge, 23.6f, East, x => 3.45f + AstraForest.Wave(x), 0f, true, 1.85f, 2.9f);
            verge.Save(root, "Ferns", materials["Fringe"], false, Folder);

            var rows = new ForestStage.Tufts(77031);
            var tufts = new AstraMesh();
            Lip(rows, tufts, -3.5f, RoomWidth + 5f, 0f, false);
            Rear(rows, tufts, -3.5f, ShrineX - 2.9f, 0f, 2.6f, 1f);
            Rear(rows, tufts, ShrineX + 3.1f, RoomWidth + 5f, 0f, 2.6f, 1f);
            // Grass up the knoll and over the foot of the shrine.
            void Tuft(float start, float end, float z, float ground, float width, float light) => rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end,
                Depth = _ => z - R(0f, 0.12f), Surface = ground, Width = new(width * 0.75f, width), Step = new(0.3f, 0.55f), Cells = ForestStage.Tufts.Low, Crop = true,
                Band = new(0.4f, 0.6f), MaxTop = 99f, Dip = 0.07f, Value = new(0.8f * light, light), Foot = 0.45f, Roll = 5f });
            Tuft(ShrineX - 1.5f, ShrineX + 1.4f, ShrineZ - 0.12f, Knoll - 0.05f, 0.75f, 1f);
            Tuft(ShrineX - 2.7f, ShrineX + 2.8f, 1.45f, 0.1f, 0.8f, 0.95f);
            Tuft(ShrineX - 3.5f, ShrineX - 1.6f, 2.5f, 0.32f, 0.9f, 0.85f);
            Tuft(ShrineX + 1.5f, ShrineX + 3.6f, 2.6f, 0.32f, 0.9f, 0.85f);
            tufts.Save(root, "Tufts", materials["Tufts"], false, Folder);

            var stones = new AstraMesh();
            var leaves = new AstraMesh();
            for (int i = 0; i < 70; i++)
            {
                float x = R(-5f, RoomWidth + 5f);
                Boulder(stones, new Vector3(x, -0.04f, Mathf.Abs(x - ShrineX) < 3f ? R(4f, 5f) : R(3.2f, 4.35f)), R(0.11f, 0.6f), Color.white);
            }
            // Someone once set stones along the foot of the knoll.
            for (int i = 0; i < 13; i++)
            {
                float x = ShrineX - 2.5f + i * 0.42f + R(-0.08f, 0.08f);
                Boulder(stones, new Vector3(x, -0.02f, 1.2f + 0.05f * Mathf.Abs(i - 6f) + R(-0.05f, 0.05f)), R(0.15f, 0.25f), Color.white * R(0.85f, 1.1f));
            }
            for (int i = 0; i < 150; i++)
            {
                float x = R(-5f, RoomWidth + 5f), z = R(0f, 1f) > 0.5f ? R(-1.2f, -0.5f) : R(0.5f, 1.2f);
                if (i % 3 == 0)
                    Boulder(stones, new Vector3(x, -0.01f, z), R(0.04f, 0.12f), Color.white);
                int scatter = random.Next(2, 7);
                for (int j = 0; j < scatter; j++)
                    Leaf(leaves, new Vector3(x + R(-0.4f, 0.4f), 0.017f, z + R(-0.14f, 0.14f)));
            }
            stones.Save(root, "Outcrops", materials["Scree"], true, Folder);
            leaves.Save(root, "Autumn leaves", materials["Litter"], false, Folder);
        }

        // ------------------------------------------------------------------------------------------------------------
        // The shrine

        GameObject[] Shrine(Transform root)
        {
            var stone = Painted("Wayside shrine", "Shrine", 20, new Color(0.46f, 0.55f, 0.68f), new Color(0.64f, 0.77f, 0.94f), new Vector2(Knoll, Knoll + 3.4f), "ShrineRelief");
            stone.SetFloat("_Relief", 0.9f);
            stone.SetFloat("_LampShare", 0.42f);
            stone.SetFloat("_LampKnee", 0.5f);
            Keep(stone);
            Standing(root, "Wayside shrine", stone, "Shrine", ShrineX, ShrineZ, ShrineScale, Knoll, true);

            var fire = Shaded("Candle flame", "AIGC/Painted Flow");
            fire.SetTexture("_BaseMap", Picture("CandleFlame"));
            fire.SetColor("_BaseColor", Color.white);
            fire.SetFloat("_Intensity", 1.9f);
            fire.SetFloat("_Pin", 0.12f);
            fire.SetFloat("_Full", 0.9f);
            fire.SetVector("_Cells", new Vector4(1.2f, 1.6f));
            fire.SetFloat("_Rise", 1.5f);
            fire.SetVector("_Sway", new Vector4(0.16f, 0.05f));
            fire.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            fire.SetFloat("_DstBlend", (float)BlendMode.One);
            fire.renderQueue = (int)RenderQueue.Transparent + 6;
            Keep(fire);
            var halo = Halo("Shrine candle glow", 0.34f, 2.6f, 0);
            var m = Of("Shrine");
            var flames = new GameObject[m.points.Length / 2];
            for (int i = 0; i < flames.Length; i++)
            {
                var wick = new Vector3(ShrineX + (m.points[i * 2] - m.axis) / ShrineScale, Knoll + (m.bottom - m.points[i * 2 + 1]) / ShrineScale, ShrineZ - 0.03f);
                var candle = Child(root, $"Candle {i + 1}");
                const float tall = 0.17f;
                var flame = Sheet(candle, "Candle flame", fire, wick.x - tall / 4f, wick.x + tall / 4f, wick.y - 0.02f, wick.y + tall - 0.02f, wick.z);
                var glow = Glow(candle, "Shrine candle glow", halo, wick + new Vector3(0f, 0.07f, -0.02f), new Vector2(1.5f, 1.5f), Candle);
                // In front of the wall of the niche, so the stones get their relief.
                var light = CastleKit.Lamp(candle, "Candlelight", wick + new Vector3(0f, 0.16f, -0.45f), Candle, 1.05f, 3.8f);
                Flicker(light, 0.2f, 3.4f + i * 0.5f, flame, glow);
                candle.gameObject.SetActive(false);
                flames[i] = candle.gameObject;
            }
            return flames;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Light

        void Light(Transform scenery, GameObject[] roots)
        {
            var root = Child(scenery, "Moon pools");
            var pools = new[] { (X: 5.6f, Power: 18f), (X: ShrineX, Power: 23f), (X: 22.6f, Power: 17f) }.Select(p => Pool(root, p.X, 0f, p.Power)).ToArray();
            Stage(scenery, roots, pools, pools.Select(p => (p, 0f)));
            // The far fire touches the trunks at the end of the road.
            foreach (var (x, y, power) in new[] { (26.5f, 3.2f, 3.2f), (31.5f, 4.4f, 5f) })
                CastleKit.Lamp(root, "Glow of the far sky", new Vector3(x, y, 2.6f), new Color(1f, 0.34f, 0.20f), power, 8f);
        }
    }
}
