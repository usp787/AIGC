using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AIGC.Tests
{
    public class AstraAssetTests
    {
        const string Folder = "Assets/_Project/Forest/Astra/";
        const string Scene = "Assets/_Project/Scenes/ForestAstra.unity";

        [Test]
        public void RoomKeepsNeonPaintingsAndBothLooksWithAstraSurfacePasses()
        {
            var assets = AssetDatabase.GetDependencies(Scene);
            foreach (var path in new[]{"ForestBackdropFarNeon.png","ForestBackdropMidPinesNeon.png",
                         "KnightOpus.fbx","DuelistOpus.fbx","GoblinBladeNeon.fbx","GoblinArcherOpus.fbx"})
                Assert.IsTrue(assets.Any(a => a.EndsWith("/"+path)),path);
            foreach (var name in new[]{"KnightSteel","DuelistCoat","GoblinOlive","Path","Lichen","Trunks","Sprays","Escarpment"})
            {
                string path = Folder+"Generated/"+name+".mat";
                CollectionAssert.Contains(assets,path);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.IsNotNull(m.GetTexture("_BaseMap"));
                Assert.IsFalse(ShaderUtil.ShaderHasError(m.shader));
                foreach (var pass in new[]{"ForwardLit","DepthNormals","DepthOnly","ShadowCaster"})
                    Assert.GreaterOrEqual(m.FindPass(pass),0,name+" needs "+pass);
            }
            Assert.IsFalse(AssetDatabase.GetDependencies("Assets/_Project/Scenes/ForestEncounter.unity")
                .Any(a => a.StartsWith(Folder)), "The original forest should work without Astra assets");
        }

        [Test]
        public void CutawaySpansTheRoadAndContinuesBeneathTheEntireLedge()
        {
            Mesh MeshFor(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Generated/"+name+".asset");
            var cut = MeshFor("Trail face").bounds;
            Assert.Less(cut.min.x,0);
            Assert.Greater(cut.max.x,40);
            Assert.Less(cut.min.y,-4);
            Assert.GreaterOrEqual(cut.max.y,0);
            Assert.AreEqual(26.5f,MeshFor("Ridge top").bounds.min.x,.001f);
            Assert.IsTrue(MeshFor("Trail ferns").vertices.Where(v => v.z < 0).All(v => v.x <= 26.5f),
                "Ground foliage must not pierce the front of the cliff.");
            Assert.IsNotNull(MeshFor("Lantern hanger"));
            foreach (var point in MeshFor("Ridge top").vertices.Where(v => Mathf.Abs(v.z)<.4f))
                Assert.AreEqual(1.9f,point.y,.001f);
        }
    }
}
