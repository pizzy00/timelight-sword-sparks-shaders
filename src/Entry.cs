// TimeLight Real Sword Sparks: mod entry point and Harmony initialization.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Game.DevTools;
using Meitou.Modding;

namespace TimeLightSparks
{
    public sealed class SparksEntry : IMod
    {
        public void Initialize(ModContext context)
        {
            Log.Bind(context.Id);

            try
            {
                if (!string.IsNullOrEmpty(context.Folder) && File.Exists(Path.Combine(context.Folder, "off")))
                {
                    Log.Info("TimeLight Real Sword Sparks " + SparkConfig.Version + " is OFF ('off' file in mod folder)");
                    return;
                }
            }
            catch { }

            try { StartOptions(context); }
            catch (Exception e) { Log.Error("options init failed: " + e.Message); }

            if (!string.IsNullOrEmpty(context.Id))
            {
                try { context.Harmony.UnpatchAll(context.Id); }
                catch (Exception e) { Log.Error("unpatch failed: " + e.Message); }
            }

            int ok = 0, failed = 0;
            void Try(string what, Action patch)
            {
                try { patch(); ok++; }
                catch (Exception e)
                {
                    failed++;
                    Log.Error("patch " + what + " failed: " + e.GetType().Name + ": " + e.Message);
                }
            }

            Try("DevConsole.Execute (sparks command)", () => context.Harmony.Patch(
                AccessTools.Method(typeof(DevConsole), nameof(DevConsole.Execute), new[] { typeof(string) })
                    ?? throw new MissingMethodException("DevConsole.Execute(string)"),
                prefix: new HarmonyMethod(typeof(Commands), nameof(Commands.ExecutePrefix))));

            Try("SparkRuntime (HDR Vulkan sparks + dynamic 3D lights)", () => ApplyRuntime(context.Harmony, Try));

            Try("ModContext.AddCombatHitFeed (blade tangent & armor/robot sparks)", () =>
            {
                context.AddCombatHitFeed(SparkRuntime.OnCombatHits);
            });

            Log.Info("TimeLight Real Sword Sparks " + SparkConfig.Version +
                     " ready (" + ok + " hooks ok, " + failed + " failed; preset=" + SparkConfig.Current.Preset +
                     ", on=" + SparkConfig.Current.On + "; console: sparks)");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartOptions(ModContext context) => SparkOptions.Start(context);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyRuntime(Harmony harmony, Action<string, Action> tryPatch) => SparkRuntime.ApplyPatches(harmony, tryPatch);
    }

    internal static class Log
    {
        private static string _prefix = "mod       timelight-sparks: ";
        public static void Bind(string id) => _prefix = "mod       " + (id ?? "timelight-sparks") + ": ";
        public static void Info(string text) { try { Console.WriteLine(_prefix + text); } catch { } }
        public static void Error(string text) { try { Console.Error.WriteLine(_prefix + text); } catch { } }
    }
}
