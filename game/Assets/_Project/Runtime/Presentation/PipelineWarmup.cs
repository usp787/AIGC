using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace AIGC
{
    /// <summary>
    /// Creates the room's pipeline states while the scene loads. On a fresh install or after a driver update, Direct3D 12
    /// otherwise builds each state the first time something draws with it, and the frame where that happens mid-fight
    /// stalls. The collections come from a traced benchmark run; see the Phase3E-Stage section of game/README.md. A
    /// collection traced for another graphics API or platform is skipped, so the editor and other players load as before.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class PipelineWarmup : MonoBehaviour
    {
        [Tooltip("Traced collections, one for each graphics API they were recorded with.")]
        public GraphicsStateCollection[] Collections = Array.Empty<GraphicsStateCollection>();

        /// <summary>Pipeline states created by this component in this session.</summary>
        public int Warmed { get; private set; }

        private void Awake()
        {
            var watch = Stopwatch.StartNew();
            foreach (var collection in Collections)
            {
                if (collection == null || collection.isWarmedUp || !Matches(collection))
                    continue;
                // Block here: the load already holds the first frame, and nothing below may draw before the states exist.
                collection.WarmUp().Complete();
                Warmed += collection.totalGraphicsStateCount;
            }
            if (Warmed > 0)
                Debug.Log($"[AIGC] Warmed {Warmed} pipeline states in {watch.ElapsedMilliseconds} ms");
        }

        /// <summary>True when the collection was traced with the running graphics API on this platform.</summary>
        public static bool Matches(GraphicsStateCollection collection) =>
            collection.graphicsDeviceType == SystemInfo.graphicsDeviceType && collection.runtimePlatform == Application.platform;
    }
}
