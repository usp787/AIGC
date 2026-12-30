using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AIGC.Editor.CastleKit;

namespace AIGC.Editor
{
    /// <summary>
    /// Seeds GreatGate.unity, the terrace in front of the castle: one gate of 21 units, seen from the front, under a sky as
    /// a thermal camera sees it. The camera follows the player as in other rooms and draws back when the gate opens. Also
    /// builds the player with every room from the village to the entrance hall.
    /// The saved scene is the editable source. <see cref="Rebuild"/> replaces it, so use that only for a reset.
    /// Outputs stay in GreatGate.unity and Castle/Generated. The shared build list is preserved.
    /// </summary>
    public static class GreatGateRoom
    {
        public const string ScenePath = Scenes + "GreatGate.unity";
        public const string BuildPath = "Builds/Phase4C-Castle/AIGC.exe";
        public const string FromForest = "From the forest", FromHall = "From the entrance hall";

        // Start tuning here. The scene keeps the camera values on "Side camera" and the gate under "Scenery/Gate".
        /// <summary>1 is 90 pixels of the painting per unit: 21 units to the tip of the spire, leaves of 12 units.</summary>
        const float GateSize = 1f;
        const float GateX = 27f, GateZ = 4f, EndX = 47f, SpawnX = 3.4f;
        const float WallZ = 5.2f, RailZ = 4.6f, TerraceEdge = 5f;
        const float WestWallStart = 11f, EastWallEnd = 2f * GateX - WestWallStart;
        /// <summary>The terrace ends here, at a parapet.</summary>
        const float EastEdge = EndX + 0.6f;

        /// <summary>Foot and top of a wall that stands with its back to the burning sky.</summary>
        static readonly Color ShadeFoot = new(0.44f, 0.36f, 0.56f), ShadeTop = new(0.86f, 0.70f, 0.80f);
        static readonly Color SkyRim = new(1.5f, 0.52f, 0.10f);
        static readonly Vector4 Sun = new(GateX + 14f, 34f, 90f);

