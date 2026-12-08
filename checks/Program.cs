using System;
using System.Diagnostics;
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

        // 6. Eikonal Terrain SDF normal, closest-point pushout, and tangent-projector ricochet
        {
            Func<float, float, float> flat = (x, z) => 5.0f;
            float dFlat = SparkSimulation.EvaluateTerrainSdf(new Vector3(10f, 6.25f, -3f), flat, out Vector3 nFlat);
            Check("Flat terrain SDF normal is (0,1,0)", Vector3.Distance(nFlat, Vector3.UnitY) < 1e-5f, $"n={nFlat}");
            Check("Flat terrain SDF distance exact", MathF.Abs(dFlat - 1.25f) < 1e-4f, $"d={dFlat}");

            // 45-degree Kenshi hillside h(x, z) = x => outward normal = (-1/sqrt(2), 1/sqrt(2), 0)
            Func<float, float, float> slope45 = (x, z) => x;
            float invSqrt2 = 1.0f / MathF.Sqrt(2.0f);
            Vector3 expectedN = new Vector3(-invSqrt2, invSqrt2, 0f);
            float dSlope = SparkSimulation.EvaluateTerrainSdf(new Vector3(10f, 10.2f, 0f), slope45, out Vector3 nSlope);
            Check("45-deg hillside SDF normal exact", Vector3.Distance(nSlope, expectedN) < 1e-4f, $"n={nSlope}");
            Check("45-deg hillside SDF distance eikonal", MathF.Abs(dSlope - 0.2f * invSqrt2) < 1e-4f, $"d={dSlope}");

            // Tangent-projector orthogonality & idempotence (P_T^2 = P_T, P_T(v) . n = 0)
            var rawJitter = new Vector3(6.5f, -3.2f, 4.1f);
            Vector3 jTan = SparkSimulation.ProjectTangent(rawJitter, nSlope);
            Vector3 jTan2 = SparkSimulation.ProjectTangent(jTan, nSlope);
            Check("Tangent projector orthogonal to normal", MathF.Abs(Vector3.Dot(jTan, nSlope)) < 1e-5f);
            Check("Tangent projector idempotent", Vector3.Distance(jTan, jTan2) < 1e-5f);

            // Spark flying strictly horizontally (Vel.Y == 0) into the 45-deg hillside:
            // old Vel.Y < 0 check would miss this; SDF reflection catches it and deflects upward/back!
            var hitPos = new Vector3(10f, 10.05f, 0f);
            var hitVel = new Vector3(40f, 0f, 5f);
            float sdfHit = SparkSimulation.EvaluateTerrainSdf(hitPos, slope45, out Vector3 nHit);
            bool bounced = SparkSimulation.ReflectFromSdfSurface(
                ref hitPos, ref hitVel, sdfHit, nHit,
                elasticity: 0.45f, tangentFriction: 0.75f, rawRoughness: Vector3.Zero);
            float sdfAfter = SparkSimulation.EvaluateTerrainSdf(hitPos, slope45, out _);
            Check("Horizontal spark bounces off 45-deg slope", bounced && Vector3.Dot(hitVel, nHit) > 0f && hitVel.Y > 5f,
                $"bounced={bounced} vel={hitVel}");
            Check("Closest-point normal-ray pushout clears slope", sdfAfter >= 0.17f, $"sdfAfter={sdfAfter}");
        }

        // 7. Noise-floored log-gap simulation perf guard (BAIR FantasticML scoring pattern)
        {
            Func<float, float, float> dunes = (x, z) => 8.0f * MathF.Sin(x * 0.08f) * MathF.Cos(z * 0.08f);
            SparkConfig.ApplyPreset("combat_balanced");
            var perfSim = new SparkSimulation();
            var perfBuf = new SparkInstance[SparkSimulation.MaxInstances];
            const int trials = 9;
            const int framesPerTrial = 60;
            double[] msPerFrame = new double[trials];

            // Warmup JIT
            perfSim.SpawnClash(new Vector3(0f, 10f, 0f), Vector3.UnitY, Vector3.UnitX, 1.3f, ClashStyle.HeavyClash, false);
            for (int f = 0; f < 20; f++) perfSim.Step(1f / 60f, f / 60.0, false, dunes);

            for (int t = 0; t < trials; t++)
            {
                perfSim.Clear();
                for (int c = 0; c < 6; c++)
                    perfSim.SpawnClash(new Vector3(c * 4f, 9f, c * -3f), Vector3.UnitY, Vector3.UnitX, 1.2f, ClashStyle.SwordParry, false);

                var sw = Stopwatch.StartNew();
                for (int f = 0; f < framesPerTrial; f++)
                {
                    perfSim.Step(1f / 60f, (t * framesPerTrial + f) / 60.0, false, dunes);
                    perfSim.CollectInstances(new Vector3(0f, 25f, 55f), perfBuf);
                }
                sw.Stop();
                msPerFrame[t] = sw.Elapsed.TotalMilliseconds / framesPerTrial;
            }

            Array.Sort(msPerFrame);
            double medianMs = msPerFrame[trials / 2];
            double[] absDevs = new double[trials];
            for (int t = 0; t < trials; t++) absDevs[t] = Math.Abs(msPerFrame[t] - medianMs);
            Array.Sort(absDevs);
            double madNoiseFloor = Math.Max(absDevs[trials / 2] * 1.4826, 0.005);
            // Log-gap score against a 2.0 ms budget ceiling (0.0 ms ideal limit) floored by run-to-run noise
            const double budgetMs = 2.0;
            double logGapScore = Math.Log(budgetMs / Math.Max(medianMs, madNoiseFloor));
            Console.WriteLine($"  PERF: sloped-terrain SDF sim median={medianMs:F4} ms/frame, noiseFloor={madNoiseFloor:F4} ms, logGap={logGapScore:F2}");
            Check("Sloped-terrain SDF sim stays well under 1.0 ms/frame budget", medianMs < 1.0 && logGapScore > 0.69,
                $"median={medianMs:F4}ms logGap={logGapScore:F2}");
        }

        Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }
}
