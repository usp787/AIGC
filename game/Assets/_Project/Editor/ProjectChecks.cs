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

            Debug.Log($"[AIGC] Project check passed. Unity {Application.unityVersion}, " +
                      $"target {EditorUserBuildSettings.activeBuildTarget}, URP {urp.name}, " +
                      $"first scene {scenes[0].path}.");
        }
    }
}
