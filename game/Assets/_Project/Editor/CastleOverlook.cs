using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static AIGC.Editor.CastleKit;
using static AIGC.Editor.RoomKit;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds CastleOverlook.unity, the edge of the forest: a stone bridge that is cut off in mid-air, the castle beyond it under
    /// the burning sky, and pieces of the same bridge that hang between the two with nothing under them. The way on leads over
    /// a fallen piece and three hanging stones to the rest of the bridge, which hangs at the right end and leads to the castle.
    /// Whoever falls lands on a path along the cliff. It leads nowhere, and two steps lead back up from it.
    /// At the end of the bridge, the key lets the camera draw back until the whole castle is in the picture.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in CastleOverlook.unity, Castle/Generated and Castle/Generated/Overlook. The shared build list is preserved.
    /// </summary>
    public sealed class CastleOverlook : ForestKit
    {
        public const string ScenePath = Scenes + "CastleOverlook.unity";
        public const string FromShrine = "From the wayside shrine", FromGate = "From the castle gate";
        const string Folder = CastleKit.Output + "/Overlook";

        // Start tuning here. The scene keeps the camera values on "Side camera".
        const float RoomWidth = 50f, SpawnX = 3.4f, ArrivalX = RoomWidth - 3.4f;
        /// <summary>The road and the bridge lie at zero, the path along the cliff here.</summary>
        const float LowPath = -4.4f;
        /// <summary>A bay of the bridge as it was painted, and half a pier. Piers stand at the bank and every bay further.</summary>
        const float Bay = 1024f / 120f, HalfPier = 0.8f, PierX = 12.2f, NextPierX = PierX + Bay, ThirdPierX = NextPierX + Bay;
        /// <summary>The bridge ends here, a little past its second pier.</summary>
        const float Cut = 24f;
        const float BridgeFront = -1.35f, BridgeBack = 3.1f, PierFront = -1.75f, RailZ = 2.9f, RailHeight = 1.24f;
        /// <summary>Highest point of the arches under the road, and the height where they spring from the piers.</summary>
        const float Crown = 1.1f, Radius = Bay / 2f - HalfPier, Springing = Crown + Radius;

        /// <summary>A piece of the bridge: its ends, a pier it belongs to, its top, and how far down it goes.</summary>
        readonly struct Piece
        {
            public readonly float Left, Right, Pier, Top, Bottom;
            public Piece(float left, float right, float pier, float top, float bottom) => (Left, Right, Pier, Top, Bottom) = (left, right, pier, top, bottom);
            /// <summary>A piece that is as long as its pier is wide, or a little longer.</summary>
            public static Piece Stone(float middle, float width, float top, float height) => new(middle - width / 2f, middle + width / 2f, middle, top, top - height);
        }

        // Up from the path to the bridge in three steps of about 1.5. The gap between the first two is 1.5, too.
        static readonly Piece Fallen = new(Cut, 27f, 25.4f, -1.5f, LowPath - 0.6f);
        static readonly Piece Stump = new(ThirdPierX - HalfPier, ThirdPierX + HalfPier, ThirdPierX, -2.95f, LowPath - 0.6f);
        /// <summary>
        /// The way over the abyss, from the fallen piece on: gaps of 3.3, 2.9, 2.8 and 2.5 units. A jump rises 2.5, and is 5 units
        /// long when it ends one unit higher. The first stone hangs high enough to jump onto the stump under it.
        /// </summary>
        static readonly Piece[] Stones = { Piece.Stone(31.25f, 1.9f, 0.1f, 0.7f), Piece.Stone(35.9f, 1.6f, 1.3f, 2.4f), Piece.Stone(40.15f, 1.9f, 0.7f, 0.9f) };
        /// <summary>The rest of the bridge. It leads out of the picture to the castle.</summary>
        static readonly Piece Hanging = new(43.6f, 74f, 45.4f, 1.9f, -1.3f);
        /// <summary>A long piece that lies across the path under it and ends the way. Three units high, so nobody gets on it.</summary>
        static readonly Piece Barrier = new(47.4f, 66f, 48.2f, LowPath + 3f, LowPath - 0.6f);

        const float CastleZ = 84f, CastleX = 60f, CastleScale = 26f, CastleFoot = -19.5f;
        static readonly Color ShadeFoot = new(0.40f, 0.32f, 0.54f), ShadeTop = new(0.82f, 0.66f, 0.78f);
        static readonly Color SkyRim = new(1.5f, 0.52f, 0.10f);
        static readonly Vector4 Sun = new(CastleX + 8f, 36f, 100f);

        CastleOverlook() : base(Folder, 80917) { }

        [MenuItem("Tools/AIGC/Castle/Rebuild overlook")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Castle", "Replace CastleOverlook.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        public static void Rebuild()
        {
            Prepare();
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(CastleKit.Output, "Overlook");
            var scene = NewScene();
            var room = new GameObject("CastleOverlook");
            var player = Cliff(room.transform);
            var view = View(room.transform, player.transform, new Color(0.13f, 0.06f, 0.21f), v =>
            {
                v.Usual = new RevealCamera.Framing(ForestEncounterBuilder.CameraDistance, 0.17f, 5f);
                v.Shown = new RevealCamera.Framing(42f, 0.15f, 0f);
                v.Focus = 37f;
                v.RevealTime = 2.4f;
                v.ReturnTime = 1.2f;
                v.Limits = new Vector2(0f, RoomWidth);
                v.FollowHeight = true;
                // The picture stays where it is on the way over the stones. It only goes down with whoever goes down.
                v.Heights = new Vector2(LowPath, 0f);
            });
            var build = new CastleOverlook();
            build.LoadForest();
            build.LoadStone();
            var scenery = Child(room.transform, "Scenery");
            var bodies = new[] { player.GetComponent<Health>() };
            Distance(Child(scenery, "Distance"));
            build.Ground(Child(scenery, "Ground"), bodies);
            build.Bridge(Child(scenery, "Bridge"), bodies);
            build.Debris(Child(scenery, "Pieces"), bodies);
            build.Trees(Child(scenery, "Trees"));
            build.Undergrowth(Child(scenery, "Undergrowth"));
            BurningSky(Child(room.transform, "Lighting"), player.transform);
            Air(Child(scenery, "Air"));

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromShrine, SpawnX, 1);
            Entry(passages, FromGate, ArrivalX, -1, Hanging.Top);
            Exit<RoomExit>(passages, "To the wayside shrine", 0.05f, 0.95f, "WaysideShrine", WaysideShrine.FromOverlook, "Return to the shrine", new Vector3(-8f, 0f, 0f)).Automatic = true;
            Exit<RoomExit>(passages, "To the castle gate", RoomWidth - 0.95f, RoomWidth - 0.05f, "GreatGate", GreatGateRoom.FromOverlook, "Go on to the castle",
                new Vector3(RoomWidth + 8f, 0f, 0f), Hanging.Top).Automatic = true;
            var near = Block(passages, "End of the bridge", Cut - 3.6f, Cut, 3f, 0f);
            near.isTrigger = true;
            var mark = near.gameObject.AddComponent<Landmark>();
            mark.Label = "Look at the castle";
            mark.View = view;
            State(room, player, $"The bridge ends in mid-air. Press {Interaction.Keys} at its end. Its stones hang on the way to the castle.");
            Save(scene, ScenePath);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Gameplay

        static string StoneName(int i) => $"Hanging stone {i + 1}";

        static GameObject Cliff(Transform room)
        {
            var course = Child(room, "Course");
            // One box carries the road and the bridge, so no seam catches the feet.
            Block(course, "Road", -12f, Cut, 0f, -Crown);
            Block(course, "Bank", -12f, PierX + HalfPier, -Crown, -12f);
            Block(course, "Pier", NextPierX - HalfPier, NextPierX + HalfPier, -Crown, -12f);
            Block(course, "Low path", NextPierX, RoomWidth + 12f, LowPath, LowPath - 6f);
            foreach (var (name, piece) in new[] { ("Fallen piece", Fallen), ("Stump", Stump), ("Barrier", Barrier) })
                Block(course, name, piece.Left, piece.Right, piece.Top, piece.Bottom);
            for (int i = 0; i < Stones.Length; i++)
                Block(course, StoneName(i), Stones[i].Left, Stones[i].Right, Stones[i].Top, Stones[i].Bottom);
            // Under its arches there is air.
            Block(course, "Hanging bridge", Hanging.Left, Hanging.Right, Hanging.Top, Hanging.Top - Crown);
            Block(course, "Hanging pier", Hanging.Pier - HalfPier, Hanging.Pier + HalfPier, Hanging.Top - Crown, Hanging.Bottom);
            Block(course, "West wall", -1f, 0f, 16f, -4f);
            Block(course, "East wall", RoomWidth, RoomWidth + 1f, 16f, LowPath - 4f);
            // Nothing leads down here. It only catches a body that the physics lost.
            var fall = Block(course, "Fall zone", -20f, RoomWidth + 20f, -14f, -16f);
            fall.isTrigger = true;
            var spawn = Child(course, "Spawn");
            spawn.position = new Vector3(SpawnX, Body, 0f);
            return Player(room, spawn, fall);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Far away

        static void Distance(Transform root)
        {
            var sky = Sky("Overlook sky", new Color(0.23f, 0.12f, 0.36f), new Vector2(0.14f, 0.38f));
            Keep(sky);
            // One picture is this wide and repeats, so the widest screen is filled when the camera has drawn back.
            const float width = 170f;
            Sheet(root, "Overlook sky", sky, 37f - width, 37f + width, -44f, 52f, 96f, new Rect(-0.42f, -0.2f, 2f, 1.2f));

            var castle = Painted("Overlook castle", "CastleVista", 2, new Color(0.60f, 0.36f, 0.78f), new Color(0.44f, 0.27f, 0.54f), new Vector2(CastleFoot + 6f, CastleFoot + 44f), "CastleVistaRelief");
            castle.SetColor("_OwnLight", new Color(1.8f, 1f, 0.38f));
            Rim(castle, Sun, SkyRim * 0.9f, 3.5f);
            Keep(castle);
            var m = Of("CastleVista");
            Sheet(root, "Overlook castle", castle, CastleX + (m.left - m.axis) / CastleScale, CastleX + (m.right - m.axis) / CastleScale, CastleFoot, CastleFoot + m.Height / CastleScale, CastleZ);

            // The valley: forest and mist far below, in the colours of this sky.
            var pines = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/BackdropMidPinesNearNeon.mat").GetTexture("_BaseMap");
            var farPines = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/BackdropMidPinesFarNeon.mat").GetTexture("_BaseMap");
            var far = Plain("Valley pines far", new Color(0.40f, 0.19f, 0.46f, 0.92f), 4, farPines);
            var near = Plain("Valley pines near", new Color(0.20f, 0.10f, 0.27f, 1f), 8, pines);
            Sheet(root, "Valley mist far", Mist("Valley mist far", new Color(0.40f, 0.18f, 0.48f, 0.9f), 0.95f, new Vector2(16f, 1.6f), 0.04f, 0.4f, 3), -60f, 150f, -34f, -7f, 74f);
            foreach (float x in new[] { -30f, 6f, 42f, 78f, 114f })
                Sheet(root, "Valley pines far", far, x - 19f, x + 19f, -25f, -8f, 52f + x * 0.004f);
            Sheet(root, "Valley mist", Mist("Valley mist", new Color(0.34f, 0.16f, 0.45f, 0.9f), 0.92f, new Vector2(13f, 1.5f), 0.05f, 0.45f, 6), -50f, 120f, -28f, -7.5f, 40f);
            foreach (var (x, y, mirrored) in new[] { (-10f, -13f, false), (14f, -15.5f, true), (38f, -14.5f, false), (62f, -13f, true) })
                Sheet(root, mirrored ? "Valley pines near mirrored" : "Valley pines near", near, x - 12.4f, x + 12.4f, y - 4f, y + 9.6f, 21f + x * 0.004f, mirrored ? new Rect(1f, 0f, -1f, 1f) : null);
            Sheet(root, "Valley mist near", Mist("Valley mist near", new Color(0.27f, 0.13f, 0.39f, 0.95f), 0.95f, new Vector2(9f, 1.6f), 0.06f, 0.35f, 9), -30f, 84f, -22f, -5.2f, 13f);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Ground

        void LoadStone()
        {
            // The dirt of the forest would glow orange under this sky.
            var dirt = Own("Overlook dirt", "AIGC/Astra Surface");
            dirt.CopyPropertiesFromMaterial(materials["Path"]);
            dirt.SetColor("_BaseColor", new Color(0.60f, 0.62f, 0.92f));
            Keep(dirt);
            materials["Path"] = dirt;
            // Sides, undersides and cut faces of the bridge. The fronts are painted pictures.
            var stone = Own("Bridge stone", "AIGC/Astra Surface");
            stone.SetTexture("_BaseMap", Picture("Masonry"));
            stone.SetColor("_BaseColor", new Color(0.92f, 0.86f, 1.02f));
            stone.SetFloat("_Paint", 0.3f);
            stone.SetFloat("_Smoothness", 0.15f);
            Keep(stone);
            Material Front(string name, string picture, int order, Vector2 span, float dim)
            {
                var m = Painted(name, picture, order, ShadeFoot * dim, ShadeTop * dim, span, picture + "Relief");
                m.SetFloat("_Relief", 0.7f);
                m.SetFloat("_LampShare", 0.5f);
                Rim(m, Sun, SkyRim, 4f);
                Keep(m);
                return materials[name] = m;
            }
            Front("Bridge arch", "BridgeArch", 16, new Vector2(-5f, 2.5f), 1f);
            Front("Bridge pier", "BridgePier", 18, new Vector2(-9f, 1.5f), 1f);
            // The same stone in the haze, for the pieces on the way to the castle.
            var haze = new Color(0.55f, 0.30f, 0.62f);
            foreach (var (name, picture, order) in new[] { ("Far arch", "BridgeArch", 5), ("Far pier", "BridgePier", 6) })
            {
                var m = Front(name, picture, order, new Vector2(-8f, 4f), 0.9f);
                m.SetColor("_BaseColor", Color.Lerp(Color.white, haze, 0.55f));
                Keep(m);
            }
            var far = Own("Far stone", "AIGC/Astra Surface");
            far.CopyPropertiesFromMaterial(stone);
            far.SetColor("_BaseColor", new Color(0.60f, 0.42f, 0.74f));
            Keep(far);
            // Rain stands on the bridge and mirrors the sky.
            var paving = materials["Flagstones"] = Paving("Bridge flagstones", new Vector2(RailZ, 30f), 40f);
            paving.SetColor("_BaseColor", new Color(0.58f, 0.66f, 0.98f));
            paving.SetVector("_Wet", new Vector4(4.2f, 0.58f));
            Keep(paving);
            var rail = Painted("Bridge rail", "Balustrade", 12, new Color(0.40f, 0.30f, 0.46f), new Color(0.66f, 0.50f, 0.60f), new Vector2(0f, 1.3f), "BalustradeRelief");
            rail.SetFloat("_Relief", 0.8f);
            rail.SetFloat("_LampShare", 0.5f);
            Rim(rail, Sun, SkyRim * 1.3f, 7f);
            Keep(rail);
            materials["Rail"] = rail;
        }

        void Ground(Transform root, Health[] bodies)
        {
            Surface(root, "Forest road", -12f, PierX - 0.4f, 0f, false, bodies);
            Earth(root, "Forest road", -12f, PierX - 0.4f, 0f);
            Surface(root, "Low path", NextPierX + 0.5f, RoomWidth + 12f, LowPath, false, bodies);
            Earth(root, "Low path", NextPierX + 0.5f, RoomWidth + 12f, LowPath);

            // Paving starts with single stones in the dirt, and is whole before the bridge.
            var paving = new AstraMesh();
            const float tileX = 3.1f, tileZ = 4.6f, course = tileZ / 5f, step = 0.8f;
            int rows = 0;
            for (float z = BridgeBack; z > BridgeFront + 0.01f; z -= course, rows++)
            {
                float next = Mathf.Max(z - course, BridgeFront), start = PierX - 1.9f - 1.05f * ((rows * 3 + 1) % 4) - R(0f, 0.5f);
                int columns = Mathf.CeilToInt((Cut - start) / step);
                for (int i = 0; i <= columns; i++)
                {
                    float x = Mathf.Min(start + i * step, Cut), y = x < PierX - 0.4f ? 0.012f : 0.004f;
                    int k = 0;
                    foreach (float at in new[] { z, next })
                    {
                        float lane = at > 0f ? Mathf.Lerp(1f, 0.74f, at / BridgeBack) : 1f, v = lane * (0.86f + 0.28f * Mathf.PerlinNoise(x * 0.37f + 9f, at * 0.5f + 4f));
                        k = paving.Point(new Vector3(x, y, at), x / tileX, at / tileZ, new Color(v, v, v, Mathf.InverseLerp(start, start + 2.5f, x)));
                    }
                    if (i > 0)
                        Facing(paving, k - 3, k - 2, k, k - 1, Vector3.up);
                }
            }
            Grounded(paving.Save(root, "Bridge paving", materials["Flagstones"], false, Folder), 0f, bodies);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Bridge

        /// <summary>Height of the underside of a piece under its top: the arch, or the cut through a pier.</summary>
        static float Under(float x, in Piece piece)
        {
            float middle = Mathf.Repeat(x - piece.Pier, Bay) - Bay / 2f, limit = piece.Top - piece.Bottom;
            float arch = Mathf.Abs(middle) >= Radius ? limit : Springing - Mathf.Sqrt(Radius * Radius - middle * middle);
            return Mathf.Min(arch, limit);
        }

        /// <summary>
        /// A piece of the bridge with its painted front, its flat cut ends and its underside. The front may lie at another depth,
        /// and pieces in the distance bring their own materials. A filled piece is solid stone: a wall closes its arch a little
        /// behind the front, and its ends go all the way down.
        /// </summary>
        void Build(Transform root, string name, in Piece piece, float z, Material front, Material stone, bool paved, Health[] bodies, bool filled = false)
        {
            const float deep = BridgeBack - BridgeFront, tile = Bay, high = 576f / 120f;
            const float recess = 0.3f;
            float height = Mathf.Min(piece.Top - piece.Bottom, high), u = (piece.Left - piece.Pier) / Bay, inside = filled ? recess : deep;
            Sheet(root, name + " front", front, piece.Left, piece.Right, piece.Top - height, piece.Top, z,
                new Rect(u, 1f - height / high, (piece.Right - piece.Left) / Bay, height / high), z < 1f);

            var shell = new AstraMesh();
            int steps = Mathf.CeilToInt((piece.Right - piece.Left) / 0.2f);
            float along = 0f, before = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float x = Mathf.Lerp(piece.Left, piece.Right, i / (float)steps), under = Under(x, piece);
                if (i > 0)
                    along += new Vector2((piece.Right - piece.Left) / steps, under - before).magnitude;
                // Darker the deeper it lies under the road.
                int k = shell.Point(new Vector3(x, piece.Top - under, z), 0f, along / tile, Grey(0.62f));
                k = shell.Point(new Vector3(x, piece.Top - under, z + inside), inside / tile, along / tile, Grey(0.34f));
                if (i > 0)
                    Facing(shell, k - 3, k - 2, k, k - 1, new Vector3(Mathf.Sign(before - under) * -0.5f, -1f, 0f));
                before = under;
            }
            if (filled)
            {
                float low = piece.Top - piece.Bottom, wide = (piece.Right - piece.Left) / tile;
                int k = shell.Point(new Vector3(piece.Left, piece.Top, z + recess), 0f, 1f, Grey(0.6f));
                shell.Point(new Vector3(piece.Right, piece.Top, z + recess), wide, 1f, Grey(0.6f));
                shell.Point(new Vector3(piece.Right, piece.Bottom, z + recess), wide, 1f - low / tile, Grey(0.45f));
                shell.Point(new Vector3(piece.Left, piece.Bottom, z + recess), 0f, 1f - low / tile, Grey(0.45f));
                Facing(shell, k, k + 1, k + 2, k + 3, Vector3.back);
            }
            // The cut goes straight through the stones. Fresh stone is paler than weathered stone.
            foreach (var (x, side) in new[] { (piece.Left, -1f), (piece.Right, 1f) })
            {
                float down = filled ? piece.Top - piece.Bottom : Under(x - side * 0.001f, piece);
                int k = shell.Point(new Vector3(x, piece.Top, z), 0f, 1f, Grey(1.25f));
                shell.Point(new Vector3(x, piece.Top - down, z), 0f, 1f - down / tile, Grey(1.1f));
                shell.Point(new Vector3(x, piece.Top - down, z + deep), deep / tile, 1f - down / tile, Grey(0.8f));
                shell.Point(new Vector3(x, piece.Top, z + deep), deep / tile, 1f, Grey(0.95f));
                Facing(shell, k, k + 1, k + 2, k + 3, Vector3.right * side);
            }
            shell.Save(root, name + " stone", stone, z < 1f, Folder);
            if (paved)
                Deck(root, name, piece, z, bodies);
        }

        void Deck(Transform root, string name, in Piece piece, float z, Health[] bodies)
        {
            var top = new AstraMesh();
            int columns = Mathf.CeilToInt((piece.Right - piece.Left) / 0.8f);
            float[] rows = { BridgeBack, 1.6f, 0f, BridgeFront };
            for (int i = 0; i <= columns; i++)
            {
                float x = Mathf.Lerp(piece.Left, piece.Right, i / (float)columns);
                for (int j = 0; j < rows.Length; j++)
                {
                    float v = (0.86f + 0.28f * Mathf.PerlinNoise(x * 0.37f + 9f, rows[j] * 0.5f + 4f)) * Mathf.Lerp(1f, 0.74f, rows[j] / BridgeBack);
                    int k = top.Point(new Vector3(x, piece.Top + 0.004f, rows[j] + z - BridgeFront), x / 3.1f, rows[j] / 4.6f, new Color(v, v, v, 0.8f));
                    if (i > 0 && j > 0)
                        Facing(top, k - rows.Length - 1, k - 1, k, k - rows.Length, Vector3.up);
                }
            }
            Grounded(top.Save(root, name + " paving", materials["Flagstones"], false, Folder), piece.Top, bodies);
        }

        /// <summary>
        /// A pier from the road down, with its sides. The front stands a little before the arches. They cover its sides above the
        /// height where they spring from it, unless it stands free.
        /// </summary>
        void Pier(Transform root, string name, float x, float top, float upper, float lower, float z, Material front, Material stone, bool free = false)
        {
            var m = Of("BridgePier");
            float width = m.Width / m.scale, whole = m.Height / m.scale;
            // The picture begins at the road. Only the part between the two heights is there.
            Sheet(root, name + " front", front, x - width / 2f, x + width / 2f, lower, upper, z, new Rect(0f, 1f - (top - lower) / whole, 1f, (upper - lower) / whole), z < 1f);
            var sides = new AstraMesh();
            const float tile = Bay;
            void Side(float from, float to, float near, float far, float bright)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    int k = sides.Point(new Vector3(x + side * HalfPier, from, near), 0f, from / tile, Grey(bright));
                    sides.Point(new Vector3(x + side * HalfPier, to, near), 0f, to / tile, Grey(bright * 0.55f));
                    sides.Point(new Vector3(x + side * HalfPier, to, far), (far - near) / tile, to / tile, Grey(bright * 0.3f));
                    sides.Point(new Vector3(x + side * HalfPier, from, far), (far - near) / tile, from / tile, Grey(bright * 0.6f));
                    Facing(sides, k, k + 1, k + 2, k + 3, Vector3.right * side);
                }
            }
            float spring = top - Springing, back = z + BridgeBack - PierFront;
            if (upper > spring)
                Side(upper, Mathf.Max(spring, lower), z, free ? back : z + BridgeFront - PierFront, 0.85f);
            if (lower < spring)
                Side(Mathf.Min(spring, upper), lower, z, back, 0.7f);
            sides.Save(root, name + " sides", stone, z < 1f, Folder);
        }

        void Rail(Transform root, string name, float left, float right, float ground, float z = RailZ)
        {
            var m = Of("Balustrade");
            float tile = RailHeight * m.Width / m.Height;
            Sheet(root, name, materials["Rail"], left, right, ground, ground + RailHeight, z, new Rect((left - PierX) / tile, 0f, (right - left) / tile, 1f), true);
        }

        void Bridge(Transform root, Health[] bodies)
        {
            const float bottom = -11.4f;
            Build(root, "Bridge", new Piece(PierX, Cut, PierX, 0f, -Springing - 0.2f), BridgeFront, materials["Bridge arch"], materials["Bridge stone"], false, bodies);
            Pier(root, "Bank pier", PierX, 0f, 0f, bottom, PierFront, materials["Bridge pier"], materials["Bridge stone"]);
            Pier(root, "Bridge pier", NextPierX, 0f, 0f, bottom, PierFront, materials["Bridge pier"], materials["Bridge stone"]);
            Rail(root, "Bridge rail west", PierX + 0.6f, NextPierX - 0.6f, 0f);
            Rail(root, "Bridge rail east", NextPierX + 0.6f, Cut, 0f);
            // Posts over the piers carry the rail. They are the heads of piers.
            var post = materials["Bridge pier"];
            float width = Of("BridgePier").Width / Of("BridgePier").scale;
            foreach (var (x, ground) in new[] { (PierX, 0f), (NextPierX, 0f), (Hanging.Pier, Hanging.Top), (Hanging.Pier + Bay, Hanging.Top), (Hanging.Pier + 2f * Bay, Hanging.Top) })
                Sheet(root, "Rail post", post, x - width / 2f, x + width / 2f, ground, ground + RailHeight + 0.22f, RailZ - 0.12f, new Rect(0f, 1f - (RailHeight + 0.22f) / 11.733f, 1f, (RailHeight + 0.22f) / 11.733f), true);
        }

        /// <summary>What was cut out of the bridge: pieces on the ground, and others that never came down.</summary>
        void Debris(Transform root, Health[] bodies)
        {
            Material arch = materials["Bridge arch"], pier = materials["Bridge pier"], stone = materials["Bridge stone"];
            Build(root, "Fallen piece", Fallen, BridgeFront - 0.1f, arch, stone, true, bodies, true);
            Build(root, "Barrier", Barrier, BridgeFront - 0.1f, arch, stone, true, bodies, true);
            // The third pier, cut off low.
            Pier(root, "Stump", Stump.Pier, 0f, Stump.Top, LowPath - 5f, PierFront, pier, stone, true);
            var cap = new AstraMesh();
            int k = cap.Point(new Vector3(Stump.Left, Stump.Top + 0.004f, PierFront), 0f, 0f, Grey(1.3f));
            cap.Point(new Vector3(Stump.Right, Stump.Top + 0.004f, PierFront), 1.6f / Bay, 0f, Grey(1.3f));
            cap.Point(new Vector3(Stump.Right, Stump.Top + 0.004f, BridgeBack), 1.6f / Bay, 4.8f / Bay, Grey(0.9f));
            cap.Point(new Vector3(Stump.Left, Stump.Top + 0.004f, BridgeBack), 0f, 4.8f / Bay, Grey(0.9f));
            Facing(cap, k, k + 1, k + 2, k + 3, Vector3.up);
            Grounded(cap.Save(root, "Stump cut", stone, true, Folder), Stump.Top, bodies);

            for (int i = 0; i < Stones.Length; i++)
                Build(root, StoneName(i), Stones[i], BridgeFront, arch, stone, true, bodies);
            Build(root, "Hanging bridge", Hanging, BridgeFront, arch, stone, true, bodies);
            Rail(root, "Hanging rail", Hanging.Pier + 0.6f, Hanging.Right, Hanging.Top);

            // The bridge once swung back toward the viaduct on the left. One piece of it hangs on the way.
            Material farArch = materials["Far arch"], farPier = materials["Far pier"], farStone = materials["Far stone"];
            var way = new Piece(9.2f, 20.6f, 12.4f, -1.2f, -1.2f - Springing - 0.2f);
            Build(root, "Far piece west", way, 34f, farArch, farStone, false, bodies);
            Pier(root, "Far pier west", way.Pier, way.Top, way.Top, way.Top - 9.5f, 33.6f, farPier, farStone);

            // Loose stones around the pieces that came down.
            var blocks = new AstraMesh();
            for (int i = 0; i < 26; i++)
            {
                bool front = i % 3 != 0;
                float x = R(NextPierX + 1f, 33.5f), z = front ? R(-1.55f, -1.2f) : R(1.4f, 3.4f);
                if (front && (x < Fallen.Right && x > Fallen.Left || x > Stump.Left - 0.2f && x < Stump.Right + 0.2f))
                    z -= 0.55f;
                Ashlar(blocks, new Vector3(x, LowPath + R(-0.08f, 0.06f), z), new Vector3(R(0.3f, 0.8f), R(0.22f, 0.42f), R(0.25f, 0.45f)) * (front ? 0.6f : 1f), Quaternion.Euler(R(-14f, 14f), R(-50f, 50f), R(-20f, 20f)));
            }
            // Chips that hang between the stones, too small and too far back to be taken for steps.
            for (int i = 0; i < 16; i++)
                Ashlar(blocks, new Vector3(R(28.5f, 43f), R(-2.2f, 0.6f), R(3.4f, 6.5f)), new Vector3(R(0.16f, 0.42f), R(0.14f, 0.3f), R(0.16f, 0.36f)), Quaternion.Euler(R(-40f, 40f), R(-60f, 60f), R(-40f, 40f)));
            blocks.Save(root, "Loose stones", stone, true, Folder);
        }

        /// <summary>A squared stone. Each face shows one stone of the masonry.</summary>
        void Ashlar(AstraMesh mesh, Vector3 at, Vector3 size, Quaternion turn)
        {
            float bright = R(0.75f, 1.05f);
            foreach (var (normal, up) in new[] { (Vector3.up, Vector3.forward), (Vector3.back, Vector3.up), (Vector3.right, Vector3.up), (Vector3.left, Vector3.up), (Vector3.down, Vector3.forward) })
            {
                var side = Vector3.Cross(normal, up);
                // The picture has 16 courses of 8 stones. Every second course lies half a stone on.
                int row = random.Next(16), column = random.Next(7);
                float u = (column + (row % 2 == 0 ? 0f : 0.5f)) / 8f, v = row / 16f;
                Vector3 Corner(float a, float b) => at + turn * Vector3.Scale(normal * 0.5f + side * (a - 0.5f) + up * (b - 0.5f), size);
                var tint = Grey(bright * (normal.y > 0.5f ? 1.15f : 0.8f));
                int k = mesh.Point(Corner(0f, 0f), u + 0.004f, v + 0.004f, tint);
                mesh.Point(Corner(1f, 0f), u + 0.121f, v + 0.004f, tint);
                mesh.Point(Corner(1f, 1f), u + 0.121f, v + 0.0585f, tint);
                mesh.Point(Corner(0f, 1f), u + 0.004f, v + 0.0585f, tint);
                Facing(mesh, k, k + 1, k + 2, k + 3, turn * normal);
            }
        }

        // ------------------------------------------------------------------------------------------------------------
        // Trees and growth

        void Trees(Transform root)
        {
            // A dark trunk close to the camera hides the way out. It starts below the picture.
            Fir(root, 1.9f, -3.2f, -3.3f, 0.57f, -0.7f, 12f, true, false);
            Fir(root, 5.4f, 0f, 4.2f, 0.34f, -0.3f, 12f, false, false);
            Fir(root, -1.4f, 0f, 3.9f, 0.36f, 0.3f, 12f, false, false);
            Fir(root, 9.1f, 0f, 4.4f, 0.3f, 0.4f, 2.4f, false, true);
            // On the path everything is broken off low, so nothing stands before the castle when the camera draws back.
            Fir(root, 42.3f, LowPath, 4.2f, 0.32f, 0.35f, 2.2f, false, true);
            // The ferns hide its foot, so the end of its shadow would lie on the path as a patch of its own.
            foreach (var part in root.GetChild(root.childCount - 1).GetComponentsInChildren<MeshRenderer>())
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Undergrowth(Transform root)
        {
            const float west = PierX - 0.9f, east = NextPierX + 1f;
            var verge = new AstraMesh();
            Verge(verge, -12f, west, x => Front(x, false) - 0.18f, 0f, false, 0.8f, 1f);
            Verge(verge, -12f, west - 0.6f, x => 3.45f + AstraForest.Wave(x), 0f, true, 1.5f, 2.4f);
            Verge(verge, east, RoomWidth + 12f, x => Front(x, false) - 0.18f, LowPath, false, 0.8f, 1f);
            Verge(verge, east, RoomWidth + 12f, x => 3.6f + AstraForest.Wave(x), LowPath, true, 1.3f, 2f);
            verge.Save(root, "Ferns", materials["Fringe"], false, Folder);

            var rows = new ForestStage.Tufts(33107);
            var tufts = new AstraMesh();
            Lip(rows, tufts, -3.5f, west + 0.1f, 0f, false);
            Lip(rows, tufts, east + 0.2f, RoomWidth + 5f, LowPath, false);
            Rear(rows, tufts, -3.5f, west - 0.8f, 0f, 2.6f, 1f);
            Rear(rows, tufts, east + 0.4f, RoomWidth + 5f, LowPath, 2.9f, 0.9f);
            // Grass between the first stones of the paving, and on what lies on the ground longest.
            void Tuft(float start, float end, float ground, float z, float width, float step) => rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end,
                Depth = _ => z - R(0f, 0.15f), Surface = ground, Width = new(width * 0.6f, width), Step = new(step, step * 1.8f), Cells = ForestStage.Tufts.Low, Crop = true,
                Band = new(0.45f, 0.68f), MaxTop = ground + 0.32f, Dip = 0.08f, Value = new(0.8f, 1f), Foot = 0.45f, Roll = 6f });
            Tuft(8.2f, 11.4f, 0f, 1.5f, 0.6f, 0.9f);
            Tuft(8.8f, 11.8f, 0f, -0.9f, 0.5f, 1.1f);
            Tuft(Fallen.Left + 0.1f, Fallen.Right + 0.2f, LowPath, BridgeFront - 0.3f, 0.8f, 0.45f);
            Tuft(Stump.Left - 0.3f, Stump.Right + 0.3f, LowPath, PierFront - 0.15f, 0.8f, 0.45f);
            Tuft(Barrier.Left - 0.2f, RoomWidth + 5f, LowPath, BridgeFront - 0.3f, 0.8f, 0.45f);
            tufts.Save(root, "Tufts", materials["Tufts"], false, Folder);

            var stones = new AstraMesh();
            var leaves = new AstraMesh();
            for (int i = 0; i < 70; i++)
            {
                bool low = i % 2 == 0;
                float x = low ? R(east + 0.4f, RoomWidth + 5f) : R(-5f, west - 1f);
                Boulder(stones, new Vector3(x, (low ? LowPath : 0f) - 0.04f, R(3.2f, 4.4f)), R(0.11f, 0.6f), Color.white);
            }
            for (int i = 0; i < 120; i++)
            {
                bool low = i % 2 == 0;
                float x = low ? R(30.5f, Barrier.Left) : R(-4f, west), z = R(0f, 1f) > 0.5f ? R(-1.2f, -0.5f) : R(0.6f, 2.4f), ground = low ? LowPath : 0f;
                if (i % 3 == 0)
                    Boulder(stones, new Vector3(x, ground - 0.01f, z), R(0.04f, 0.13f), Color.white);
                int scatter = random.Next(1, 5);
                for (int j = 0; j < scatter; j++)
                    Leaf(leaves, new Vector3(x + R(-0.4f, 0.4f), ground + 0.02f, z + R(-0.14f, 0.14f)));
            }
            stones.Save(root, "Outcrops", materials["Scree"], true, Folder);
            leaves.Save(root, "Autumn leaves", materials["Litter"], false, Folder);
        }

        static void Air(Transform root)
        {
            var ember = Halo("Embers", 2.4f, 1.6f, 0);
            Specks(root, "Embers", ember, new Vector3(27f, 3f, 0.8f), new Vector3(58f, 14f, 9f), 95, 6161, new Color(1f, 0.42f, 0.10f, 0.9f),
                new Vector2(0.03f, 0.075f), new Vector2(5f, 9f), new Vector3(-0.55f, 0.28f, 0f), 0.5f);
            Sheet(root, "Overlook path mist", Mist("Overlook path mist", new Color(0.46f, 0.20f, 0.42f, 0.30f), 0.9f, new Vector2(14f, 1.6f), 0.09f, 0.8f, 0), NextPierX, 60f, LowPath, LowPath + 2.2f, 2.6f);
        }
    }
}
