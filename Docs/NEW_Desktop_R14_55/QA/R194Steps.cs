#if !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine.LowLevel;
using Tick = System.Diagnostics.Stopwatch;

// Diagnostic build only. The clock slices are mutually exclusive wall times
// from one probe mark to the next (late in ScriptRunBehaviourLateUpdate).
internal static class R194Steps
{
    internal const string Header =
        ",wait_present_ms,present_ms,fixed_steps,physics_ms,fixed_script_ms,update_script_ms,late_script_ms,animation_ms,skin_ms,render_sync_ms,render_finish_ms,stream_ms,manual_render_ms,other_ms,loop_ms,physics_mcycles";

    enum Part
    {
        Wait, Present, Steps, Physics, Fixed, Update, Late, Animation, Skin,
        RenderSync, Finish, Stream, Manual, Other, Total
    }

    const int Frames = 110000;
    const int Stride = (int)Part.Total + 1;
    static long[] slices, samples;
    static long previous;
    static Part active, saved;
    static bool manual;
    static readonly double ToMs = 1000.0 / Tick.Frequency;

    // Only this thread's scheduled CPU cycles. Excludes other physics workers.
    // Keep the counter outside the wall-clock stride so it never enters loop_ms.
    static long[] physicsSamples;
    static long physicsCycles;
#if UNITY_STANDALONE_WIN
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern IntPtr GetCurrentThread();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
    static readonly IntPtr currentThread = GetCurrentThread(); // pseudo-handle
    static ulong physicsStart;
#endif
    static void BeginPhysicsCycles()
    {
#if UNITY_STANDALONE_WIN
        if (!QueryThreadCycleTime(currentThread, out physicsStart)) physicsCycles = -1;
#else
        physicsCycles = -1;
#endif
    }

    static void EndPhysicsCycles()
    {
#if UNITY_STANDALONE_WIN
        if (physicsCycles < 0) return;
        if (QueryThreadCycleTime(currentThread, out ulong end) && end >= physicsStart)
            physicsCycles += (long)(end - physicsStart);
        else physicsCycles = -1;
#endif
    }

    // Match only individual native nodes that are actually in this build.
    // Do not substitute a whole parent group for a missing native marker.
    static Part Classify(Type t)
    {
        if (t == null || t.Namespace != "UnityEngine.PlayerLoop" || t.DeclaringType == null)
            return Part.Other;
        switch (t.DeclaringType.Name + "." + t.Name)
        {
            case "TimeUpdate.WaitForLastPresentationAndUpdateTime":
                return Part.Wait;
            case "EarlyUpdate.PresentBeforeUpdate":
            case "PostLateUpdate.PresentAfterDraw":
                return Part.Present;
            case "FixedUpdate.PhysicsFixedUpdate": return Part.Physics;
            case "FixedUpdate.ScriptRunBehaviourFixedUpdate": return Part.Fixed;
            case "Update.ScriptRunBehaviourUpdate": return Part.Update;
            case "PreLateUpdate.ScriptRunBehaviourLateUpdate": return Part.Late;
            case "FixedUpdate.DirectorFixedUpdate":
            case "FixedUpdate.DirectorFixedUpdatePostPhysics":
            case "FixedUpdate.LegacyFixedAnimationUpdate":
            case "PreLateUpdate.DirectorUpdateAnimationBegin":
            case "PreLateUpdate.LegacyAnimationUpdate":
            case "PreLateUpdate.DirectorUpdateAnimationEnd":
            case "PreLateUpdate.DirectorDeferredEvaluate":
                return Part.Animation;
            case "PostLateUpdate.UpdateAllSkinnedMeshes":
                return Part.Skin;
            case "PreLateUpdate.EndGraphicsJobsAfterScriptUpdate":
            case "PostLateUpdate.EndGraphicsJobsAfterScriptLateUpdate":
                return Part.RenderSync;
            case "PostLateUpdate.UpdateAllRenderers":
            case "PostLateUpdate.DirectorRenderImage":
            case "PostLateUpdate.PreFinishFrameRendering":
            case "PostLateUpdate.FinishFrameRendering":
                return Part.Finish;
            case "Initialization.AsyncUploadTimeSlicedUpdate":
            case "EarlyUpdate.UpdateStreamingManager":
            case "EarlyUpdate.UpdateTextureStreamingManager":
            case "EarlyUpdate.UpdatePreloading":
            case "EarlyUpdate.UpdateContentLoading":
                return Part.Stream;
            default: return Part.Other;
        }
    }

