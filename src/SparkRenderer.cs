// TimeLight Real Sword Sparks: zero-allocation Vulkan HDR instanced renderer.
// Draws velocity-stretched sparks, electric blue-white clash flashes, and sizzling carbon forks
// directly into PostProcess.SceneTargets (RGBA16F HDR + reversed-Z SceneDepth) BEFORE HDR Bloom & Tonemapping.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Meitou.Game.Rendering.Frame;
using Meitou.Game.Rendering.Gpu;
using Meitou.Game.Rendering.Post;

namespace TimeLightSparks
{
    internal sealed class SparkRenderer
    {
        private readonly SparkInstance[] _scratch = new SparkInstance[SparkSimulation.MaxInstances];
        private readonly GpuBufferBinding[] _bindings = new GpuBufferBinding[5];

        private IGpuContext _gpu;
        private LegacyProgram _program;
        private DeviceBuffer _quad;
        private VertexLayout _vertexLayout;

        private UniformHandle _uViewProjection;
        private UniformHandle _uCameraRight;
        private UniformHandle _uCameraUp;
        private UniformHandle _uScreen;
        private UniformHandle _uTuning;
        private UniformHandle _uFlashCore;
        private UniformHandle _uFlashHalo;
        private UniformHandle _uStreakHead;
        private UniformHandle _uStreakMid;
        private UniformHandle _uStreakTail;
        private UniformHandle _uEmberCol;

        private bool _broken;
        public string LastError { get; private set; }
        public int LastDrawnInstances { get; private set; }
        public double LastRenderMs { get; private set; }

        private static readonly BlendState AdditiveHdr = new BlendState(
            Enable: true,
            Src: BlendingFactor.One,
            Dst: BlendingFactor.One,
            AlphaSrc: BlendingFactor.Zero,
            AlphaDst: BlendingFactor.One);

        private bool EnsureInitialized(IGpuContext gpu)
        {
            if (_broken) return false;
            if (_program != null && ReferenceEquals(_gpu, gpu)) return true;

            try
            {
                _gpu = gpu;
                _program = LegacyProgram.Create(gpu, SparkShaders.Vertex, SparkShaders.Fragment, "timelight_sparks");
                _uViewProjection = _program.Uniform("uViewProjection");
                _uCameraRight = _program.Uniform("uCameraRight");
                _uCameraUp = _program.Uniform("uCameraUp");
                _uScreen = _program.Uniform("uScreen");
                _uTuning = _program.Uniform("uTuning");
                _uFlashCore = _program.Uniform("uFlashCore");
                _uFlashHalo = _program.Uniform("uFlashHalo");
                _uStreakHead = _program.Uniform("uStreakHead");
                _uStreakMid = _program.Uniform("uStreakMid");
                _uStreakTail = _program.Uniform("uStreakTail");
                _uEmberCol = _program.Uniform("uEmberCol");

                float[] quadVerts = { -0.5f, -0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f, 0.5f };
                _quad = DeviceBuffer.Create(gpu, 4uL * (ulong)quadVerts.Length, BufferUse.Vertex, "timelight_sparks_quad");
                using (IGpuUploadBatch batch = gpu.Uploads.Begin())
                {
                    batch.Write(_quad, 0uL, MemoryMarshal.AsBytes(quadVerts.AsSpan()));
                }

                var attrs = new LegacyProgram.Attribute?[5];
                attrs[0] = new LegacyProgram.Attribute(default(GpuBufferBinding), InternalFormat.Rg32F, 8u, PerInstance: false);
                for (int i = 0; i < 4; i++)
                {
                    attrs[1 + i] = new LegacyProgram.Attribute(default(GpuBufferBinding), InternalFormat.Rgba32F, 64u, PerInstance: true);
                }
                _vertexLayout = _program.VertexLayout(attrs);
                LastError = null;
                Log.Info("Vulkan HDR spark shader pipeline compiled cleanly");
                return true;
            }
            catch (Exception e)
            {
                _broken = true;
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("SparkRenderer init failed: " + LastError);
                return false;
            }
        }

