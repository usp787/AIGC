using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AIGC.Editor
{
    public static class ProjectChecks
    {
        [MenuItem("Tools/AIGC/Check Project")]
        public static void Run()
        {
            var pipeline = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
            if (!(pipeline is UniversalRenderPipelineAsset urp) || urp.scriptableRenderer == null)
                throw new InvalidOperationException("The active quality level needs a URP asset and renderer.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("Enable at least one scene in the build profile.");

            foreach (var scene in scenes)
            {
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path))
                    throw new InvalidOperationException($"Missing build scene: {scene.path}");
            }

            CheckCombatPhysics();
            Debug.Log($"[AIGC] Project check passed. Unity {Application.unityVersion}, " +
                      $"target {EditorUserBuildSettings.activeBuildTarget}, URP {urp.name}, " +
                      $"scenes {string.Join(", ", scenes.Select(scene => System.IO.Path.GetFileNameWithoutExtension(scene.path)))}.");
        }

        private static void CheckCombatPhysics()
        {
            int Layer(string name)
            {
                int layer = LayerMask.NameToLayer(name);
                return layer >= 0 ? layer : throw new InvalidOperationException($"Missing physics layer {name}.");
            }

            int player = Layer("Player"), enemy = Layer("Enemy"), hurtbox = Layer(HitQuery.HurtboxLayer);
            for (int i = 0; i < 32; i++)
            {
                if (!Physics2D.GetIgnoreLayerCollision(hurtbox, i))
                    throw new InvalidOperationException($"The Hurtbox layer must not collide with layer {i}.");
            }
            if (!Physics2D.GetIgnoreLayerCollision(player, enemy))
                throw new InvalidOperationException("Player and Enemy bodies must pass through each other.");
            if (Physics2D.GetIgnoreLayerCollision(player, 0) || Physics2D.GetIgnoreLayerCollision(enemy, 0))
                throw new InvalidOperationException("Player and Enemy bodies must collide with Default geometry.");
        }
    }
}
