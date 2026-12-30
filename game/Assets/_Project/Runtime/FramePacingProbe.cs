using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AIGC
{
    // Allow only this simulated device to keep feeding the benchmark without window focus.
    [InputControlLayout(stateType = typeof(GamepadState), canRunInBackground = true)]
    internal sealed class BenchmarkGamepad : Gamepad { }

    /// <summary>
    /// Frame-time diagnostics. F3 toggles an overlay of recent frames. With -benchmark on the command line the
    /// player runs the combat benchmark: it loads CombatRoom whatever the startup scene is, drives a virtual gamepad
    /// in the last arena, records unscaled frame times after a warm-up, writes a report and quits. Optional:
    /// -benchmark-warmup, -benchmark-seconds and -benchmark-out. Use -benchmark-forest for ForestAstra
    /// or -benchmark-fallen for FallenTrees, or -benchmark-village, -benchmark-shrine, -benchmark-overlook, -benchmark-gate,
    /// -benchmark-hall, -benchmark-gallery or -benchmark-chapel for VillageStreet, WaysideShrine, CastleOverlook, GreatGate,
    /// GrandHall, LongGallery or CastleChapel, which have no enemies.
    /// -benchmark-uncapped lifts the 60 FPS cap for the run, so frame times show the cost of a change, not the cap.
    /// The report also lists every frame over 25 ms in the whole run with the gameplay events around it.
    /// -benchmark-trace followed by a file path saves every pipeline state the run draws with, as a collection for
    /// PipelineWarmup. Unity traces only in development players.
    /// </summary>
    public sealed class FramePacingProbe : MonoBehaviour
    {
        private const int OverlayFrames = 300;
        public const string BenchmarkScene = "CombatRoom";
        private string benchmarkScene = BenchmarkScene;
        private readonly float[] recent = new float[OverlayFrames];
        private readonly List<float> samples = new();
        private int recentCount;
        private int recentHead;
        private bool overlay;
        private string overlayText = "";
        private float overlayRefresh;
        private GUIStyle style;

        private bool benchmark;
        private bool benchmarkForest;
        private bool uncapped;
        private float warmup = 5f;
        private float duration = 20f;
        private string output;
        private string traceOutput;
        private GraphicsStateCollection trace;
        private float started = -1f;
        private bool lostFocus;
        private bool focusedAtStart;
        private Gamepad pad;
        private CombatRoom room;
        private int shots;
        private int dodges;

        // Hitch trace for the whole run, warm-up included, so a first-use cost shows up wherever it lands.
        private const float SpikeSeconds = 0.025f;
        private const int MaxSpikes = 24;
        private readonly List<string> spikes = new();
        private readonly StringBuilder events = new();
        private string previousEvents = "";
        private int spikeCount;
        private int seenStrikes, seenDodges, seenHitsTaken, seenEnemyHits, seenShots, seenCollections;

        private void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-benchmark": benchmark = true; break;
                    case "-benchmark-forest": benchmark = true; benchmarkForest = true; benchmarkScene = "ForestAstra"; break;
                    case "-benchmark-village": benchmark = true; benchmarkScene = "VillageStreet"; break;
                    case "-benchmark-fallen": benchmark = true; benchmarkScene = "FallenTrees"; break;
                    case "-benchmark-shrine": benchmark = true; benchmarkScene = "WaysideShrine"; break;
                    case "-benchmark-overlook": benchmark = true; benchmarkScene = "CastleOverlook"; break;
                    case "-benchmark-gate": benchmark = true; benchmarkScene = "GreatGate"; break;
                    case "-benchmark-hall": benchmark = true; benchmarkScene = "GrandHall"; break;
                    case "-benchmark-gallery": benchmark = true; benchmarkScene = "LongGallery"; break;
                    case "-benchmark-chapel": benchmark = true; benchmarkScene = "CastleChapel"; break;
                    case "-benchmark-uncapped": uncapped = true; break;
                    case "-benchmark-warmup": warmup = ParseSeconds(args, ++i, warmup); break;
                    case "-benchmark-seconds": duration = ParseSeconds(args, ++i, duration); break;
                    case "-benchmark-out": if (i + 1 < args.Length) output = args[++i]; break;
                    case "-benchmark-trace": if (i + 1 < args.Length) traceOutput = args[++i]; break;
                }
            }
            if (benchmark)
                SceneManager.sceneLoaded += BeginBenchmark;
        }

        private static float ParseSeconds(string[] args, int index, float fallback) =>
            index < args.Length && float.TryParse(args[index], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;

        private void BeginBenchmark(Scene scene, LoadSceneMode mode)
        {
            if (benchmarkForest)
            {
                if (scene.name == "ForestHeroine" || scene.name == "ForestAstra")
                    benchmarkScene = scene.name;
                else if (Application.CanStreamedLevelBeLoaded("ForestHeroine"))
                    benchmarkScene = "ForestHeroine";
                else if (Application.CanStreamedLevelBeLoaded("ForestAstra"))
                    benchmarkScene = "ForestAstra";
            }
            if (scene.name != benchmarkScene && Application.CanStreamedLevelBeLoaded(benchmarkScene))
            {
                // Another room starts the player. Switch to the benchmark arena and begin when it has loaded.
                SceneManager.LoadScene(benchmarkScene);
                return;
            }
            SceneManager.sceneLoaded -= BeginBenchmark;
            room = scene.name == benchmarkScene ? FindAnyObjectByType<CombatRoom>() : null;
            if (room == null)
            {
                Debug.LogError($"[AIGC] The benchmark needs {benchmarkScene} in the build list.");
                Application.Quit(1);
                return;
            }
            room.BeginBenchmark();
            // The bot must not walk or press its way into another room, or use anything else.
            foreach (var item in FindObjectsByType<Interactable>(FindObjectsInactive.Exclude))
                item.GetComponent<Collider2D>().enabled = false;
            var large = FindAnyObjectByType<RevealCamera>();
            if (large != null)
            {
                // The largest picture that the room can show, from where the player would see it.
                var mark = FindAnyObjectByType<Landmark>();
                room.Player.Motor.Warp(new Vector2(mark != null ? mark.transform.position.x : large.Focus - 4f, room.Player.transform.position.y));
                large.Reveal = true;
                if (FindAnyObjectByType<CandleRow>() is { } candles)
                    foreach (var flame in candles.Flames)
                        flame.SetActive(true);
            }
            if (uncapped)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            if (!string.IsNullOrEmpty(traceOutput))
            {
                // Record every pipeline state the run draws with, from the room's first frame, for PipelineWarmup.
                if (!Debug.isDebugBuild)
                    Debug.LogWarning("[AIGC] Unity traces pipeline states only in development players. Use ForestStage.BuildTrace.");
                trace = new GraphicsStateCollection();
                if (!trace.BeginTrace())
                {
                    Debug.LogError("[AIGC] Pipeline state tracing is not available in this player.");
                    trace = null;
                }
            }
            room.Player.DodgeStarted += () => dodges++;
            foreach (var encounter in room.Encounters)
            {
                foreach (var enemy in encounter.Enemies)
                {
                    if (enemy.TryGetComponent(out Sentry sentry))
                        sentry.Fired += _ => shots++;
                }
            }
            // Keep running if the window loses focus, so the run cannot stall. The report records focus.
            Application.runInBackground = true;
            InputSystem.RegisterLayout<BenchmarkGamepad>();
            pad = InputSystem.AddDevice<BenchmarkGamepad>("BenchmarkPad");
            started = Time.unscaledTime;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && started >= 0f)
                lostFocus = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            recent[recentHead] = dt;
            recentHead = (recentHead + 1) % OverlayFrames;
            recentCount = Mathf.Min(recentCount + 1, OverlayFrames);

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame)
                overlay = !overlay;
            if (overlay && Time.unscaledTime >= overlayRefresh)
            {
                overlayRefresh = Time.unscaledTime + 0.5f;
                overlayText = $"Last {recentCount} frames\n{Stats.From(recent, recentCount).Summary()}";
            }

            if (started >= 0f)
                RunBenchmark(dt);
        }

        private void RunBenchmark(float dt)
        {
            float t = Time.unscaledTime - started;
            TraceSpike(t, dt);
            DriveBot(t);
            if (t < warmup)
                return;
            if (samples.Count == 0)
            {
                focusedAtStart = Application.isFocused;
                lostFocus = false;
            }
            samples.Add(dt);
            if (t < warmup + duration)
                return;
            started = -1f;
            Report();
            Application.Quit();
        }

        /// <summary>
        /// Records each frame over 25 ms with the gameplay events seen since the last frame and the frame before,
        /// because a slow frame usually renders what the previous update started.
        /// </summary>
        private void TraceSpike(float t, float dt)
        {
            events.Clear();
            Note(room.Player.Chain.Started, ref seenStrikes, "strike");
            Note(dodges, ref seenDodges, "dodge");
            Note(room.Player.Health.HitsTaken, ref seenHitsTaken, "hurt");
            Note(EnemyHits(), ref seenEnemyHits, "enemyhit");
            Note(shots, ref seenShots, "shot");
            Note(GC.CollectionCount(0), ref seenCollections, "gc");
            string now = events.ToString();
            if (dt > SpikeSeconds && t > 0f)
            {
                spikeCount++;
                if (spikes.Count < MaxSpikes)
                {
                    spikes.Add(string.Format(CultureInfo.InvariantCulture, "{0}{1:0.00}s={2:0.0}ms strike{3} events[{4}|{5}]",
                        t < warmup ? "warmup@" : "@", t, dt * 1000f, room.Player.Chain.Index + 1, previousEvents, now));
                }
            }
            previousEvents = now;
        }

        private void Note(int value, ref int seen, string label)
        {
            if (value == seen)
                return;
            if (events.Length > 0)
                events.Append(' ');
            events.Append(label);
            if (room.Player.Chain.IsFinisher && label == "strike")
                events.Append("3");
            seen = value;
        }

        private void DriveBot(float t)
        {
            // Run back and forth, jump, attack and dodge on fixed periods.
            var state = new GamepadState { leftStick = new Vector2(Mathf.Repeat(t, 4f) < 2f ? 1f : -1f, 0f) };
            if (Mathf.Repeat(t, 1.1f) < 0.05f)
                state = state.WithButton(GamepadButton.South);
            if (Mathf.Repeat(t, 0.3f) < 0.05f)
                state = state.WithButton(GamepadButton.West);
            if (Mathf.Repeat(t + 0.6f, 2.3f) < 0.05f)
                state = state.WithButton(GamepadButton.East);
            InputSystem.QueueStateEvent(pad, state);
        }

        private void Report()
        {
            var stats = Stats.From(samples.ToArray(), samples.Count);
            var display = Screen.currentResolution;
            string traced = "off";
            if (trace != null)
            {
                trace.EndTrace();
                traced = trace.SaveToFile(traceOutput)
                    ? $"{traceOutput} variants={trace.variantCount} states={trace.totalGraphicsStateCount}"
                    : $"failed to save {traceOutput}";
            }
            var warmer = FindAnyObjectByType<PipelineWarmup>();
            var text = new StringBuilder()
                .AppendLine("AIGC frame pacing benchmark")
                .AppendLine($"utc={DateTime.UtcNow:O} unity={Application.unityVersion} development={Debug.isDebugBuild}")
                .AppendLine($"scenario={SceneManager.GetActiveScene().name}, last arena, immortal player and enemies, virtual gamepad enabled={pad.enabled}")
                .AppendLine($"render={Screen.width}x{Screen.height} mode={Screen.fullScreenMode} display={display.width}x{display.height}@{display.refreshRateRatio.value:0.##}Hz")
                .AppendLine($"gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType}")
                .AppendLine($"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} vsync={QualitySettings.vSyncCount} " +
                            $"target_fps={Application.targetFrameRate} fixed_dt={Time.fixedDeltaTime:0.###}")
                .AppendLine($"warmup_s={warmup:0.#} focused_at_start={focusedAtStart} focused_at_end={Application.isFocused} lost_focus_during_measurement={lostFocus}")
                .AppendLine($"combat_whole_run strikes={room.Player.Chain.Started} dodges={dodges} player_hits_taken={room.Player.Health.HitsTaken} " +
                            $"enemy_hits_taken={EnemyHits()} shots_fired={shots}")
                .AppendLine(stats.ToString())
                .AppendLine($"spikes_over_25ms_whole_run={spikeCount} {string.Join(", ", spikes)}")
                .AppendLine($"pso_warmed={(warmer != null ? warmer.Warmed : 0)} pso_trace={traced}")
                .ToString();
            string path = string.IsNullOrEmpty(output) ? Path.Combine(Application.persistentDataPath, "frame-pacing.txt") : output;
            File.WriteAllText(path, text);
            Debug.Log($"[AIGC] Frame pacing written to {path}\n{text}");
        }

        private int EnemyHits()
        {
            int hits = 0;
            foreach (var encounter in room.Encounters)
            {
                foreach (var enemy in encounter.Enemies)
                    hits += enemy.HitsTaken;
            }
            return hits;
        }

        private void OnGUI()
        {
            if (!overlay)
                return;
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true, fontSize = Mathf.Max(14, Screen.height / 54) };
            GUI.Box(new Rect(12f, Screen.height * 0.1f, Screen.height * 0.62f, Screen.height * 0.13f), overlayText, style);
        }

        private readonly struct Stats
        {
            private readonly int frames;
            private readonly float seconds;
            private readonly float p95;
            private readonly float p99;
            private readonly float max;
            private readonly int late;
            private readonly int missed;

            private Stats(float[] sorted, int count)
            {
                frames = count;
                seconds = 0f;
                late = missed = 0;
                for (int i = 0; i < count; i++)
                {
                    seconds += sorted[i];
                    // A frame over 20 ms is late for 60 FPS. Over 25 ms it misses at least one 60 Hz slot.
                    if (sorted[i] > 0.020f) late++;
                    if (sorted[i] > 0.025f) missed++;
                }
                p95 = count > 0 ? sorted[Mathf.Clamp(Mathf.CeilToInt(count * 0.95f) - 1, 0, count - 1)] : 0f;
                p99 = count > 0 ? sorted[Mathf.Clamp(Mathf.CeilToInt(count * 0.99f) - 1, 0, count - 1)] : 0f;
                max = count > 0 ? sorted[count - 1] : 0f;
            }

            public static Stats From(float[] values, int count)
            {
                var sorted = new float[count];
                Array.Copy(values, sorted, count);
                Array.Sort(sorted);
                return new Stats(sorted, count);
            }

            public string Summary() => string.Format(CultureInfo.InvariantCulture,
                "{0:0.0} FPS avg   p95 {1:0.0} ms   max {2:0.0} ms\n>20 ms: {3}   >25 ms: {4}   cap {5}   vSync {6}",
                seconds > 0f ? frames / seconds : 0f, p95 * 1000f, max * 1000f, late, missed, Application.targetFrameRate, QualitySettings.vSyncCount);

            public override string ToString() => string.Format(CultureInfo.InvariantCulture,
                "frames={0} seconds={1:0.00} avg_fps={2:0.0} p95_ms={3:0.00} p99_ms={4:0.00} max_ms={5:0.00} over_20ms={6} over_25ms={7} target_fps={8} vsync={9}",
                frames, seconds, seconds > 0f ? frames / seconds : 0f, p95 * 1000f, p99 * 1000f, max * 1000f, late, missed,
                Application.targetFrameRate, QualitySettings.vSyncCount);
        }
    }
}