    static void Enter(Part next)
    {
        long now = Tick.GetTimestamp();
        slices[(int)active] += now - previous;
        previous = now;
        active = next;
    }

    static PlayerLoopSystem Probe(Part part)
    {
        return new PlayerLoopSystem
        {
            type = typeof(R194Steps),
            updateDelegate = () =>
            {
                if (active == Part.Physics) EndPhysicsCycles();
                Enter(part);
                if (part == Part.Physics)
                {
                    slices[(int)Part.Steps]++;
                    BeginPhysicsCycles();
                }
            }
        };
    }

    static void Wrap(ref PlayerLoopSystem root, StringBuilder found)
    {
        var children = root.subSystemList;
        if (children == null || children.Length == 0) return;
        var list = new List<PlayerLoopSystem>(children.Length * 2);
        foreach (var source in children)
        {
            var node = source;
            var part = Classify(node.type);
            if (part == Part.Other)
            {
                Wrap(ref node, found);
                list.Add(node);
                continue;
            }
            found.Append(' ').Append(part).Append('=').Append(node.type.Name);
            list.Add(Probe(part));
            list.Add(node);
            list.Add(Probe(Part.Other));
        }
        root.subSystemList = list.ToArray();
    }

    internal static void Install()
    {
        if (samples != null) return;
        slices = new long[Stride];
        samples = new long[Frames * Stride];
        physicsSamples = new long[Frames];
        active = Part.Other;
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        var found = new StringBuilder("R194 LOOP");
        Wrap(ref loop, found);
        previous = Tick.GetTimestamp();
        PlayerLoop.SetPlayerLoop(loop);
        UnityEngine.Debug.Log(found.ToString());
    }

    // The manually submitted URP camera and its child cameras live inside
    // LateUpdate. Switch clocks around DrawFrame so Late excludes this render.
    internal static void CameraBegin()
    {
        if (samples == null || manual) return;
        saved = active;
        manual = true;
        Enter(Part.Manual);
    }

    internal static void CameraEnd()
    {
        if (!manual) return;
        Enter(saved);
        manual = false;
    }

    internal static void Mark(int j)
    {
        if (samples == null || (uint)j >= Frames) return;
        // Split the currently running LateUpdate at this exact boundary.
        // The rest of this LateUpdate belongs to the following CSV row.
        Enter(active);
        int offset = j * Stride;
        long total = 0;
        for (int i = 0; i < (int)Part.Total; i++)
        {
            long n = slices[i];
            if (i != (int)Part.Steps) total += n;
            samples[offset + i] = n;
            slices[i] = 0;
        }
        samples[offset + (int)Part.Total] = total;
        physicsSamples[j] = physicsCycles;
        physicsCycles = 0;
    }

    internal static string Row(int k)
    {
        var sb = new StringBuilder(200);
        int offset = k * Stride;
        for (int i = 0; i < Stride; i++)
        {
            sb.Append(',');
            long n = samples[offset + i];
            if (i == (int)Part.Steps) sb.Append(n);
            else sb.Append((n * ToMs).ToString("F6", CultureInfo.InvariantCulture));
        }
        long cycles = physicsSamples[k];
        sb.Append(',').Append(cycles < 0 ? "-1" : (cycles * 0.000001).ToString("F6", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}
#endif