        [MenuItem("Tools/AIGC/Castle/Rebuild great gate")]
        static void RebuildMenu()
        {
            if (EditorUtility.DisplayDialog("Castle", "Replace GreatGate.unity and lose every edit made in it?", "Replace", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        [MenuItem("Tools/AIGC/Castle/Build Windows player")]
        public static void Build()
        {
            ProjectChecks.Run();
            string[] path = { VillageStreet.ScenePath, HeroineForest.ScenePath, FallenTrees.ScenePath, ScenePath, GrandHall.ScenePath };
            foreach (string scene in path)
            {
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                    throw new InvalidOperationException($"{scene} is missing.");
            }
            string[] skipped = path.Append(HeroineForest.SourceScene).Append(ForestEncounterBuilder.ScenePath).ToArray();
            WindowsBuild.BuildScenes(path.Concat(EditorBuildSettings.scenes.Where(s => s.enabled && !skipped.Contains(s.path))
                .Select(s => s.path)).ToArray(), BuildPath);
        }

        /// <summary>Seeds both castle rooms.</summary>
        public static void Install()
        {
            Rebuild();
            GrandHall.Rebuild();
        }

        public static void Rebuild()
        {
            Prepare();
            var scene = NewScene();
            var room = new GameObject("GreatGate");
            var player = Course(room.transform, 0f, EndX, SpawnX);
            var view = View(room.transform, player.transform, new Color(0.10f, 0.05f, 0.17f), v =>
            {
                v.Usual = new RevealCamera.Framing(ForestEncounterBuilder.CameraDistance, 0.145f, 5f);
                v.Shown = new RevealCamera.Framing(47f, 0.105f, 2f);
                v.Focus = GateX;
                v.Centre = 0.95f;
                v.RevealTime = 2.2f;
                v.Limits = new Vector2(0f, EastEdge + 0.9f);
            });
            var scenery = Child(room.transform, "Scenery");
            Distance(Child(scenery, "Distance"));
            Terrace(Child(scenery, "Terrace"), player);
            CurtainWall(Child(scenery, "Curtain wall"));
            Gate(Child(scenery, "Gate"), view);
            WestTrees(Child(scenery, "Trees"));
            Lights(Child(room.transform, "Lighting"), player.transform);
            Air(Child(scenery, "Air"));

            var passages = Child(room.transform, "Passages");
            Entry(passages, FromForest, SpawnX, 1);
            // In front of the closed gate, with the way back to the forest before her.
            Entry(passages, FromHall, GateX, -1);
            // No key: the trunk at the edge of the forest hides the step.
            Exit<RoomExit>(passages, "To the fallen trees", 0.05f, 0.95f, "FallenTrees", FallenTrees.FromCastle, "Return to the forest", new Vector3(-8f, 0f, 0f)).Automatic = true;
            State(room, player, $"The castle gate. Go up to it and press {Interaction.Keys}.");
            Save(scene, ScenePath);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Far away

        static void Distance(Transform root)
        {
            var sky = Shaded("Thermal sky", "AIGC/Thermal Sky");
            sky.SetTexture("_HeatMap", Picture("SkyHeat"));
            sky.SetTexture("_Palette", Picture("SkyPalette"));
            sky.SetColor("_Mist", new Color(0.23f, 0.12f, 0.36f));
            sky.SetVector("_MistSpan", new Vector4(0.24f, 0.47f));
            sky.SetFloat("_Contrast", 1.12f);
            sky.SetFloat("_Level", -0.04f);
            sky.SetFloat("_Brightness", 1f);
            // Red only. More green turns the yellow into lemon.
            sky.SetColor("_Glow", new Color(0.5f, 0.05f, 0f));
            Keep(sky);
            // One picture is 150 units wide and repeats, so every screen is filled.
            const float width = 150f;
            Sheet(root, "Thermal sky", sky, GateX - width, GateX + width, -16f, 50f, 90f, new Rect(-0.5f, 0f, 2f, 1f));

            // The keep behind the wall, sunk in the haze.
            var towers = Painted("Castle towers", "CastleTowers", 2, new Color(0.62f, 0.36f, 0.78f), new Color(0.46f, 0.28f, 0.56f), new Vector2(2f, 26f), "CastleTowersRelief");
            towers.SetColor("_OwnLight", new Color(1.6f, 0.9f, 0.35f));
            Rim(towers, SkyRim * 0.8f, 3f);
            Keep(towers);
            var m = Of("CastleTowers");
            const float unit = 36f, keepX = GateX + 16f, foot = -3.5f;
            Sheet(root, "Castle towers", towers, keepX + (m.left - 1764f) / unit, keepX + (m.right - 1764f) / unit, foot, foot + m.Height / unit, 42f);

            // The forest far below the terrace, in the colours of this sky.
            var pines = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/BackdropMidPinesNearNeon.mat").GetTexture("_BaseMap");
            var farPines = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Forest/Materials/BackdropMidPinesFarNeon.mat").GetTexture("_BaseMap");
            var far = Plain("Pines far", new Color(0.42f, 0.20f, 0.46f, 0.92f), 4, farPines);
            var near = Plain("Pines near", new Color(0.20f, 0.10f, 0.26f, 1f), 7, pines);
            foreach (float x in new[] { -32f, 2f, 36f, 70f })
                Sheet(root, "Pines far", far, x - 18f, x + 18f, -9.5f, 7.5f, 36f + x * 0.004f);
            foreach (var (x, mirrored) in new[] { (-15f, false), (8f, true), (60f, false), (83f, true) })
                Sheet(root, mirrored ? "Pines near mirrored" : "Pines near", near, x - 12f, x + 12f, -6.5f, 6.8f, 17f + x * 0.004f, mirrored ? new Rect(1f, 0f, -1f, 1f) : null);
            Sheet(root, "Mist far", Mist("Mist far", new Color(0.36f, 0.17f, 0.46f, 0.85f), 0.9f, new Vector2(14f, 1.5f), 0.05f, 0.45f, 5), -70f, 124f, -8f, 9f, 32f);
            Sheet(root, "Mist near", Mist("Mist near", new Color(0.30f, 0.15f, 0.42f, 0.8f), 0.9f, new Vector2(9f, 1.4f), 0.07f, 0.55f, 9), -40f, 100f, -5f, 3.6f, 12f);
            // Under the parapet, where the hill falls away.
            Sheet(root, "Mist below", Mist("Mist below", new Color(0.26f, 0.13f, 0.38f, 1f), 1f, new Vector2(8f, 2f), 0.06f, 0.15f, 8), EastEdge - 6f, 110f, -18f, 1.5f, 13f);
        }

        static void Rim(Material material, Color color, float width)
        {
            material.SetVector("_Sun", Sun);
            material.SetColor("_RimColor", color);
            material.SetFloat("_RimWidth", width);
            material.SetVector("_RimReach", new Vector4(26f, 0.45f));
        }

        // ------------------------------------------------------------------------------------------------------------
        // Terrace

        static void Terrace(Transform root, GameObject player)
        {
            var paving = Shaded("Flagstones", "AIGC/Castle Floor");
            paving.SetTexture("_BaseMap", Picture("Flagstones"));
            paving.SetTexture("_ReliefMap", Picture("FlagstonesRelief"));
            paving.SetColor("_BaseColor", new Color(0.74f, 0.78f, 1f));
            paving.SetFloat("_Relief", 0.8f);
            paving.SetFloat("_Smoothness", 0.55f);
            paving.SetFloat("_Contact", 0.75f);
            paving.SetFloat("_Mirror", 0.85f);
            paving.SetColor("_MirrorTint", Color.white);
            paving.SetColor("_MirrorRest", new Color(0.30f, 0.07f, 0.10f));
            paving.SetVector("_Planes", new Vector4(GateZ, WallZ));
            paving.SetFloat("_Blur", 0.0022f);
            paving.SetFloat("_Fade", 14f);
            paving.EnableKeyword("_PUDDLES");
            paving.SetFloat("_Puddles", 1f);
            paving.SetVector("_Wet", new Vector4(4.2f, 0.44f));
            Keep(paving);
            float[] rows = { TerraceEdge + 0.6f, 5f, 4f, 3f, 2f, 1f, 0f, -1f, -2f, -3.2f, -4.6f, -6.4f, -8.6f, -11f, -14f };
            var ground = Ground(root, "Flagstones", paving, -16f, EastEdge + 0.3f, rows, 1f, new Vector2(3.1f, 4.6f), 0f, (x, z) =>
            {
                // Brightest on the lane. The gate and the wall take the light of the sky from the stones in front of them.
                float lane = z > 0f ? Mathf.Lerp(1f, 0.72f, z / TerraceEdge) : Mathf.Lerp(1f, 0.22f, RigMath.Ease(Mathf.InverseLerp(-1.5f, -11f, z)));
                float wall = RigMath.Ease(Mathf.InverseLerp(WestWallStart - 3f, WestWallStart + 6f, x)) * RigMath.Ease(Mathf.InverseLerp(EastWallEnd + 3f, EastWallEnd - 6f, x));
                float patch = 0.86f + 0.28f * Mathf.PerlinNoise(x * 0.37f + 9f, z * 0.5f + 4f);
                float v = lane * patch * Mathf.Lerp(1f, 0.55f, wall);
                if (z > GateZ + 0.1f && Mathf.Abs(x - GateX) < 5f)
                    return new Color(0f, 0f, 0f, 0f); // Behind the threshold it gets dark.
                return new Color(v, v * Mathf.Lerp(1f, 0.96f, wall), v * Mathf.Lerp(1f, 1.08f, wall), Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(-6f, -13f, z)));
            });
            ground.gameObject.AddComponent<AstraGrounding>().Bodies = new[] { player.GetComponent<Health>() };

            var stone = Painted("Balustrade", "Balustrade", 12, new Color(0.40f, 0.30f, 0.46f), new Color(0.66f, 0.50f, 0.60f), new Vector2(0f, 1.3f), "BalustradeRelief");
            stone.SetFloat("_Relief", 0.8f);
            stone.SetFloat("_LampShare", 0.5f);
            Rim(stone, SkyRim * 1.3f, 7f);
            Keep(stone);
            var m = Of("Balustrade");
            const float high = 1.24f;
            float tile = high * m.Width / m.Height;
            // Each run ends behind the pier at the end of the wall.
            foreach (var (name, left, right) in new[] { ("West balustrade", -16f, WestWallStart - 0.8f), ("East balustrade", EastWallEnd + 0.8f, EastEdge) })
                Sheet(root, name, stone, left, right, 0f, high, RailZ, new Rect(0f, 0f, (right - left) / tile, 1f), true);

            // From the corner to the camera. It ends the walk.
            var side = Painted("Side balustrade", "Balustrade", 41, new Color(0.30f, 0.22f, 0.36f), new Color(0.54f, 0.40f, 0.50f), new Vector2(0f, 1.3f), "BalustradeRelief");
            side.SetFloat("_LampShare", 0.5f);
            Keep(side);
            var run = new AstraMesh();
            float[] along = { RailZ, 1f, -2f, -5f, -8f, -12f };
            for (int i = 0; i < along.Length; i++)
            {
                int k = run.Point(new Vector3(EastEdge, 0f, along[i]), (RailZ - along[i]) / tile, 0f, Color.white);
                run.Point(new Vector3(EastEdge, high, along[i]), (RailZ - along[i]) / tile, 1f, Color.white);
                if (i > 0)
                    run.Quad(k - 2, k - 1, k + 1, k);
            }
            run.Save(root, "Side balustrade", side, false, Output).receiveShadows = false;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Walls and gate

        static void CurtainWall(Transform root)
        {
            var stone = Painted("Curtain wall", "CurtainWall", 14, ShadeFoot * 0.92f, new Color(0.72f, 0.54f, 0.68f), new Vector2(0f, 10f), "CurtainWallRelief");
            stone.SetFloat("_Relief", 0.6f);
            stone.SetFloat("_LampShare", 0.5f);
            Rim(stone, SkyRim, 4f);
            Keep(stone);
            var m = Of("CurtainWall");
            float width = m.Width / m.scale, height = m.Height / m.scale;
            void Wing(string name, float left, float right) =>
                Sheet(root, name, stone, left, right, 0f, height, WallZ, new Rect(left / width, 0f, (right - left) / width, 1f));
            Wing("West wing", WestWallStart, GateX - 4f);
            Wing("East wing", GateX + 4f, EastWallEnd);

            var pier = Painted("Wall pier", "GatePier", 15, ShadeFoot, ShadeTop * 0.9f, new Vector2(0f, 12f), "GatePierRelief");
            pier.SetFloat("_Relief", 0.6f);
            pier.SetFloat("_LampShare", 0.5f);
            Rim(pier, SkyRim, 4f);
            Keep(pier);
            foreach (float x in new[] { WestWallStart, EastWallEnd })
                Standing(root, "Wall pier", pier, "GatePier", x, WallZ - 0.3f, 112f);
        }

        static void Gate(Transform root, RevealCamera view)
        {
            float unit = Of("GreatGate").scale / GateSize;
            var stone = Painted("Great gate", "GreatGate", 20, ShadeFoot, ShadeTop, new Vector2(0f, 17f * GateSize), "GreatGateRelief");
            stone.SetFloat("_Relief", 0.7f);
            stone.SetFloat("_LampShare", 0.62f);
            stone.SetColor("_OwnLight", new Color(1.5f, 1.15f, 0.7f));
            Rim(stone, SkyRim, 4.5f);
            Keep(stone);
            // No shadow: it would reach over the whole terrace and end where the shadows of the camera end.
            Standing(root, "Great gate", stone, "GreatGate", GateX, GateZ, unit);

            var wood = Painted("Gate leaves", "GreatGateDoor", 18, new Color(0.62f, 0.50f, 0.62f), new Color(0.72f, 0.60f, 0.66f), new Vector2(0f, 12f * GateSize), "GreatGateDoorRelief");
            wood.SetFloat("_Relief", 0.9f);
            wood.SetFloat("_LampShare", 0.6f);
            Keep(wood);
            var m = Of("GreatGateDoor");
            float hinge = m.half / unit;
            Transform Leaf(string name, int side)
            {
                var leaf = Child(root, name);
                // Deep enough that its back edge stays behind the stone when it stands open.
                leaf.position = new Vector3(GateX + side * hinge, 0f, GateZ + 0.2f);
                // From the seam to a little past the hinge, behind the stone.
                float seam = -side * hinge, edge = side * (m.Width / 2f / unit - hinge);
                float height = (m.foot - m.top) / unit;
                var half = side < 0 ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f);
                Sheet(leaf, name, wood, Mathf.Min(seam, edge), Mathf.Max(seam, edge), 0f, height, 0f, half);
                return leaf;
            }
            var gate = Exit<GreatGate>(root, "Great gate", GateX - 2.4f, GateX + 2.4f, "GrandHall", GrandHall.FromGate, "Open the gate", new Vector3(GateX, 0f, GateZ + 8f));
            gate.Left = Leaf("Gate leaf west", -1);
            gate.Right = Leaf("Gate leaf east", 1);
            gate.View = view;
            gate.Dust = Rubble(root);
            Dark(root, hinge);

            foreach (int side in new[] { -1, 1 })
            {
                var glows = Enumerable.Range(0, 3).Select(i =>
                {
                    var g = Of("GreatGate");
                    int k = (side < 0 ? 0 : 3) + i;
                    var at = new Vector3(GateX + (g.points[k * 2] - g.axis) / unit, (g.foot - g.points[k * 2 + 1]) / unit, GateZ - 0.05f);
                    return (Renderer)Glow(root, "Lantern glow", Halo("Lantern glow", 0.7f, 2.2f, 22), at, Vector2.one * 1.7f, Amber);
                }).ToArray();
                var low = Lamp(root, $"Lanterns {(side < 0 ? "west" : "east")}", new Vector3(glows[2].transform.position.x, 3.6f, GateZ - 1.5f), Amber, 9f, 9f);
                Flicker(low, 0.16f, 3.2f, glows);
                Lamp(root, $"High lanterns {(side < 0 ? "west" : "east")}", new Vector3(glows[0].transform.position.x, 7.5f, GateZ - 1.4f), Amber, 5f, 8f);
            }
        }

        /// <summary>What the open gate shows: nothing. A black box behind the doorway.</summary>
        static void Dark(Transform root, float hinge)
        {
            float left = GateX - hinge - 0.35f, right = GateX + hinge + 0.35f, top = 13f * GateSize, near = GateZ + 0.35f, far = GateZ + 7f;
            var mesh = new AstraMesh();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int k = mesh.Point(a, 0f, 0f, Color.white);
                mesh.Point(b, 0f, 1f, Color.white);
                mesh.Point(c, 1f, 1f, Color.white);
                mesh.Point(d, 1f, 0f, Color.white);
                mesh.Quad(k, k + 1, k + 2, k + 3);
            }
            foreach (float x in new[] { left, right })
                Quad(new Vector3(x, 0f, near), new Vector3(x, top, near), new Vector3(x, top, far), new Vector3(x, 0f, far));
            Quad(new Vector3(left, top, near), new Vector3(left, top, far), new Vector3(right, top, far), new Vector3(right, top, near));
            Quad(new Vector3(left, 0f, far), new Vector3(left, top, far), new Vector3(right, top, far), new Vector3(right, 0f, far));
            Quad(new Vector3(left, 0f, TerraceEdge), new Vector3(left, 0f, far), new Vector3(right, 0f, far), new Vector3(right, 0f, TerraceEdge));
            mesh.Save(root, "Dark passage", Plain("Dark passage", Color.black, 0), false, Output).receiveShadows = false;
        }

        /// <summary>Dust that the leaves shake out of the arch. It is gone before the dark behind them is wide enough to show it.</summary>
        static ParticleSystem Rubble(Transform root)
        {
            var dust = Specks(root, "Dust of the gate", Halo("Gate dust", 0.55f, 1.3f, 0), new Vector3(GateX, 9.6f * GateSize, GateZ - 0.25f), new Vector3(6f, 3f, 0.3f),
                60, 9001, new Color(0.6f, 0.42f, 0.32f, 0.3f), new Vector2(0.03f, 0.09f), new Vector2(0.6f, 1.1f), new Vector3(0f, -0.6f, -0.35f), 0.25f);
            var main = dust.main;
            main.loop = false;
            main.prewarm = false;
            main.playOnAwake = false;
            main.duration = 0.4f;
            main.gravityModifier = 0.12f;
            var emission = dust.emission;
            emission.rateOverTime = 40f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 34) });
            return dust;
        }

