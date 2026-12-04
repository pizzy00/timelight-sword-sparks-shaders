using System;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using TimeLightSparks;

namespace TimeLightSparks
{
    internal static class Log
    {
        public static void Info(string s) => Console.WriteLine("[INFO] " + s);
        public static void Error(string s) => Console.Error.WriteLine("[ERR] " + s);
    }
}

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static void Check(string name, bool cond, string detail = "")
    {
        if (cond) { _passed++; Console.WriteLine("  PASS: " + name); }
        else { _failed++; Console.Error.WriteLine("  FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")")); }
    }

    public static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--dump-shaders")
        {
            string outDir = args[1];
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "sparks.vert"), SparkShaders.Vertex);
            File.WriteAllText(Path.Combine(outDir, "sparks.frag"), SparkShaders.Fragment);
            Console.WriteLine("Dumped shaders to " + outDir);
            return 0;
        }

        Console.WriteLine("=== TimeLight Real Sword Sparks Unit Checks ===");

        // 1. Struct layout
        Check("SparkInstance is exact 64 bytes", Marshal.SizeOf<SparkInstance>() == 64, "got " + Marshal.SizeOf<SparkInstance>());

        // 2. Presets + clamp
        foreach (string p in SparkConfig.PresetNames)
        {
            var d = SparkConfig.BuildPreset(p);
            Check("Preset " + p + " valid", d != null && d.Preset == p);
        }

        // 3. Config JSON round-trip
        string tmpCfg = Path.Combine(Path.GetTempPath(), "tl_sparks_check.json");
        SparkConfig.ApplyPreset("arc_plasma_blue");
        SparkConfig.SaveFile(tmpCfg);
        SparkConfig.ApplyPreset("forged_steel");
        bool loaded = SparkConfig.TryLoadFile(tmpCfg, "test");
        Check("Config JSON round-trip", loaded && SparkConfig.Current.Preset == "arc_plasma_blue" && MathF.Abs(SparkConfig.Current.FlashIntensity - 24.0f) < 0.01f);
        try { File.Delete(tmpCfg); } catch { }

        // 4. Simulation: clash + carbon forks + ground ricochet + dynamic 3D lights
        SparkConfig.ApplyPreset("meitou_overdrive");
        var sim = new SparkSimulation();
        sim.SpawnClash(new Vector3(0f, 12f, 0f), Vector3.UnitY, Vector3.UnitX, 1.3f, ClashStyle.HeavyClash, isNight: true);
        Check("Clash spawns streaks", sim.TotalSparksSpawned > 100, "spawned=" + sim.TotalSparksSpawned);

        var buf = new SparkInstance[SparkSimulation.MaxInstances];
        int maxInst = 0;
        bool allFinite = true;

        for (int step = 0; step < 90; step++)
        {
            sim.Step(1f / 60f, step / 60.0, isNight: true, groundHeightAt: (x, z) => 0f);
            if (step == 0)
            {
                Check("Dynamic 3D light active on frame 0", sim.ActiveLights == 1, "lights=" + sim.ActiveLights);
                Check("Clash flash active on frame 0", sim.ActiveFlashes == 1, "flashes=" + sim.ActiveFlashes);
            }
            int n = sim.CollectInstances(new Vector3(0f, 20f, 50f), buf);
            if (n > maxInst) maxInst = n;
            for (int i = 0; i < n; i++)
            {
                var inst = buf[i];
                if (!float.IsFinite(inst.PosKind.X) || !float.IsFinite(inst.AxisSize.W) || !float.IsFinite(inst.ColorHdr.X))
                    allFinite = false;
            }
        }

        Check("Collected GPU instances > 120", maxInst > 120, "maxInst=" + maxInst);
        Check("All GPU instance values finite (no NaN/Inf)", allFinite);
        Check("Carbon-steel mid-air forks triggered", sim.TotalCarbonForks > 0, "forks=" + sim.TotalCarbonForks);
        Check("Terrain ground ricochet bounces triggered", sim.TotalGroundBounces > 0, "bounces=" + sim.TotalGroundBounces);

        // 5. Scheduled 5-hit sword duel
        sim.Clear();
        sim.ScheduleTestDuel(0.0, new Vector3(10f, 12f, 10f), Vector3.UnitX, -Vector3.UnitZ);
        long before = sim.TotalClashesFired;
        for (int step = 0; step < 90; step++)
        {
            sim.Step(1f / 60f, step / 60.0, isNight: false, groundHeightAt: (x, z) => 0f);
        }
        Check("5-hit sword duel fired all 5 clashes", sim.TotalClashesFired - before == 5, "delta=" + (sim.TotalClashesFired - before));

        Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }
}
