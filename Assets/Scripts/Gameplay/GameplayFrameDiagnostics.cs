#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

// Bounded in-memory sampling only during gameplay; disk output happens while paused.
[DefaultExecutionOrder(32000)]
public sealed class GameplayFrameDiagnostics : MonoBehaviour
{
    struct Stall { public float time, ms; public double cpuMs; public int level, collections, projectiles, boardChildren, lightningFrame; public long bytes; }
    readonly Stall[] stalls = new Stall[256];
    GameController game;
    int next, count, frames, slowFrames, previousCollections;
    ProfilerRecorder allocations, mainThread;
    bool wasRunning, dirty;
    void Awake() { game = GetComponent<GameController>(); ResetCounters(); }
    void OnEnable()
    {
        allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
        wasRunning = false;
        ResetCounters();
    }
    void ResetCounters() { previousCollections = GC.CollectionCount(0); }
    void LateUpdate()
    {
        bool running = game && !game.IsInitializing && Time.timeScale > 0 && Application.isFocused;
        if (!running)
        {
            if (wasRunning) Flush();
            wasRunning = false; ResetCounters(); return;
        }
        int collections = GC.CollectionCount(0);
        if (wasRunning)
        {
            frames++;
            float ms = Time.unscaledDeltaTime * 1000;
            if (ms >= 50)
            {
                stalls[next] = new Stall { time = Time.realtimeSinceStartup, ms = ms, level = game.CurrentLevel,
                    collections = collections - previousCollections,
                    // Delta time measures the previous frame. Zero marks strike activation.
                    lightningFrame = game.LastLightningFrame < 0 ? -1 : Time.frameCount - 1 - game.LastLightningFrame,
                    bytes = allocations.Valid && allocations.Count > 0 ? allocations.LastValue : -1,
                    cpuMs = mainThread.Valid && mainThread.Count > 0 ? mainThread.LastValue / 1000000.0 : -1,
                    projectiles = game.DiagnosticActiveProjectileCount, boardChildren = game.DiagnosticBoardVisualCount };
                next = (next + 1) % stalls.Length; count = Mathf.Min(count + 1, stalls.Length);
                slowFrames++; dirty = true;
            }
        }
        previousCollections = collections; wasRunning = true;
    }
    void OnDisable() { Flush(); allocations.Dispose(); mainThread.Dispose(); }
    void Flush()
    {
        if (!dirty) return;
        try
        {
            var text = new StringBuilder("# Frames observed: " + frames + "; frames >= 50ms: " + slowFrames + "\n");
            text.AppendLine("# CPU/allocation counters describe the last completed frame; -1 means unavailable. Object counts describe the current frame.");
            text.AppendLine("realtime_seconds,level,frame_ms,gc_collections,allocated_bytes,main_thread_ms,active_projectiles,board_child_count,frames_since_lightning");
            for (int i = 0; i < count; i++)
            {
                var s = stalls[(next - count + i + stalls.Length) % stalls.Length];
                text.AppendFormat(CultureInfo.InvariantCulture,"{0:F2},{1},{2:F2},{3},{4},{5:F2},{6},{7},{8}\n",s.time,s.level,s.ms,s.collections,s.bytes,s.cpuMs,s.projectiles,s.boardChildren,s.lightningFrame);
            }
#if UNITY_EDITOR
            string folder = Path.Combine(Application.dataPath, "../Logs");
#else
            string folder = Path.Combine(Application.persistentDataPath, "Performance");
#endif
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "GameplayFrameStalls.csv"), text.ToString());
            dirty = false;
        }
        catch (Exception error) { Debug.LogWarning("Could not write local frame diagnostics: " + error.Message); dirty = false; }
    }
}
#endif