        public void RenderHdr(
            PostProcess post,
            SparkSimulation sim,
            in Matrix4x4 viewProjection,
            Vector3 eye,
            Vector3 camRight,
            Vector3 camUp,
            float pixelsPerUnit,
            float timeSec)
        {
            LastDrawnInstances = 0;
            LastRenderMs = 0.0;
            if (_broken || post == null || sim == null) return;

            var cfg = SparkConfig.Current;
            if (!cfg.On) return;
            if (sim.ActiveStreaks == 0 && sim.ActiveFlashes == 0) return;

            IGpuContext ctx = ((IWorldPostChain)post).Context;
            if (ctx == null || ctx.PassOpen) return;

            PassTargets targets = post.SceneTargets;
            if (targets == null || targets.Formats.Colour == InternalFormat.None || targets.Width <= 0 || targets.Height <= 0)
                return;

            int count = sim.CollectInstances(eye, _scratch);
            if (count <= 0) return;

            if (!EnsureInitialized(ctx)) return;

            long t0 = Stopwatch.GetTimestamp();
            IGpuCommandList cmd = null;
            bool native = false;
            bool rendering = false;
            try
            {
                // Allocate per-frame GPU ring memory for instanced spark data (64 bytes/instance)
                Transient inst = ctx.Frame.WriteConstants(MemoryMarshal.AsBytes(_scratch.AsSpan(0, count)), 16uL);

                cmd = ctx.BeginNative("timelight_sparks");
                native = true;
                cmd.BeginRendering(targets.Rendering);
                rendering = true;

                AttachmentFormats fmts = targets.Formats;
                bool hasDepth = fmts.Depth != InternalFormat.None;
                DrawState state = DrawState.For(
                    in fmts,
                    ctx.DepthClamp,
                    cull: CullMode.None,
                    depthTest: hasDepth,
                    depthWrite: false,
                    compare: DepthConvention.SceneCompare,
                    blend: AdditiveHdr,
                    mask: ColorMask.All);

                state.Record(cmd, targets);
                GraphicsPipelineDesc pipe = state.Pipeline(
                    _program.Program,
                    _vertexLayout,
                    PrimitiveType.TriangleStrip,
                    targets.Formats,
                    "timelight_sparks");
                cmd.BindPipeline(ctx.Pipelines.Get(pipe));

                Vector3 flashCore = SparkConfig.HexToLinearRgb(cfg.FlashCoreHex, new Vector3(0.95f, 0.98f, 1.0f));
                Vector3 flashHalo = SparkConfig.HexToLinearRgb(cfg.FlashHaloHex, new Vector3(0.08f, 0.45f, 1.0f));
                Vector3 streakHead = SparkConfig.HexToLinearRgb(cfg.StreakHeadHex, new Vector3(0.92f, 0.97f, 1.0f));
                Vector3 streakMid = SparkConfig.HexToLinearRgb(cfg.StreakMidHex, new Vector3(0.18f, 0.62f, 1.0f));
                Vector3 streakTail = SparkConfig.HexToLinearRgb(cfg.StreakTailHex, new Vector3(1.0f, 0.56f, 0.12f));
                Vector3 emberCol = SparkConfig.HexToLinearRgb(cfg.EmberHex, new Vector3(1.0f, 0.18f, 0.03f));

                _program.Set(_uViewProjection, viewProjection);
                _program.Set(_uCameraRight, camRight);
                _program.Set(_uCameraUp, camUp);
                _program.Set(_uScreen, new Vector4(MathF.Max(pixelsPerUnit, 120f), cfg.MinPixelWidth, timeSec, MathF.Max(cfg.AnamorphicStreak, 0f)));
                _program.Set(_uTuning, new Vector4(cfg.StarSharpness, cfg.ShockRingStrength, cfg.ChromaticFringe, cfg.CoronaFilaments));
                _program.Set(_uFlashCore, new Vector4(flashCore, cfg.Scintillation));
                _program.Set(_uFlashHalo, new Vector4(flashHalo, 0f));
                _program.Set(_uStreakHead, new Vector4(streakHead, 0f));
                _program.Set(_uStreakMid, new Vector4(streakMid, 0f));
                _program.Set(_uStreakTail, new Vector4(streakTail, 0f));
                _program.Set(_uEmberCol, new Vector4(emberCol, 0f));
                _program.Flush(cmd);

                _bindings[0] = new GpuBufferBinding(_quad.Handle, 0uL, ulong.MaxValue);
                for (int i = 0; i < 4; i++)
                {
                    _bindings[1 + i] = new GpuBufferBinding(inst.Handle, inst.Offset + (ulong)(16 * i), ulong.MaxValue);
                }
                cmd.BindVertexBuffers(0u, _bindings);
                cmd.Draw(4u, (uint)count, 0u, 0u);

                LastDrawnInstances = count;
            }
            catch (Exception e)
            {
                _broken = true;
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("SparkRenderer disabled after draw error: " + LastError);
            }
            finally
            {
                if (rendering) { try { cmd.EndRendering(); } catch { } }
                if (native) { try { ctx.EndNative(cmd); } catch { } }
                LastRenderMs = (double)(Stopwatch.GetTimestamp() - t0) * 1000.0 / (double)Stopwatch.Frequency;
            }
        }
    }
}
