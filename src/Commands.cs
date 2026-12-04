// TimeLight Real Sword Sparks: DevConsole 'sparks' command.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Meitou.Game.DevTools;

namespace TimeLightSparks
{
    internal static class Commands
    {
        private static readonly ConditionalWeakTable<DevConsole, object> Seen = new ConditionalWeakTable<DevConsole, object>();
        private static readonly object Registered = new object();

        public const string Usage =
            "sparks [status|on|off|preset <name>|test [robot]|duel|set <key> <value>|clear|save]";

        public static void ExecutePrefix(DevConsole __instance)
        {
            try
            {
                if (__instance == null || Seen.TryGetValue(__instance, out _)) return;
                Seen.AddOrUpdate(__instance, Registered);
                Register(__instance);
            }
            catch (Exception e)
            {
                Log.Error("the sparks command was not added: " + e.Message);
            }
        }

        private static void Register(DevConsole con)
        {
            con.Register(new ConsoleCommand("sparks",
                Usage,
                "TimeLight Real Sword Sparks: Vulkan HDR analytic sword-clash sparks, electric blue-white flash, and dynamic 3D lights. No argument: status JSON.",
                (args, c) =>
                {
                    var r = Run(args);
                    if (r.Ok) c.Print(r.Text, DevConsole.Kind.Info);
                    else c.Error(r.Text);
                }));
        }

        public static (bool Ok, string Text) Run(IReadOnlyList<string> args)
        {
            try
            {
                if (args == null || args.Count == 0 ||
                    (args.Count == 1 && args[0].Equals("status", StringComparison.OrdinalIgnoreCase)))
                {
                    return (true, SparkRuntime.StatusJson());
                }

                string verb = args[0].ToLowerInvariant();
                switch (verb)
                {
                    case "on":
                        SparkConfig.ApplyKeyValue("on", "on");
                        SparkConfig.SaveAll();
                        return (true, "sparks ON (preset=" + SparkConfig.Current.Preset + ")");

                    case "off":
                        SparkConfig.ApplyKeyValue("on", "off");
                        SparkConfig.SaveAll();
                        return (true, "sparks OFF");

                    case "preset":
                        if (args.Count < 2)
                            return (true, "presets: " + string.Join(", ", SparkConfig.PresetNames));
                        SparkConfig.ApplyPreset(args[1]);
                        SparkConfig.SaveAll();
                        return (true, "preset applied: " + SparkConfig.Current.Preset);

                    case "test":
                        ClashStyle st = args.Count >= 2 && args[1].Equals("robot", StringComparison.OrdinalIgnoreCase)
                            ? ClashStyle.RobotArc
                            : ClashStyle.HeavyClash;
                        return (true, SparkRuntime.TriggerTestClash(st));

                    case "duel":
                        return (true, SparkRuntime.TriggerTestDuel());

                    case "clear":
                        SparkRuntime.Sim.Clear();
                        return (true, "sparks cleared");

                    case "save":
                        SparkConfig.SaveAll();
                        return (true, "saved timelight-sparks.json");

                    case "set":
                        if (args.Count < 3)
                            return (false, "usage: sparks set <key> <value>");
                        if (SparkConfig.ApplyKeyValue(args[1], args[2]))
                        {
                            SparkConfig.SaveAll();
                            return (true, "set " + args[1] + " = " + args[2]);
                        }
                        return (false, "unknown key or invalid value: " + args[1]);

                    default:
                        return (false, Usage);
                }
            }
            catch (Exception e)
            {
                return (false, "sparks error: " + e.Message);
            }
        }
    }
}
