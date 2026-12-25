using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// The stage lighting pass of VillageStreet, after the one of ForestHeroine (<see cref="ForestStage"/>). The scenery is
    /// painted and flat, so the pass first makes the paintings take light: cool evening shade on the fronts, warm lamps
    /// that pick out the brushwork, panes that shine, a rim of sunset on the roofs. A low sun behind the houses then throws
    /// their outlines onto the street and leaves the gaps between them bright. The lamps cast the characters' shadows.
    /// Shafts, dust, haze and a stage volume complete it. <see cref="StageLighting"/> switches the whole pass at runtime.
    /// It replaces only Scenery/Stage lighting in VillageStreet and the assets in Village/Stage/Generated. The layers, lamps
    /// and everything else in the scene stay as they were saved.
    /// </summary>
    public static class VillageStage
    {
        public const string Scene = VillageStreet.ScenePath;
        public const string Root = VillageStreet.Root + "/Stage";
        public const string Output = Root + "/Generated";
        public const string LightingGroup = "Stage lighting";
        public const string VolumePath = Root + "/StageVolume.asset";

        /// <summary>The painted sun, in pixels of the joined painting.</summary>
        static readonly Vector2 PaintedSun = new(4022f, 655f);
        /// <summary>Down, and to the right, as degrees. A lower sun puts more of the lane into the shade of the houses.</summary>
        static readonly Vector2 SunAngle = new(41f, 158f);
        static readonly Color Amber = new(1f, 0.62f, 0.28f), SunColor = new(1f, 0.69f, 0.42f);

        // Pictures from back to front. They stay below 2500, where render queues stop counting as solid.
        const int GlowOrder = 1, HillOrder = 2, HazeOrder = 3, FieldOrder = 4, FrontOrder = 5, SmokeOrder = 6, ForgeOrder = 7, DoorOrder = 8;
        static int Queue(int order) => (int)RenderQueue.AlphaTest + order;

        [MenuItem("Tools/AIGC/Village/Install stage lighting")]
        static void InstallMenu()
        {
            if (EditorUtility.DisplayDialog("Village", "Replace the Stage lighting group in VillageStreet?", "Install", "Cancel")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                InstallLighting();
        }

        public static void InstallLighting()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder(Root, "Generated");
            ConfigureRelief("StreetRelief", 8192, TextureWrapMode.Clamp);
            ConfigureRelief("ForgeRelief", 1024, TextureWrapMode.Clamp);
            ConfigureRelief("CobblesRelief", 1024, TextureWrapMode.Repeat);

            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var room = Object.FindAnyObjectByType<CombatRoom>()
                ?? throw new InvalidOperationException($"{Scene} has no CombatRoom.");
            var scenery = room.transform.Find("Scenery")
                ?? throw new InvalidOperationException($"{Scene} has no Scenery.");
            var previous = scenery.Find(LightingGroup);
            if (previous)
                Object.DestroyImmediate(previous.gameObject);
            var root = Child(scenery, LightingGroup);

            MeshRenderer Find(string name) => scenery.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == name);
            Light Lit(string path) => scenery.Find(path)?.GetComponent<Light>()
                ?? throw new InvalidOperationException($"{Scene} has no light Scenery/{path}.");
            var front = Find("Street front");
            var forge = Find("Forge picture");

            var sun = Sunset(root);
            var stage = root.gameObject.AddComponent<StageLighting>();
            stage.Repainted = Repaint(scenery, Find, front, forge).ToArray();
            stage.Added = new[]
            {
                sun.gameObject,
                Outlines(root, stage.Repainted.Where(r => r.Renderer == front || r.Renderer == forge).ToArray()),
                Lanterns(root),
                Shafts(root),
                Air(root),
                Tone(root, room.Player.transform, sun, front, forge),
                StageVolume(root),
            };
            // Doors and flickers drive the lamps. The pass only makes them cast shadows.
            stage.Shadowed = new[]
            {
                Lit("Lamps/Tavern door"), Lit("Lamps/Tavern windows west"), Lit("Lamps/Tavern windows east"), Lit("Lamps/Church door"),
                Lit("Lamps/Gate lantern west"), Lit("Lamps/Gate lantern east"), Lit("Forge/Fire"),
            };
            stage.ShadowTier = 0;
            stage.ShadowedGain = 1f;
            // The pass has its own sun.
            stage.Dimmed = scene.GetRootGameObjects().Select(g => g.GetComponent<Light>()).Where(l => l && l.type == LightType.Directional).ToArray();
            stage.DimmedGain = 0f;
            stage.ReplacesAmbient = true;
            stage.AmbientSky = new Color(0.52f, 0.51f, 0.62f);
            stage.AmbientEquator = new Color(0.50f, 0.42f, 0.50f);
            stage.AmbientGround = new Color(0.15f, 0.12f, 0.15f);
            EditorUtility.SetDirty(stage);

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {Scene}.");
            Debug.Log("[Village] Stage lighting saved. Layers, lamps, other scenes and the build list preserved.");
        }

        // ------------------------------------------------------------------------------------------------------------
        // Pictures

        static IEnumerable<StageLighting.Repaint> Repaint(Transform scenery, Func<string, MeshRenderer> find, MeshRenderer front, MeshRenderer forge)
        {
            // The sky keeps its brightness at the sun and loses some overhead, so the light has a direction.
            var sky = Painted("Sky", "StreetSky", 0);
            sky.SetColor("_Shade", new Color(1f, 0.89f, 0.82f));
            sky.SetColor("_ShadeTop", new Color(0.72f, 0.68f, 0.84f));
            sky.SetVector("_ShadeSpan", new Vector4(VillageStreet.Behind(VillageStreet.At(0, 0f, 640f), VillageStreet.SkySpeed).y,
                VillageStreet.Behind(VillageStreet.At(0, 0f, 60f), VillageStreet.SkySpeed).y));
            sky.SetFloat("_Boost", 0.3f);
            sky.SetFloat("_BoostStart", 0.72f);
            yield return Use(find("Sky"), sky);

            var hills = Painted("Hills", "StreetHills", HillOrder);
            hills.SetColor("_Shade", new Color(0.90f, 0.80f, 0.86f));
            hills.SetColor("_ShadeTop", new Color(0.90f, 0.80f, 0.86f));
            Rim(hills, new Color(0.55f, 0.30f, 0.10f), 4f, 30f, 0.1f);
            yield return Use(find("Hills"), hills);

            // The last sun still lies on the wheat.
            var fields = Painted("Fields", "StreetFields", FieldOrder);
            fields.SetColor("_Shade", new Color(0.93f, 0.80f, 0.76f));
            fields.SetColor("_ShadeTop", new Color(1f, 0.88f, 0.76f));
            fields.SetVector("_ShadeSpan", new Vector4(0.5f, 3.5f));
            fields.SetFloat("_Boost", 0.25f);
            yield return Use(find("Fields"), fields);

            var street = Painted("Street front", "StreetFront", FrontOrder);
            InShade(street, "StreetRelief");
            street.SetColor("_OwnLight", new Color(1.25f, 1.02f, 0.74f));
            // The pavement ends 0.7 m up in the picture. Its own low outline shades the first metre of the street.
            street.SetVector("_Pavement", new Vector4(0.72f, 3.05f, 0.75f));
            Rim(street, new Color(1.05f, 0.50f, 0.17f), 4.5f, 20f, 0.35f);
            yield return Use(front, street);

            var smithy = Painted("Forge picture", "Forge", ForgeOrder);
            InShade(smithy, "ForgeRelief");
            smithy.SetFloat("_LampShare", 0.5f);
            Rim(smithy, new Color(1.1f, 0.53f, 0.18f), 6.5f, 20f, 0.35f);
            yield return Use(forge, smithy);

            foreach (string name in new[] { "Tavern door", "Church door" })
            {
                var door = Painted(name, name.Replace(" d", "D"), DoorOrder);
                InShade(door, null);
                foreach (var leaf in scenery.Find($"Doors/{name}").GetComponentsInChildren<MeshRenderer>(true))
                    yield return Use(leaf, door);
            }

            // The same plume, darker and with a warm side.
            var plume = find("Forge smoke");
            var smoke = Shaded("Forge smoke", "AIGC/Painted Flow");
            smoke.CopyPropertiesFromMaterial(plume.sharedMaterial);
            smoke.SetColor("_BaseColor", new Color(1.1f, 0.88f, 0.86f, 1.5f));
            smoke.renderQueue = Queue(SmokeOrder);
            Keep(smoke);
            yield return Use(plume, smoke);

            yield return Use(find("Cobbled street"), StreetMaterial());
        }

        internal static Material StreetMaterial()
        {
            var stones = Shaded("Cobbled street", "AIGC/Village Street");
            VillageStreet.Cobbles(stones);
            // The low sun turns the moss brown, so it is greener here.
            stones.SetColor("_MossColor", new Color(0.28f, 0.375f, 0.17f));
            stones.SetColor("_BaseColor", new Color(0.95f, 0.97f, 1f));
            stones.SetFloat("_Relief", 0.6f);
            stones.SetFloat("_Smoothness", 0.42f);
            Keep(stones);
            return stones;
        }

        static StageLighting.Repaint Use(Renderer renderer, Material material)
        {
            Keep(material);
            return new StageLighting.Repaint { Renderer = renderer, Material = material };
        }

        static Material Painted(string name, string texture, int order)
        {
            var material = Shaded(name, "AIGC/Village Painted Lit");
            bool solid = order == 0;
            material.SetTexture("_BaseMap", Picture($"{VillageStreet.Root}/{texture}.png"));
            material.SetFloat("_SrcBlend", (float)(solid ? BlendMode.One : BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend", (float)(solid ? BlendMode.Zero : BlendMode.OneMinusSrcAlpha));
            material.SetVector("_Sun", Sun());
            material.renderQueue = solid ? (int)RenderQueue.Geometry : Queue(order);
            return material;
        }

        /// <summary>A front that turns its back to the sun: cool and dim, a little lighter where it sees more sky.</summary>
        static void InShade(Material material, string relief)
        {
            material.SetColor("_Shade", new Color(0.63f, 0.59f, 0.69f));
            material.SetColor("_ShadeTop", new Color(0.81f, 0.74f, 0.80f));
            material.SetVector("_ShadeSpan", new Vector4(0f, 8f));
            material.SetFloat("_LampShare", 0.42f);
            material.SetFloat("_LampKnee", 0.75f);
            if (relief == null)
                return;
            material.SetTexture("_ReliefMap", Picture($"{Root}/{relief}.png"));
            material.SetFloat("_Relief", 0.75f);
        }

        static void Rim(Material material, Color color, float width, float reach, float least)
        {
            material.SetColor("_RimColor", color);
            material.SetFloat("_RimWidth", width);
            material.SetVector("_RimReach", new Vector4(reach, least));
        }

        static Vector3 Sun() => VillageStreet.Behind(VillageStreet.At(0, PaintedSun.x, PaintedSun.y), VillageStreet.SkySpeed);

        // ------------------------------------------------------------------------------------------------------------
        // Lights

        static Light Sunset(Transform root)
        {
            var sun = Child(root, "Low sun").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = SunColor;
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.transform.rotation = Quaternion.Euler(SunAngle.x, SunAngle.y, 0f);
            return sun;
        }

        /// <summary>
        /// Copies of the street front and the forge that only cast shadows, in the outline of the painting. They are cut into
        /// cells of about a metre. A shadow cascade flattens corners that lie before its near plane, and with the four corners
        /// of the picture, 87 m apart, that bends the depth in between and lets a bright line through along the kerb.
        /// </summary>
        static GameObject Outlines(Transform root, params StageLighting.Repaint[] pictures)
        {
            var outlines = Child(root, "Shadows of the houses");
            foreach (var picture in pictures)
            {
                Bounds box = picture.Renderer.bounds;
                int columns = Mathf.CeilToInt(box.size.x), rows = Mathf.CeilToInt(box.size.y);
                // A little behind the picture, so that no light gets through at its foot.
                float z = box.center.z + 0.25f;
                var mesh = new AstraMesh();
                for (int i = 0; i <= rows; i++)
                {
                    for (int j = 0; j <= columns; j++)
                    {
                        float u = j / (float)columns, v = i / (float)rows;
                        int k = mesh.Point(new Vector3(Mathf.Lerp(box.min.x, box.max.x, u), Mathf.Lerp(box.min.y, box.max.y, v) - 0.05f, z), u, v, Color.white);
                        if (i > 0 && j > 0)
                            mesh.Quad(k - columns - 2, k - 1, k, k - columns - 1);
                    }
                }
                var shadow = mesh.Save(outlines, $"Shadow of {picture.Renderer.name}", picture.Material, false, Output);
                shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shadow.receiveShadows = false;
            }
            return outlines.gameObject;
        }

        /// <summary>Small lamps close to the wall, one per lantern, and the light of the windows on the street.</summary>
        static GameObject Lanterns(Transform root)
        {
            var lanterns = Child(root, "Lantern light");
            foreach (var at in new[] { new Vector2(1040f, 868f), new Vector2(1755f, 922f), new Vector2(2195f, 866f), new Vector2(7823f, 838f), new Vector2(8354f, 838f) })
            {
                var light = Lamp(lanterns, "Lantern", VillageStreet.At(0, at.x, at.y, 0.55f), Amber, 1.1f, 3.6f);
                var flicker = light.gameObject.AddComponent<FireFlicker>();
                flicker.Intensity = light.intensity;
                flicker.Depth = 0.16f;
                flicker.Speed = 3.2f;
                flicker.Drift = 0f;
            }
            Window(lanterns, "Tavern window west", new Vector2(1316f, 947f), Amber, 19f, 76f);
            Window(lanterns, "Tavern window east", new Vector2(1917f, 947f), Amber, 19f, 76f);
            Window(lanterns, "Rose window", new Vector2(6954f, 642f), new Color(1f, 0.60f, 0.30f), 36f, 44f);
            Window(lanterns, "Gate lantern west", new Vector2(7823f, 850f), Amber, 13f, 80f);
            Window(lanterns, "Gate lantern east", new Vector2(8354f, 850f), Amber, 13f, 80f);
            return lanterns.gameObject;
        }

        /// <summary>Light that falls through a window onto the lane.</summary>
        static void Window(Transform parent, string name, Vector2 pixel, Color color, float intensity, float angle)
        {
            Vector3 position = VillageStreet.At(0, pixel.x, pixel.y, 0.3f);
            var light = Lamp(parent, name, position, color, intensity, 11f);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.45f;
            light.transform.rotation = Quaternion.LookRotation(new Vector3(position.x, 0f, 0.6f) - position);
            // Whoever walks past a window throws a long shadow toward the camera. One slice of the atlas each.
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            light.shadowNearPlane = 0.2f;
            var data = light.gameObject.AddComponent<UniversalAdditionalLightData>();
            var serialized = new SerializedObject(data);
            serialized.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            data.softShadowQuality = SoftShadowQuality.Medium;
        }

        static Light Lamp(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = Child(parent, name).gameObject.AddComponent<Light>();
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Air

        /// <summary>Slanted light in the gaps between the houses, behind the lane, so it never hazes the heroine.</summary>
        static GameObject Shafts(Transform root)
        {
            var shafts = Child(root, "Sun shafts");
            var beam = Shaded("Sun shaft", "AIGC/Stage Beam");
            beam.SetColor("_Color", new Color(1f, 0.66f, 0.34f));
            beam.SetFloat("_Intensity", 0.13f);
            beam.SetFloat("_Soft", 1.2f);
            beam.SetFloat("_Dust", 0.55f);
            Keep(beam);
            var way = Quaternion.Euler(SunAngle.x, SunAngle.y, 0f) * Vector3.forward;
            float slope = way.x / -way.y;
            // Foot, depth, width at the top and at the foot, and strength. In loose bundles, wide ones between thin ones.
            var cards = new[]
            {
                (21.8f, 3.2f, 0.5f, 1.1f, 0.8f), (23.4f, 2.6f, 0.9f, 2.0f, 1f), (26.9f, 3.0f, 0.6f, 1.3f, 0.7f), (28.3f, 2.2f, 1.1f, 2.6f, 1f),
                (32.6f, 3.1f, 0.5f, 1.2f, 0.8f), (36.2f, 2.4f, 1.2f, 2.8f, 1f), (38.6f, 3.2f, 0.6f, 1.4f, 0.9f), (50.4f, 3.0f, 0.6f, 1.3f, 0.8f),
                (52.0f, 2.4f, 1.1f, 2.5f, 1f), (56.2f, 3.1f, 0.7f, 1.6f, 0.8f),
            };
            var mesh = new AstraMesh();
            const int rows = 10;
            const float height = 9.5f;
            foreach (var (foot, z, top, bottom, strength) in cards)
            {
                for (int i = 0; i <= rows; i++)
                {
                    float t = i / (float)rows, y = height * (1f - t), x = foot - slope * y;
                    float half = Mathf.Lerp(top, bottom, t) * 0.5f;
                    // Gone before it meets the ground. Only the air is lit, the street has its own light.
                    var tint = new Color(1f, 1f, 1f, strength * RigMath.Ease(y / 1.6f));
                    int k = mesh.Point(new Vector3(x - half, y, z), 0f, t, tint);
                    mesh.Point(new Vector3(x + half, y, z), 1f, t, tint);
                    if (i > 0)
                        mesh.Quad(k - 2, k, k + 1, k - 1);
                }
            }
            mesh.Save(shafts, "Sun shaft cards", beam, false, Output).receiveShadows = false;
            Dust(shafts, "Dust west", new Vector3(29f, 2.3f, 1.6f), new Vector3(18f, 4f, 2.4f), 80, 3301);
            Dust(shafts, "Dust east", new Vector3(53.5f, 2.3f, 1.6f), new Vector3(9f, 4f, 2.4f), 44, 3302);
            return shafts.gameObject;
        }

        static void Dust(Transform parent, string name, Vector3 position, Vector3 size, int count, uint seed)
        {
            var dust = Child(parent, name).gameObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.transform.position = position;
            dust.useAutoRandomSeed = false;
            dust.randomSeed = seed;
            var main = dust.main;
            main.maxParticles = count;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.startColor = new Color(1f, 0.76f, 0.42f, 0.55f);
            var emission = dust.emission;
            emission.rateOverTime = count / 8f;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var noise = dust.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.05f;
            var velocity = dust.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.05f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.02f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var glow = Shaded("Sunlit dust", "AIGC/Stage Glow");
            glow.SetFloat("_Intensity", 1.7f);
            glow.SetFloat("_Core", 1.4f);
            Keep(glow);
            renderer.sharedMaterial = glow;
        }

        /// <summary>The glow around the sun, behind the hills, and a warm haze in front of them.</summary>
        static GameObject Air(Transform root)
        {
            var air = Child(root, "Evening air");
            void Card(string name, Vector2 pixel, float speed, Vector2 pixels, Color color, float intensity, float core, int order)
            {
                Vector3 centre = VillageStreet.Behind(VillageStreet.At(0, pixel.x, pixel.y), speed);
                Vector2 half = pixels / 102.4f / speed * 0.5f;
                var mesh = new AstraMesh();
                int k = mesh.Point(new Vector3(-half.x, -half.y), 0f, 0f, color);
                mesh.Point(new Vector3(-half.x, half.y), 0f, 1f, color);
                mesh.Point(new Vector3(half.x, half.y), 1f, 1f, color);
                mesh.Point(new Vector3(half.x, -half.y), 1f, 0f, color);
                mesh.Quad(k, k + 1, k + 2, k + 3);
                var material = Shaded(name, "AIGC/Stage Glow");
                material.SetFloat("_Intensity", intensity);
                material.SetFloat("_Core", core);
                material.renderQueue = Queue(order);
                Keep(material);
                var card = mesh.Save(air, name, material, false, Output);
                card.receiveShadows = false;
                card.transform.position = centre;
            }
            // A little nearer than the sky and the hills, so they do not cut through.
            Card("Sun glow", PaintedSun, VillageStreet.SkySpeed + 0.01f, new Vector2(2400f, 1500f), new Color(1f, 0.46f, 0.18f), 0.30f, 2.2f, GlowOrder);
            Card("Sun core", PaintedSun, VillageStreet.SkySpeed + 0.012f, new Vector2(620f, 460f), new Color(1f, 0.70f, 0.40f), 0.8f, 2.6f, GlowOrder);
            Card("Evening haze", new Vector2(4022f, 800f), 0.6f, new Vector2(5200f, 260f), new Color(1f, 0.60f, 0.32f), 0.16f, 1.2f, HazeOrder);
            return air.gameObject;
        }

        /// <summary>Lets the heroine follow the sun and the shade on the lane.</summary>
        static GameObject Tone(Transform root, Transform player, Light sun, params MeshRenderer[] pictures)
        {
            var tone = Child(root, "Sun on the heroine").gameObject.AddComponent<SunlitTone>();
            tone.Subject = player;
            tone.Sun = sun;
            tone.SkylineZ = VillageStreet.KerbZ;
            tone.Shade = new Color(0.80f, 0.77f, 0.90f);
            tone.Lit = new Color(1.08f, 1.0f, 0.93f);
            tone.Rim = new Color(0.26f, 0.13f, 0.04f);
            tone.ShadeRim = 0.12f;
            Bounds street = pictures[0].bounds;
            tone.Left = street.min.x;
            tone.Step = 0.5f;
            tone.Skyline = new float[Mathf.FloorToInt(street.size.x / tone.Step) + 1];
            foreach (var picture in pictures)
            {
                // Read from the file, because the imported pictures are not readable.
                string path = AssetDatabase.GetAssetPath(picture.sharedMaterial.GetTexture("_BaseMap"));
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                image.LoadImage(File.ReadAllBytes(path));
                var pixels = image.GetPixels32();
                int width = image.width, height = image.height;
                Object.DestroyImmediate(image);
                Bounds box = picture.bounds;
                for (int i = 0; i < tone.Skyline.Length; i++)
                {
                    float u = (tone.Left + i * tone.Step - box.min.x) / box.size.x;
                    if (u < 0f || u > 1f)
                        continue;
                    int x = Mathf.Min((int)(u * width), width - 1), y = height - 1;
                    while (y > 0 && pixels[y * width + x].a < 128)
                        y--;
                    // Rounded, so a second run writes the same scene.
                    tone.Skyline[i] = Mathf.Max(tone.Skyline[i], Mathf.Round((box.min.y + box.size.y * y / height) * 100f) / 100f);
                }
            }
            return tone.gameObject;
        }

        static GameObject StageVolume(Transform root)
        {
            var volume = Child(root, "Stage volume").gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = Profile();
            return volume.gameObject;
        }

        static VolumeProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T component))
                    return component;
                component = profile.Add<T>(true);
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }
            var bloom = Get<Bloom>();
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.7f);
            // The wall stands 27.5 m from the camera, the far edge of the fields 29.3 m, the hills 50 m and the sky 86 m.
            var depth = Get<DepthOfField>();
            depth.mode.Override(DepthOfFieldMode.Gaussian);
            depth.gaussianStart.Override(31f);
            depth.gaussianEnd.Override(95f);
            depth.gaussianMaxRadius.Override(1f);
            depth.highQualitySampling.Override(true);
            var toning = Get<SplitToning>();
            toning.shadows.Override(new Color(0.46f, 0.47f, 0.57f));
            toning.highlights.Override(new Color(0.60f, 0.52f, 0.42f));
            toning.balance.Override(-10f);
            var color = Get<ColorAdjustments>();
            color.postExposure.Override(0.12f);
            color.contrast.Override(12f);
            color.saturation.Override(4f);
            var vignette = Get<Vignette>();
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.5f);
            Keep(profile);
            return profile;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Helpers

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Texture2D Picture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path)
            ?? throw new InvalidOperationException($"Missing {path}.");

        static Material Shaded(string name, string shader)
        {
            string path = $"{Output}/{name}.mat";
            var s = Shader.Find(shader) ?? throw new InvalidOperationException($"Shader {shader} not found.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(s) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            return m;
        }

        static void Keep(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        static void ConfigureRelief(string name, int size, TextureWrapMode wrap)
        {
            string path = $"{Root}/{name}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new InvalidOperationException($"Missing {path}. Run tools/pipeline/build_village_relief.py.");
            importer.textureType = TextureImporterType.Default;
            // Slopes, not colours.
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = size;
            importer.mipmapEnabled = true;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = wrap == TextureWrapMode.Repeat ? 8 : 1;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (AssetDatabase.WriteImportSettingsIfDirty(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
    }
}