        /// <summary>The last trees of the forest. The meshes come from the fallen trees.</summary>
        static void WestTrees(Transform root)
        {
            const string forest = "Assets/_Project/Forest/";
            void Fir(string name, Vector3 position, float turn, float size)
            {
                var tree = Child(root, name);
                tree.SetPositionAndRotation(position, Quaternion.Euler(0f, turn, 0f));
                tree.localScale = Vector3.one * size;
                foreach (var (part, material) in new[] { ("Bark", "Trunks"), ("Canopy", "Sprays") })
                {
                    var body = new GameObject($"{part} {name}", typeof(MeshFilter), typeof(MeshRenderer));
                    body.transform.SetParent(tree, false);
                    body.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{forest}FallenTrees/Generated/{part} {name}.asset")
                        ?? throw new InvalidOperationException($"Missing the mesh {part} {name} of the fallen trees.");
                    body.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{forest}Astra/Generated/{material}.mat");
                }
            }
            // The first is the dark one at the edge of the room. Its foot lies below the picture.
            Fir("Fir 02", new Vector3(0.9f, -3.2f, -3.3f), 0f, 1f);
            Fir("Fir 07", new Vector3(3.9f, 0f, 3.6f), 40f, 0.95f);
            Fir("Fir 36", new Vector3(-3.6f, 0f, 3.2f), 150f, 1.05f);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Light and air

        static void Lights(Transform root, Transform player)
        {
            Ambient(new Color(0.40f, 0.26f, 0.50f), new Color(0.42f, 0.24f, 0.36f), new Color(0.12f, 0.07f, 0.13f));
            // The sky is brightest behind the castle, so the shadows fall toward the camera.
            var glow = Child(root, "Burning sky").gameObject.AddComponent<Light>();
            glow.type = LightType.Directional;
            glow.color = new Color(1f, 0.60f, 0.38f);
            glow.intensity = 1.35f;
            glow.shadows = LightShadows.Soft;
            glow.shadowStrength = 0.85f;
            glow.lightmapBakeType = LightmapBakeType.Realtime;
            glow.transform.rotation = Quaternion.Euler(34f, 202f, 0f);
            Tone(root, player, glow, new Color(0.90f, 0.76f, 0.94f), new Color(0.62f, 0.20f, 0.03f));
            Volume(root, "GateVolume", profile =>
            {
                var bloom = Effect<Bloom>(profile);
                bloom.threshold.Override(0.92f);
                bloom.intensity.Override(0.65f);
                bloom.scatter.Override(0.68f);
                var color = Effect<ColorAdjustments>(profile);
                color.postExposure.Override(0.1f);
                color.contrast.Override(10f);
                color.saturation.Override(2f);
                var vignette = Effect<Vignette>(profile);
                vignette.intensity.Override(0.33f);
                vignette.smoothness.Override(0.5f);
            });
        }

        static void Air(Transform root)
        {
            var ember = Halo("Embers", 2.4f, 1.6f, 0);
            Specks(root, "Embers", ember, new Vector3(GateX - 1f, 5f, 0.5f), new Vector3(60f, 11f, 8f), 95, 5151, new Color(1f, 0.42f, 0.10f, 0.9f),
                new Vector2(0.03f, 0.075f), new Vector2(5f, 9f), new Vector3(-0.55f, 0.28f, 0f), 0.5f);
            Sheet(root, "Ground mist", Mist("Ground mist", new Color(0.46f, 0.20f, 0.42f, 0.30f), 0.9f, new Vector2(16f, 1.6f), 0.09f, 0.8f, 0), -16f, EastEdge, 0f, 2.2f, GateZ - 0.6f);
        }
    }
}
