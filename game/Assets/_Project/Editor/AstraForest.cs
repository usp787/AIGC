using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AIGC.Editor
{
    // Seed once from the saved room. Refresh only the dedicated generated group and its assets.
    public sealed class AstraForest
    {
        const string Source = "Assets/_Project/Scenes/ForestEncounter.unity";
        public const string Scene = "Assets/_Project/Scenes/ForestAstra.unity";
        const string Art = "Assets/_Project/Forest/Astra";
        public const string Output = Art + "/Generated";
        const string Group = "Astra generated";
        const float Lip = 26.5f, Top = 1.9f;
        readonly System.Random random = new(13117);
        readonly Dictionary<string,Material> materials = new();
        float R(float min, float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
        static Color Grey(float f) => new(f,f,f,1);

        public static void Install()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            bool seed = !AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene);
            if (seed && !AssetDatabase.CopyAsset(Source,Scene))
                throw new InvalidOperationException("Could not create the Astra scene.");
            var scene = EditorSceneManager.OpenScene(Scene);
            var scenery = GameObject.Find("ForestEncounter/Scenery").transform;
            if (seed)
            {
                foreach (string old in new[] {"Road visuals","Ledge visuals","Near trunks","Mid trees","Far trees"})
                    Object.DestroyImmediate(scenery.Find(old).gameObject);
            }
            var previous = scenery.Find(Group);
            if (previous) Object.DestroyImmediate(previous.gameObject);
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder(Art,"Generated");
            var root = Child(scenery, Group);
            var pass = new AstraForest();
            pass.MakeMaterials();
            pass.Trees(root);
            pass.Ground(root);
            pass.Lights(root);
            if (seed) pass.DressActors(scenery.parent);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(Scene);
            Debug.Log("[Astra] ForestAstra saved. Backdrop, gameplay prefabs and build settings preserved.");
        }

        [MenuItem("Tools/AIGC/Astra/Refresh generated scenery")]
        static void Refresh()
        {
            if (EditorUtility.DisplayDialog("Astra", "Refresh the Astra generated group and its generated assets?", "Refresh", "Cancel"))
                Install();
        }

        [MenuItem("Tools/AIGC/Astra/Build Windows player")]
        public static void Build()
        {
            ProjectChecks.Run();
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled && s.path != Scene && s.path != Source)
                .Select(s => s.path).Prepend(Scene).ToArray();
            WindowsBuild.BuildScenes(scenes, "Builds/Phase3C-Astra/AIGC.exe");
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        static Texture2D Texture(string name)
        {
            string path = name.StartsWith("Forest") ? $"Assets/_Project/Forest/Textures/{name}.png" : $"{Art}/{name}.png";
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new InvalidOperationException(path);
        }

        Material Surface(string name, string texture, Color tint, float mix, string mode="", float scale=1, float bump=.32f)
        {
            string path = $"{Output}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("AIGC/Astra Surface")) { name = name };
                AssetDatabase.CreateAsset(m,path);
            }
            foreach (string key in new[]{"Bark","Actor","Cutout"})
            {
                string keyword = "_" + key.ToUpperInvariant();
                if (mode == key) m.EnableKeyword(keyword);
                else m.DisableKeyword(keyword);
                m.SetFloat("_"+key, mode == key ? 1 : 0);
            }
            m.SetFloat("_Cull", mode == "Cutout" ? 0 : 2);
            m.SetTexture("_BaseMap",Texture(texture));
            if (mode == "Bark") m.SetTexture("_BumpMap",Texture(texture+"_Normal"));
            m.SetColor("_BaseColor",tint);
            m.SetFloat("_Tiling",scale);
            m.SetFloat("_BumpScale",bump);
            m.SetFloat("_Paint",mix);
            materials.Add(name,m);
            return m;
        }

        void MakeMaterials()
        {
            foreach (string name in new[]{"Boughs","Verge","Cliff","Strokes"})
            {
                string path = $"{Art}/{name}.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.alphaIsTransparency = name == "Boughs" || name == "Verge";
                importer.wrapMode = name == "Strokes" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                if (AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path);
            }
            Surface("Sprays","Boughs",new Color(.83f,.91f,.92f),.68f,"Cutout");
            Surface("Fringe","Verge",new Color(.84f,.96f,.93f),.6f,"Cutout");
            Surface("Trunks","ForestBarkNeon",new Color(.8f,.85f,.87f),.15f,"Bark",.26f);
            Surface("Path","ForestRoadDirtNeon",new Color(1.08f,1.03f,.98f),.07f);
            Surface("Cut earth","ForestSoilNeon",new Color(.84f,.82f,.90f),.43f);
            Surface("Escarpment","Cliff",Grey(.94f),.48f);
            Surface("Lichen","ForestMossNeon",new Color(.98f,1,.88f),.12f,"Bark",.39f);
            Surface("Scree","ForestRockNeon",new Color(.64f,.72f,.74f),.16f,"Bark",.145f,.2f);
            Surface("Litter","Strokes",Grey(1),.18f);
            foreach (string name in new[]{"Trousers","Leather","Boot","Brass","Steel","KnightSteel","KnightVisor",
                "KnightFur","KnightSurcoat","KnightSleeve","Vermilion","DuelistCoat","DuelistLining","DuelistCapelet",
                "DuelistHat","DuelistFeather","DuelistSkin","DuelistHair","GoblinOlive","GoblinWrap","GoblinStrap",
                "Iron","IronEdge","Bow","String"})
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Forest/Materials/{name}.mat");
                Color tint = name switch
                {
                    "KnightSteel" => new Color(.61f,.60f,.57f),
                    "KnightFur" => new Color(.68f,.55f,.41f),
                    "Vermilion" => new Color(.95f,.23f,.11f),
                    "GoblinOlive" => new Color(.57f,.62f,.31f),
                    "KnightSurcoat" => new Color(.19f,.26f,.32f),
                    _ => src.GetColor("_BaseColor")
                };
                var actor = Surface(name,"Strokes",tint,.42f,"Actor",1.65f);
                actor.SetFloat("_Metallic",src.GetFloat("_Metallic")*.76f);
                actor.SetFloat("_Smoothness",Mathf.Min(.52f,src.GetFloat("_Smoothness")));
            }
            foreach (var mat in materials.Values)
            {
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
            }
        }

        void DressActors(Transform room)
        {
            foreach (var health in room.GetComponentsInChildren<Health>(true))
            foreach (var r in health.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = r.sharedMaterials;
                bool edited = false;
                for (int i=0;i<slots.Length;i++)
                {
                    if (!slots[i] || !materials.TryGetValue(slots[i].name,out var paint)) continue;
                    slots[i] = paint;
                    edited = true;
                }
                if (!edited) continue;
                r.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        void Trees(Transform root)
        {
            foreach (float x in new[]{2.2f,16.8f,23.2f,40.5f})
            {
                bool near = x<3;
                var tree = Child(root,$"Fir {x:00}");
                tree.localPosition = new Vector3(x,0,near ? -3.3f : 5);
                var wood = new AstraMesh();
                var sprays = new AstraMesh();
                float lean = near ? -.85f : R(-.65f,.75f);
                float radius = near ? .57f : R(.28f,.36f);
                Vector3 Centre(float y) => new(lean*y*.12f + .06f*Mathf.Sin(1.2f*y),y,Mathf.Sin(.8f*y)*.1f);
                float Width(float y) => radius*(1-.05f*y+.72f*Mathf.Exp(-2*Mathf.Max(0,y)));
                float barkValue = near ? .46f : .9f;
                float[] levels = {-2,0,.38f,.95f,2,3.4f,4.6f,5.8f,7,8.5f,10,12};
                const int sides = 18;
                foreach (float y in levels)
                {
                    int first = -1;
                    for (int i=0;i<sides;i++)
                    {
                        float a = i*Mathf.PI*2/sides;
                        var dir = new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                        float r = Width(y)*(1+.07f*Mathf.Sin(5*a+y*.35f));
                        int k = wood.Point(Centre(y)+dir*r,0,0,Grey(barkValue));
                        if (i==0) first=k;
                        if (y==levels[0]) continue;
                        int next=i==sides-1 ? first : k+1;
                        wood.Quad(k-sides,next-sides,next,k);
                    }
                }
                for (int j=0;j<9;j++)
                {
                    float a = j*2.4f;
                    var dir = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var knee = Centre(.16f)+dir*R(.55f,1);
                    wood.Limb(Centre(R(.5f,1.3f)),knee,.2f,.125f,7,Grey(barkValue));
                    wood.Limb(knee,knee+dir*R(.4f,1.2f)-Vector3.up*.24f,.13f,.018f,7,Grey(barkValue));
                }
                for (int j=0;j<32;j++)
                {
                    int side = j%2 == 0 ? 1 : -1;
                    float y = 3.2f + j*.22f + R(-.17f,.17f);
                    bool sparse = y<5.4f;
                    var a = Centre(y);
                    float length = sparse ? R(.42f,1.28f) : R(1.45f,3.75f);
                    var arm = new Vector3(side*length,R(-.82f,.42f),R(-1.35f,1.25f));
                    var b = a + arm*.46f - Vector3.up*.16f;
                    wood.Limb(a,b,.085f,.045f,7,Grey(barkValue));
                    wood.Limb(b,a+arm*.86f,.046f,.009f,6,Grey(barkValue));
                    if (sparse && j%3!=0) continue;
                    float value = R(.62f,1.26f)*(near ? .6f : 1);
                    sprays.Bough(a, a+arm, length*R(.62f,1.03f),random.Next(4),Grey(value));
                    if (!sparse)
                        sprays.Bough(b,b+arm*.68f+new Vector3(0,R(-.65f,.2f),-.25f),length*.55f,random.Next(4),Grey(value*.84f));
                }
                wood.Save(tree,"Bark "+tree.name,materials["Trunks"]);
                sprays.Save(tree,"Canopy "+tree.name,materials["Sprays"]);
            }
        }

        // A narrow, level strip at Z=0 matches the XY collider. Shape the shoulders outside it.
        // ForestStage reads the same curves to dress the edges in ForestHeroine.
        internal static float Wave(float x) => Mathf.PerlinNoise(x*.86f,12.4f)-.5f;
        internal static float Front(float x, bool ledge) => (ledge ? -1.18f : -1.52f) + .29f*Wave(x);
        internal static float Shade(float x) => .64f+.7f*Mathf.PerlinNoise(x*.56f,1.5f)+.19f*Mathf.Sin(x*1.34f);
        internal const float LedgeLip = Lip, LedgeTop = Top;

        void Bank(Transform root, bool ledge)
        {
            var top = new AstraMesh();
            var face = new AstraMesh();
            var verge = new AstraMesh();
            string label = ledge ? "Ridge" : "Trail";
            float start = ledge ? Lip : -12, end = 52;
            float h = ledge ? Top : 0;
            int segments = Mathf.CeilToInt((end-start)/.29f);
            const int rows = 7;
            float[] offsets = {0,.18f,.37f,.6f,.86f,1.18f,1.52f,1.9f,2.5f,3.8f,6.8f};
            int levels = ledge ? 9 : offsets.Length;
            for (int i=0;i<=segments;i++)
            {
                float x = Mathf.Lerp(start,end,i/(float)segments);
                float z = Front(x,ledge);
                float[] depths = {z,-.78f,-.38f,0,.48f,2.8f,4.8f};
                for (int j=0;j<rows;j++)
                {
                    float dz = depths[j];
                    float lift = j==0 ? Wave(x)*.1f : j>=5 ? Wave(x+dz)*.34f : 0;
                    float value = Shade(x+dz*.58f) * (j==6 ? .45f : j==0 ? .82f : 1f);
                    int k = top.Point(new Vector3(x,h+lift,dz),x*.22f,dz*.158f,Grey(value));
                    if (i>0 && j>0) top.Quad(k-rows-1,k-rows,k,k-1);
                }
                for (int j=0;j<levels;j++)
                {
                    float down = offsets[j];
                    float push = j==0 ? 0 : R(-.05f,.06f) + (ledge ? .19f : .05f)*Mathf.Sin(3*x+j);
                    float value = ledge ? (.84f+.18f*Shade(x))*Mathf.Lerp(1,.45f,down/2)
                        : Mathf.Lerp(1.12f,.045f,Mathf.SmoothStep(0,1,down/2.95f));
                    // Flare the base toward the lens and chip the end rather than exposing a ruler-straight seam.
                    float flare = ledge ? Mathf.SmoothStep(0,.72f,(down-.9f)*.86f) : 0;
                    float notch = ledge && i==0 && j>0 ? .09f*Mathf.Sin(j*2.7f)-.23f*flare : 0;
                    Vector3 p = new(x+notch,h-down+(j==0 ? Wave(x)*.1f : R(-.036f,.036f)),z+push-flare);
                    float u = ledge ? Mathf.PingPong((x-start)/7.8f+.04f,1) : x*.128f;
                    int k = face.Point(p,u,1-down/(ledge ? 2.53f : 4.7f),Grey(value));
                    if (i>0 && j>0) face.Quad(k-levels-1,k-1,k,k-levels);
                }
            }
            if (ledge)
            {
                // Close the exposed left edge. The first strip follows the sculpted front.
                for (int j=0;j<levels;j++)
                {
                    var p = face.Position(j);
                    int k = face.Point(p,.04f,1-offsets[j]/2.53f,Grey(.66f));
                    face.Point(new Vector3(p.x,Top-offsets[j],4.8f),.84f,1-offsets[j]/2.53f,Grey(.46f));
                    if (j>0) face.Quad(k-2,k,k+1,k-1);
                }
            }
            var surface = top.Save(root,label+" top",materials[ledge ? "Lichen" : "Path"]);
            var shadow = surface.gameObject.AddComponent<AstraGrounding>();
            shadow.Height = h;
            shadow.Bodies = root.root.GetComponentsInChildren<Health>(true);
            face.Save(root,label+" face",materials[ledge ? "Escarpment" : "Cut earth"]);
            // Stop both lower strips at the cliff. The foreground cards extend in front of its base.
            for (int side=0;side<2;side++)
            {
                bool rear = side==1;
                float limit = ledge ? end : Lip + (rear ? .16f : -.08f);
                for (float x=start;x<limit;)
                {
                    float length = Mathf.Min(R(4.2f,7.7f),limit-x);
                    float scale = rear ? R(1.85f,2.9f) : ledge ? .55f : R(1.05f,1.22f);
                    bool flip = R(0,1)>.5f;
                    float bias = R(.02f,.085f);
                    for (int j=0;j<=22;j++)
                    {
                        float t = j/22f;
                        float tx = x+t*length;
                        float y = h+Wave(tx)*.085f+(rear ? .025f : -.051f);
                        float z = rear ? 3.45f+bias+Wave(tx) : Front(tx,ledge)-.18f-bias;
                        float u = flip ? 1-t : t;
                        Color c = new Color(.84f,.99f,1,1)*Shade(tx)*(rear ? .74f : 1.48f);
                        int k = verge.Point(new Vector3(tx,y-scale*.42f,z),u,.12f,c*.46f);
                        verge.Point(new Vector3(tx,y+scale*.3f,z),u,.84f,c);
                        if (j>0) verge.Quad(k-2,k-1,k+1,k);
                    }
                    if (x+length>=limit-.001f) break;
                    x+=length*R(.83f,.96f);
                }
            }
            verge.Save(root,label+" ferns",materials["Fringe"],false);
        }

        void Ground(Transform parent)
        {
            var root = Child(parent,"Understory");
            Bank(root,false);
            Bank(root,true);
            var scree = new AstraMesh();
            var leaves = new AstraMesh();
            var cover = new AstraMesh();
            for (int i=0;i<112;i++)
            {
                float x = R(-4,45);
                float z = R(3.2f,4.35f);
                float ground = x>Lip ? Top : 0;
                float radius = R(.11f,.68f);
                Boulder(scree,new Vector3(x,ground-.04f,z),radius);
                if (i%3==0)
                {
                    Vector3 stem = new(x,ground-.11f,z-.68f);
                    for (int j=0;j<6;j++)
                    {
                        var offset = new Vector3(R(-.92f,.92f),R(.24f,.89f),R(-.35f,.35f));
                        cover.Bough(stem,stem+offset,R(.4f,1),random.Next(4),new Color(.7f,1,.76f)*R(.6f,1.2f));
                    }
                }
            }
            for (int j=0;j<14;j++)
                Boulder(scree,new Vector3(R(25.48f,26.85f),-.07f,R(.72f,3.42f)),R(.27f,.93f));
            for (int i=0;i<195;i++)
            {
                float x=R(-4,44), z=R(0,1)>.5f ? R(-1.3f,-.55f) : R(.75f,2.85f);
                float y=x>Lip ? Top : 0;
                if (i%3==0) Boulder(scree,new Vector3(x,y-.01f,z),R(.04f,.14f));
                int scatter=random.Next(2,8);
                for (int j=0;j<scatter;j++)
                {
                    Vector3 p = new(x+R(-.4f,.4f),y+.017f,z+R(-.14f,.14f));
                    float angle=R(0,6.28f);
                    var v=new Vector3(Mathf.Cos(angle),.09f,Mathf.Sin(angle))*R(.035f,.115f);
                    var w=new Vector3(-v.z,.025f,v.x)*.5f;
                    Color c = Color.Lerp(new Color(.35f,.26f,.09f),new Color(1.6f,.61f,.14f),R(0,1));
                    int k = leaves.Point(p-v,0,0,c);
                    leaves.Point(p+w,0,1,c*.84f);
                    leaves.Point(p+v,1,1,c);
                    leaves.Point(p-w,1,0,c*1.33f);
                    leaves.Quad(k,k+1,k+2,k+3);
                }
            }
            scree.Save(root,"Outcrops",materials["Scree"]);
            leaves.Save(root,"Autumn leaves",materials["Litter"],false);
            cover.Save(root,"Low branches",materials["Sprays"],false);
            // Dark, close sprays at the bottom crop the cutaway in irregular groups.
            var close = new AstraMesh();
            foreach (float x in new[]{3.5f,8.1f,14.5f,17.8f,23.9f,30f,36.5f,40.5f})
            {
                float z = R(-5.5f,-4.2f);
                for (int j=0;j<9;j++)
                {
                    var stem = new Vector3(x+R(-.56f,.56f),-1.84f,z+R(-.3f,.3f));
                    var tip = stem + new Vector3(R(-2.3f,2.3f),R(.78f,1.66f),R(-.6f,.6f));
                    close.Bough(stem,tip,R(1.05f,2.08f),random.Next(4),new Color(.08f,.16f,.19f)*R(.55f,1.45f));
                }
            }
            close.Save(root,"Near sprays",materials["Sprays"],false);
        }

        void Boulder(AstraMesh mesh, Vector3 p, float r)
        {
            const int sides=8;
            float height = r*R(.42f,1.15f);
            for (int level=0;level<4;level++)
            {
                float radius = level==3 ? 0 : r*(level==2 ? .62f : 1);
                for (int i=0;i<sides;i++)
                {
                    float angle=i*2*Mathf.PI/sides;
                    Vector3 offset = new(radius*Mathf.Cos(angle)*R(.79f,1.18f),
                        height*((level-.6f)*.35f+R(-.095f,.095f)),radius*Mathf.Sin(angle)*.75f);
                    if (level==3) offset = new Vector3(r*.21f,height*.88f,0);
                    int k=mesh.Point(p+offset,0,0,Grey(.42f+.24f*level));
                    int next = i==sides-1 ? k-sides+1 : k+1;
                    if (level>0) mesh.Quad(k-sides,k,next,next-sides);
                }
            }
        }

        void Lights(Transform root)
        {
            var post = root.parent.Find("Exit lantern");
            if (post)
            {
                var hanger = new AstraMesh();
                hanger.Limb(new Vector3(.42f,1.93f,0),new Vector3(.42f,2.21f,0),.018f,.016f,8,Grey(.55f));
                var link = hanger.Save(root,"Lantern hanger",materials["Iron"]).transform;
                link.SetPositionAndRotation(post.position,post.rotation);
                link.localScale = post.localScale;
            }
            foreach (float x in new[]{4.4f,13.5f,21.2f,28.6f,36f})
            {
                var pool = Child(root,"Canopy opening").gameObject.AddComponent<Light>();
                pool.type=LightType.Spot;
                pool.color=new Color(.76f,.90f,1f);
                pool.range=10;
                pool.intensity=21;
                pool.spotAngle=63;
                pool.innerSpotAngle=19;
                pool.transform.localPosition=new Vector3(x-1.6f,x>Lip ? 6.7f : 4.8f,-1.1f);
                pool.transform.rotation=Quaternion.LookRotation(new Vector3(1.6f,-4.8f,1.2f));
            }
        }
    }
}
