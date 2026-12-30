using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static AIGC.Editor.RoomKit;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    /// <summary>
    /// What the builders of the forest rooms east of the forest road share: its materials, ground, trees, undergrowth and moon
    /// pools, as they look on the forest road. One instance builds one room. It writes its meshes to one folder and draws all
    /// its random numbers in a fixed order, so a second run gives the same room.
    /// </summary>
    public abstract class ForestKit
    {
        readonly string folder;
        private protected readonly System.Random random;
        private protected readonly Dictionary<string, Material> materials = new();

        private protected ForestKit(string folder, int seed) => (this.folder, random) = (folder, new System.Random(seed));

        private protected float R(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        private protected static Color Grey(float f) => new(f, f, f, 1f);

        // ------------------------------------------------------------------------------------------------------------
        // Materials

        private protected void LoadForest()
        {
            foreach (string name in new[] { "Sprays", "Fringe", "Trunks", "Path", "Cut earth", "Escarpment", "Lichen", "Scree", "Litter", "Iron" })
                materials[name] = Load<Material>($"{AstraForest.Output}/{name}.mat");
            foreach (string name in new[] { "Tufts", "Moon shaft", "Dust glow" })
                materials[name] = Load<Material>($"{ForestStage.Output}/{name}.mat");
            foreach (string name in new[] { "LanternGlassDim", "LanternGlassLit", "MistNear", "MistMid", "MistFar", "BackdropFarNeon", "BackdropMidPinesFarNeon", "BackdropMidPinesNearNeon" })
                materials[name] = Load<Material>($"Assets/_Project/Forest/Materials/{name}.mat");
        }

        private protected Material Own(string name, string shader)
        {
            string path = $"{folder}/{name}.mat";
            var s = Shader.Find(shader) ?? throw new InvalidOperationException($"Shader {shader} not found.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(s) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            return materials[name] = m;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Distance

        /// <summary>One of the painted sheets of the forest, around its middle.</summary>
        private protected static MeshRenderer Scenic(Transform parent, string name, string material, Vector3 position, float width, float height)
        {
            var sheet = Child(parent, name);
            sheet.localPosition = position;
            sheet.localScale = new Vector3(width, height, 1f);
            sheet.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = sheet.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Load<Material>($"Assets/_Project/Forest/Materials/{material}.mat");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Ground

        /// <summary>Adds a quad that faces the given way, whatever the order of its corners.</summary>
        private protected static void Facing(AstraMesh mesh, int a, int b, int c, int d, Vector3 outward)
        {
            var normal = Vector3.Cross(mesh.Position(c) - mesh.Position(a), mesh.Position(d) - mesh.Position(b));
            if (Vector3.Dot(normal, outward) < 0f)
                mesh.Quad(a, d, c, b);
            else
                mesh.Quad(a, b, c, d);
        }

        /// <summary>Joins the ring of points that ends at <paramref name="last"/> to the ring before it.</summary>
        private protected static void Band(AstraMesh mesh, int last, int sides, Func<float, Vector3> outward)
        {
            int first = last - sides + 1;
            for (int j = 0; j < sides; j++)
            {
                int k = first + j, next = first + (j + 1) % sides;
                Facing(mesh, k - sides, next - sides, next, k, outward((j + .5f) * 2f * Mathf.PI / sides));
            }
        }

        private protected static float Front(float x, bool rock) => AstraForest.Front(x, rock);

        /// <summary>The top of a level of ground: flat at Z = 0 to match the collider, with shaped shoulders.</summary>
        private protected void Surface(Transform root, string label, float start, float end, float top, bool rock, Health[] bodies)
        {
            var surface = new AstraMesh();
            int segments = Mathf.CeilToInt((end - start) / .29f);
            const int rows = 7;
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)segments);
                float[] depths = { Front(x, rock), -.78f, -.38f, 0f, .48f, 2.8f, 4.8f };
                for (int j = 0; j < rows; j++)
                {
                    float z = depths[j];
                    float lift = j == 0 ? AstraForest.Wave(x) * .1f : j >= 5 ? AstraForest.Wave(x + z) * .34f : 0f;
                    float value = AstraForest.Shade(x + z * .58f) * (j == 6 ? .45f : j == 0 ? .82f : 1f);
                    int k = surface.Point(new Vector3(x, top + lift, z), x * .22f, z * .158f, Grey(value));
                    if (i > 0 && j > 0)
                        surface.Quad(k - rows - 1, k - rows, k, k - 1);
                }
            }
            Grounded(surface.Save(root, label + " top", materials[rock ? "Lichen" : "Path"], true, folder), top, bodies);
        }

        private protected static void Grounded(MeshRenderer surface, float height, Health[] bodies)
        {
            var contact = surface.gameObject.AddComponent<AstraGrounding>();
            contact.Height = height;
            contact.Bodies = bodies;
        }

        private protected void Earth(Transform root, string label, float start, float end, float top)
        {
            float[] lines = { 0f, .18f, .37f, .6f, .86f, 1.18f, 1.52f, 1.9f, 2.5f, 3.8f, 6.8f };
            var face = new AstraMesh();
            int segments = Mathf.CeilToInt((end - start) / .29f);
            for (int i = 0; i <= segments; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)segments);
                for (int j = 0; j < lines.Length; j++)
                {
                    float push = j == 0 ? 0f : R(-.05f, .06f) + .05f * Mathf.Sin(3f * x + j);
                    float value = Mathf.Lerp(1.12f, .045f, Mathf.SmoothStep(0f, 1f, lines[j] / 2.95f));
                    int k = face.Point(new Vector3(x, top - lines[j] + (j == 0 ? AstraForest.Wave(x) * .1f : R(-.036f, .036f)), Front(x, false) + push),
                        x * .128f, 1f - lines[j] / 4.7f, Grey(value));
                    if (i > 0 && j > 0)
                        face.Quad(k - lines.Length - 1, k - 1, k, k - lines.Length);
                }
            }
            face.Save(root, label + " face", materials["Cut earth"], true, folder);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Trees

        private protected static readonly Color PaleWood = new(1.05f, .62f, .31f);

        /// <summary>A snapped end: pale shards that stand out of the torn bark by different lengths, and a few long splinters.</summary>
        private protected void Break(AstraMesh mesh, Vector3[] rim, Vector3 centre, Vector3 outward, float radius, float value)
        {
            int sides = rim.Length, last = 0;
            // From the bark inward: the foot of the shards, their tips, and the hollow heart of the trunk.
            float[] inward = { 0f, .1f, .34f, .66f, .97f }, share = { 0f, 1f, .62f, .3f, .22f }, bright = { .3f, .95f, .62f, .44f, .36f };
            float phase = R(0f, 40f);
            var tips = new float[sides];
            var grain = new float[sides];
            for (int j = 0; j < sides; j++)
            {
                float angle = j * 2f * Mathf.PI / sides, tall = Mathf.PerlinNoise(phase + 1.1f * Mathf.Cos(angle), phase + 1.1f * Mathf.Sin(angle));
                // Higher on one side, as wood splits, with a notch between any two shards.
                tips[j] = radius * (.1f + .85f * tall * tall) * (j % 2 == 0 ? R(.75f, 1.25f) : R(.15f, .5f));
                grain[j] = R(.7f, 1.1f);
            }
            for (int i = 0; i < inward.Length; i++)
            {
                for (int j = 0; j < sides; j++)
                    last = mesh.Point(Vector3.Lerp(rim[j], centre, inward[i]) + outward * (i == 0 ? -.02f : tips[j] * share[i] + .06f * radius), j * .31f, i * .27f,
                        PaleWood * (value * bright[i] * grain[j]));
                if (i > 0)
                    Band(mesh, last, sides, _ => outward);
            }
            int count = Mathf.RoundToInt(4f + radius * 9f);
            for (int i = 0; i < count; i++)
            {
                var from = Vector3.Lerp(centre, rim[random.Next(sides)], R(.2f, .85f)) - outward * .05f;
                float long1 = R(0f, 1f);
                mesh.Limb(from, from + outward * (radius * Mathf.Lerp(.3f, 1f, long1 * long1 * long1)) + new Vector3(R(-.05f, .05f), R(-.05f, .02f), R(-.05f, .05f)),
                    R(.025f, .07f), .004f, 5, PaleWood * (value * R(.45f, .95f)));
            }
        }

        /// <summary>A fir as on the forest road, or the splintered stump of one.</summary>
        private protected void Fir(Transform root, float x, float ground, float z, float radius, float lean, float height, bool near, bool snapped)
        {
            var tree = Child(root, $"{(snapped ? "Snapped" : "Fir")} {x:00}");
            tree.localPosition = new Vector3(x, ground, z);
            var wood = new AstraMesh();
            float value = near ? .46f : .9f;
            float scale = height / 12f, sway = snapped ? 1f : scale;
            Vector3 Centre(float y) => new(lean * y * .12f + .06f * Mathf.Sin(1.2f * y), y, Mathf.Sin(.8f * y) * .1f);
            float Width(float y) => radius * (1f - .05f * y / sway + .72f * Mathf.Exp(-2f * Mathf.Max(0f, y)));
            var levels = new[] { -2f, 0f, .38f, .95f, 2f, 3.4f, 4.6f, 5.8f, 7f, 8.5f, 10f, 12f, 13.2f, 15f }.Where(y => y < height - .3f).Append(height).ToArray();
            const int sides = 18;
            var crown = new Vector3[sides];
            foreach (float y in levels)
            {
                int first = -1;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    int k = wood.Point(Centre(y) + dir * (Width(y) * (1f + .07f * Mathf.Sin(5f * a + y * .35f))), 0f, 0f, Grey(value));
                    if (i == 0)
                        first = k;
                    crown[i] = wood.Position(k);
                    if (y == levels[0])
                        continue;
                    int next = i == sides - 1 ? first : k + 1;
                    wood.Quad(k - sides, next - sides, next, k);
                }
            }
            for (int j = 0; j < 9; j++)
            {
                float a = j * 2.4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var knee = Centre(.16f) + dir * R(.55f, 1f);
                wood.Limb(Centre(R(.5f, 1.3f)), knee, .2f, .125f, 7, Grey(value));
                wood.Limb(knee, knee + dir * R(.4f, 1.2f) - Vector3.up * .24f, .13f, .018f, 7, Grey(value));
            }
            if (snapped)
            {
                for (int j = 0; j < 4; j++)
                {
                    var a = Centre(R(height * .45f, height * .92f));
                    wood.Limb(a, a + new Vector3(R(-1f, 1f), R(-.3f, .25f), R(-.6f, .4f)), .06f, .012f, 6, Grey(value));
                }
                var top = new AstraMesh();
                Break(top, crown, Centre(height), (Centre(height) - Centre(height - .5f)).normalized, Width(height), value);
                top.Save(tree, "Break " + tree.name, materials["Litter"], true, folder);
                wood.Save(tree, "Bark " + tree.name, materials["Trunks"], true, folder);
                return;
            }
            // The canopy begins at the same height above the road for every tree.
            float bottom = near ? 3.2f - ground : 3.2f * scale, step = (height - 1.7f - bottom) / 32f;
            var sprays = new AstraMesh();
            for (int j = 0; j < 32; j++)
            {
                int side = j % 2 == 0 ? 1 : -1;
                float y = bottom + j * step + R(-.17f, .17f);
                bool sparse = j < 10;
                var a = Centre(y);
                float length = sparse ? R(.42f, 1.28f) : R(1.45f, 3.75f);
                var arm = new Vector3(side * length, R(-.82f, .42f), R(-1.35f, 1.25f));
                var b = a + arm * .46f - Vector3.up * .16f;
                wood.Limb(a, b, .085f, .045f, 7, Grey(value));
                wood.Limb(b, a + arm * .86f, .046f, .009f, 6, Grey(value));
                if (sparse && j % 3 != 0)
                    continue;
                float light = R(.62f, 1.26f) * (near ? .6f : 1f);
                sprays.Bough(a, a + arm, length * R(.62f, 1.03f), random.Next(4), Grey(light));
                if (!sparse)
                    sprays.Bough(b, b + arm * .68f + new Vector3(0f, R(-.65f, .2f), -.25f), length * .55f, random.Next(4), Grey(light * .84f));
            }
            wood.Save(tree, "Bark " + tree.name, materials["Trunks"], true, folder);
            sprays.Save(tree, "Canopy " + tree.name, materials["Sprays"], true, folder);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Undergrowth

        /// <summary>Grass and ivy along the front edge of the ground.</summary>
        private protected void Lip(ForestStage.Tufts rows, AstraMesh tufts, float start, float end, float top, bool rock)
        {
            float crown = rock ? ForestStage.LedgeCrown : .3f;
            rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end, Depth = x => Front(x, rock) - R(.08f, .15f), Surface = top,
                Width = new(.75f, 1.1f), Step = new(.34f, .5f), Cells = ForestStage.Tufts.Low, Crop = true, Band = new(.4f, .56f),
                MaxTop = top + crown, Dip = .09f, Value = new(.86f, 1.04f), Foot = .4f, Roll = 3f });
            rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end, Depth = x => Front(x, rock) - R(.26f, .34f), Surface = top,
                Width = new(.6f, .95f), Step = new(.55f, .9f), Cells = ForestStage.Tufts.Ivy, Crop = true, Band = new(.56f, .76f),
                MaxTop = top + crown, Dip = .09f, Value = new(.98f, 1.18f), Foot = .36f, Roll = 4f });
        }

        /// <summary>Tall grass behind the lane.</summary>
        private protected void Rear(ForestStage.Tufts rows, AstraMesh tufts, float start, float end, float top, float z, float light) =>
            rows.Lay(tufts, new ForestStage.Tufts.Layer { Start = start, End = end,
                Depth = x => z + R(0f, .5f) + .2f * AstraForest.Wave(x + 3f), Surface = top, Width = new(.85f, 1.6f), Step = new(.45f, .8f),
                Cells = ForestStage.Tufts.Tall, Band = new(.3f, .5f), MaxTop = 99f, Value = new(.68f * light, .9f * light), Foot = .5f, Roll = 5f });

        /// <summary>Overlapping pieces of the painted fern strip along an edge, as on the forest road.</summary>
        private protected void Verge(AstraMesh mesh, float start, float limit, Func<float, float> depth, float top, bool rear, float low, float high)
        {
            for (float x = start; x < limit;)
            {
                float length = Mathf.Min(R(4.2f, 7.7f), limit - x);
                float scale = R(low, high);
                bool flip = R(0f, 1f) > .5f;
                float bias = R(.02f, .085f);
                for (int j = 0; j <= 22; j++)
                {
                    float t = j / 22f, tx = x + t * length;
                    float y = top + AstraForest.Wave(tx) * .085f + (rear ? .025f : -.051f);
                    float z = depth(tx) + (rear ? bias : -bias);
                    float u = flip ? 1f - t : t;
                    Color c = new Color(.84f, .99f, 1f, 1f) * AstraForest.Shade(tx) * (rear ? .74f : 1.48f);
                    int k = mesh.Point(new Vector3(tx, y - scale * .42f, z), u, .12f, c * .46f);
                    mesh.Point(new Vector3(tx, y + scale * .3f, z), u, .84f, c);
                    if (j > 0)
                        mesh.Quad(k - 2, k - 1, k + 1, k);
                }
                if (x + length >= limit - .001f)
                    break;
                x += length * R(.83f, .96f);
            }
        }

        private protected void Boulder(AstraMesh mesh, Vector3 p, float r, Color tint, float height = 0f)
        {
            const int sides = 8;
            if (height <= 0f)
                height = r * R(.42f, 1.15f);
            for (int level = 0; level < 4; level++)
            {
                float radius = level == 3 ? 0f : r * (level == 2 ? .62f : 1f);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * 2f * Mathf.PI / sides;
                    Vector3 offset = new(radius * Mathf.Cos(angle) * R(.79f, 1.18f), height * ((level - .6f) * .35f + R(-.095f, .095f)),
                        radius * Mathf.Sin(angle) * .75f);
                    if (level == 3)
                        offset = new Vector3(r * .21f, height * .88f, 0f);
                    int k = mesh.Point(p + offset, 0f, 0f, tint * (.42f + .24f * level));
                    int next = i == sides - 1 ? k - sides + 1 : k + 1;
                    if (level > 0)
                        mesh.Quad(k - sides, k, next, next - sides);
                }
            }
        }

        private protected void Leaf(AstraMesh mesh, Vector3 p)
        {
            float angle = R(0f, 6.28f);
            var v = new Vector3(Mathf.Cos(angle), .09f, Mathf.Sin(angle)) * R(.035f, .115f);
            var w = new Vector3(-v.z, .025f, v.x) * .5f;
            Color c = Color.Lerp(new Color(.35f, .26f, .09f), new Color(1.6f, .61f, .14f), R(0f, 1f));
            int k = mesh.Point(p - v, 0f, 0f, c);
            mesh.Point(p + w, 0f, 1f, c * .84f);
            mesh.Point(p + v, 1f, 1f, c);
            mesh.Point(p - w, 1f, 0f, c * 1.33f);
            mesh.Quad(k, k + 1, k + 2, k + 3);
        }

        // ------------------------------------------------------------------------------------------------------------
        // Light

        private protected void Glass(Transform parent, Vector3 position, Vector3 scale, string material)
        {
            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.name = "Glass";
            glass.transform.SetParent(parent, false);
            glass.transform.localPosition = position;
            glass.transform.localScale = scale;
            var r = glass.GetComponent<MeshRenderer>();
            r.sharedMaterial = materials[material];
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private protected static Light Lamp(Transform parent, Vector3 position, float intensity, float range)
        {
            var light = Child(parent, "Light").gameObject.AddComponent<Light>();
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = new Color(1f, .68f, .35f);
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        /// <summary>Moonlight through a gap in the canopy, slanted like the moonlight itself.</summary>
        private protected static Light Pool(Transform root, float x, float ground, float intensity)
        {
            var pool = Child(root, "Canopy opening").gameObject.AddComponent<Light>();
            pool.type = LightType.Spot;
            pool.color = new Color(.76f, .9f, 1f);
            pool.range = 10f;
            pool.intensity = intensity;
            pool.spotAngle = 63f;
            pool.innerSpotAngle = 19f;
            pool.transform.localPosition = new Vector3(x - 1.6f, ground + 4.8f, -1.1f);
            pool.transform.rotation = Quaternion.LookRotation(new Vector3(1.6f, -4.8f, 1.2f));
            return pool;
        }

        /// <summary>The lighting pass of the forest road over the given pools, with shafts of its own down to the given heights.</summary>
        private protected void Stage(Transform scenery, GameObject[] roots, IEnumerable<Light> pools, IEnumerable<(Light Light, float Ground)> shafts)
        {
            var stage = Child(scenery, "Stage lighting");
            var pass = stage.gameObject.AddComponent<StageLighting>();
            var beams = Child(stage, "Moon shafts");
            foreach (var (light, ground) in shafts)
                ForestStage.Shaft(beams, light, materials["Moon shaft"], random, ground, folder);
            var volume = Child(stage, "Stage volume").gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = Load<VolumeProfile>(ForestStage.VolumePath);
            pass.Added = new[] { beams.gameObject, volume.gameObject };
            pass.Shadowed = pools.ToArray();
            pass.ShadowTier = 1;
            pass.ShadowedGain = 1.3f;
            pass.Dimmed = roots.SelectMany(g => g.GetComponentsInChildren<Light>(true)).Where(l => l.type == LightType.Directional).ToArray();
            pass.DimmedGain = .85f;
        }
    }
}
