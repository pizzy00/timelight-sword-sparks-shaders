// TimeLight Real Sword Sparks: analytical infinite-resolution HDR Vulkan GLSL shaders.
// Renders directly into MeitouClient's RGBA16F HDR scene color buffer (with reversed-Z depth test)
// BEFORE multi-mip HDR Bloom and filmic tonemapping for true blazing sword-clash flashes.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
namespace TimeLightSparks
{
    internal static class SparkShaders
    {
        public const string Vertex = """
            #version 330 core
            layout(location = 0) in vec2 aCorner;     // quad corner in [-0.5, 0.5] (triangle strip)
            layout(location = 1) in vec4 aPosKind;    // xyz camera-relative pos, w kind (0=streak, 1=flash, 2=ember)
            layout(location = 2) in vec4 aAxisSize;   // streak: xyz vel/dir, w width | flash: xyz tangent, w radius | ember: xyz spin, w size
            layout(location = 3) in vec4 aColorHdr;   // rgb linear HDR color, a remaining life [0..1]
            layout(location = 4) in vec4 aParams;     // streak: (temp, seed, taper, halo) | flash: (rays, spin, ringProg, anamorphic) | ember: (temp, seed, star, boost)

            uniform mat4 uViewProjection;
            uniform vec3 uCameraRight;
            uniform vec3 uCameraUp;
            uniform vec4 uScreen;       // x=projScale (pixelsPerUnit), y=minPixelWidth, z=timeSec, w=anamorphicGlobal
            uniform vec4 uTuning;       // x=starSharpness, y=shockRingStrength, z=chromaticFringe, w=coronaFilaments

            out vec2 vUv;               // [-1, 1] x [-1, 1]
            out vec4 vColorHdr;
            out vec4 vParams;
            out vec4 vMeta;             // x=kind, y=aspectRatio, z=energyScale, w=headOnFactor

            void main()
            {
                vec3 pos = aPosKind.xyz;
                float kind = aPosKind.w;
                float projScale = max(uScreen.x, 120.0);
                float minPx = max(uScreen.y, 0.75);

                // Compute view depth (clip w) at center for sub-pixel anti-aliasing floor
                vec4 centerClip = uViewProjection * vec4(pos, 1.0);
                float clipW = max(abs(centerClip.w), 0.35);
                float worldPerPx = clipW / projScale;

                vec3 right = uCameraRight;
                vec3 up = uCameraUp;
                vec2 q = aCorner * 2.0; // [-1, 1]
                float energyScale = 1.0;
                float aspect = 1.0;
                float headOn = 0.0;

                if (kind < 0.5)
                {
                    // Kind 0: Velocity-stretched 3D ballistic steel spark streak
                    vec3 vel = aAxisSize.xyz;
                    float len = length(vel);
                    float rawWidth = max(aAxisSize.w, 0.02);
                    float clampedWidth = max(rawWidth, minPx * worldPerPx);
                    // Conserve pixel energy when clamping sub-pixel sparks so distant sparks twinkle cleanly without bloating
                    energyScale = clamp(rawWidth / clampedWidth, 0.28, 1.0);

                    vec3 toEye = -pos;
                    float distEye = length(toEye);
                    vec3 viewDir = distEye > 1e-4 ? (toEye / distEye) : vec3(0.0, 0.0, 1.0);

                    if (len > 1e-3)
                    {
                        vec3 dir = vel / len;
                        vec3 side = cross(dir, viewDir);
                        float sideLen = length(side);
                        // Smoothly blend to round pinpoint if flying directly at/away from camera
                        headOn = 1.0 - smoothstep(0.06, 0.28, sideLen);
                        if (sideLen > 1e-4)
                        {
                            right = side / sideLen;
                            up = normalize(cross(viewDir, right));
                        }
                        float projLen = len * max(sideLen, 0.15);
                        float halfLen = max(projLen * 0.5, clampedWidth * 1.45);
                        float halfW = clampedWidth * 1.95; // padded for smooth radial plasma sheath
                        // Head-lead bias: spark position is near the blazing leading tip, tail trails behind
                        vec3 worldPos = pos + right * (q.x * halfW) + up * ((q.y - 0.55) * halfLen);
                        gl_Position = uViewProjection * vec4(worldPos, 1.0);
                        aspect = halfLen / max(halfW, 1e-4);
                    }
                    else
                    {
                        headOn = 1.0;
                        float r = clampedWidth * 1.8;
                        vec3 worldPos = pos + right * (q.x * r) + up * (q.y * r);
                        gl_Position = uViewProjection * vec4(worldPos, 1.0);
                    }
                }
                else if (kind < 1.5)
                {
                    // Kind 1: Blinding electric blue-white arc clash flash + blade-aligned anamorphic flare + diffraction starburst
                    float radius = max(aAxisSize.w, 0.4);
                    // Project blade clash tangent onto camera plane to align the anamorphic lens streak
                    vec3 tang = aAxisSize.xyz;
                    float tx = dot(tang, uCameraRight);
                    float ty = dot(tang, uCameraUp);
                    vec2 t2 = vec2(tx, ty);
                    float tLen = length(t2);
                    if (tLen > 0.08)
                    {
                        t2 /= tLen;
                        // Blend slightly toward horizontal cinema anamorphic feel (65% blade tangent, 35% horizontal)
                        t2 = normalize(mix(vec2(1.0, 0.0), t2, 0.65));
                        right = uCameraRight * t2.x + uCameraUp * t2.y;
                        up = -uCameraRight * t2.y + uCameraUp * t2.x;
                    }
                    float anam = clamp(aParams.w * uScreen.w, 0.0, 5.0);
                    float halfX = radius * (1.0 + anam * 0.85);
                    float halfY = radius;
                    aspect = halfX / max(halfY, 1e-4);

                    // Nudge clash flash slightly toward viewer (world units) so sword geometry doesn't slice the glare core in half
                    vec3 toEye = -pos;
                    float dEye = max(length(toEye), 1e-3);
                    vec3 biasPos = pos + (toEye / dEye) * min(radius * 0.35, dEye * 0.15);

                    vec3 worldPos = biasPos + right * (q.x * halfX) + up * (q.y * halfY);
                    gl_Position = uViewProjection * vec4(worldPos, 1.0);
                }
                else
                {
                    // Kind 2: Sizzling carbon micro-fork star / glowing metal ember
                    float rawR = max(aAxisSize.w, 0.04);
                    float r = max(rawR, minPx * 1.15 * worldPerPx);
                    energyScale = clamp(rawR / r, 0.35, 1.0);
                    vec3 worldPos = pos + right * (q.x * r * 2.2) + up * (q.y * r * 2.2);
                    gl_Position = uViewProjection * vec4(worldPos, 1.0);
                }

                vUv = q;
                vColorHdr = aColorHdr;
                vParams = aParams;
                vMeta = vec4(kind, aspect, energyScale, headOn);
            }
            """;

        public const string Fragment = """
            #version 330 core
            in vec2 vUv;
            in vec4 vColorHdr;
            in vec4 vParams;
            in vec4 vMeta;

            uniform vec4 uScreen;       // x=projScale, y=minPixelWidth, z=timeSec, w=anamorphicGlobal
            uniform vec4 uTuning;       // x=starSharpness, y=shockRingStrength, z=chromaticFringe, w=coronaFilaments
            uniform vec4 uFlashCore;    // rgb linear core color, w=scintillationStrength
            uniform vec4 uFlashHalo;    // rgb linear electric-blue halo color, w=unused
            uniform vec4 uStreakHead;   // rgb linear hot tip color
            uniform vec4 uStreakMid;    // rgb linear mid electric/gold color
            uniform vec4 uStreakTail;   // rgb linear cooling tail color
            uniform vec4 uEmberCol;     // rgb linear ember color

            out vec4 fragColour;

            float hash11(float p)
            {
                p = fract(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return fract(p);
            }

            // Smooth 1D angular plasma noise for high-detail clash corona filaments
            float angularPlasma(float ang, float seed)
            {
                float a1 = sin(ang * 11.0 + seed * 6.2831) * 0.5 + 0.5;
                float a2 = sin(ang * 23.0 - seed * 13.7) * 0.5 + 0.5;
                float a3 = sin(ang * 41.0 + seed * 29.1) * 0.5 + 0.5;
                return pow(a1 * 0.45 + a2 * 0.35 + a3 * 0.20, 2.2);
            }

            void main()
            {
                float kind = vMeta.x;
                float aspect = vMeta.y;
                float energyScale = vMeta.z;
                float headOn = vMeta.w;
                float life = clamp(vColorHdr.a, 0.0, 1.0);
                float t = uScreen.z;

                if (life <= 0.001) discard;

                vec3 outRgb = vec3(0.0);

                if (kind < 0.5)
                {
                    // ==============================================================
                    // KIND 0: RAZOR-SHARP BALLISTIC STEEL SPARK STREAK
                    // ==============================================================
                    float temp = clamp(vParams.x, 0.0, 1.0);
                    float seed = vParams.y;
                    float taper = clamp(vParams.z, 0.2, 2.0);
                    float haloMul = vParams.w;

                    // Analytical tapered-capsule tubular-boundary SDF along spine A=(0, -0.92) -> B=(0, +0.74)
                    // Closest-point metric projection onto the spine segment gives an isotropic circular hot tip
                    // and smooth razor taper with zero end-cap pinching.
                    float tailY = -0.92;
                    float headY = 0.74;
                    float along = clamp((vUv.y - tailY) / (headY - tailY), 0.0, 1.0); // 0 at tail, 1 at hot tip
                    float yClosest = mix(tailY, headY, along);
                    float pastHead = max(0.0, (vUv.y - headY) / max(1.0 - headY, 0.05));

                    // Tapered tubular radius along spine: razor tail -> molten circular pinhead
                    float rTube = mix(0.055, 0.28, pow(along, 0.65 * taper));
                    float distToSpine = length(vec2(vUv.x, vUv.y - yClosest));
                    float uTube = distToSpine / max(rTube, 0.04);
                    float sdNorm = (distToSpine - rTube) / max(rTube, 0.04); // <= 0 inside molten core tube
                    float d2 = uTube * uTube * 0.24;

                    // Blend with isotropic hot pinpoint if spark is moving straight toward/away from camera
                    float rDot2 = dot(vUv, vUv) * 2.4;
                    float effD2 = mix(d2, rDot2, headOn);

                    // Ultra-crisp blinding inner filament (tubular core) + soft glowing plasma sheath
                    float tubeCoreBoost = mix(1.0 + 0.18 * (1.0 - smoothstep(-0.35, 0.55, sdNorm)), 1.0, headOn);
                    float innerFilament = exp(-effD2 * 18.0) * tubeCoreBoost;
                    float midGlow = exp(-effD2 * 4.2) * 0.52;
                    float outerHalo = exp(-effD2 * 1.45) * 0.16 * haloMul;

                    // Clean window to zero before quad borders so zero blocky box edges ever appear
                    float edgeWindow = smoothstep(1.0, 0.68, abs(vUv.x)) * smoothstep(1.0, 0.78, abs(vUv.y));
                    // Tail intensity ramp: blazing hot front head, smoothly cooling trail
                    float tailFade = mix(pow(along, 1.30) * (1.0 - smoothstep(0.75, 1.0, pastHead)), 1.0, headOn);

                    // High-frequency steel oxidation crackle / scintillation
                    float scintAmt = clamp(uFlashCore.w, 0.0, 1.5);
                    float flick = 1.0 + scintAmt * 0.32 * sin(t * (72.0 + seed * 58.0) + seed * 43.0) * cos(t * 29.0 + seed * 19.0);
                    flick = max(flick, 0.35);

                    // Temperature color gradient along both spark lifetime AND along the individual motion streak
                    float localTemp = clamp(temp * 0.68 + along * 0.42 + innerFilament * 0.28, 0.0, 1.0);
                    vec3 gradCol;
                    if (localTemp > 0.62)
                        gradCol = mix(uStreakMid.rgb, uStreakHead.rgb, (localTemp - 0.62) / 0.38);
                    else if (localTemp > 0.25)
                        gradCol = mix(uStreakTail.rgb, uStreakMid.rgb, (localTemp - 0.25) / 0.37);
                    else
                        gradCol = mix(uEmberCol.rgb, uStreakTail.rgb, localTemp / 0.25);

                    // Modulate with instance tint (allows electric blue robot sparks or gold crit sparks)
                    vec3 sparkTint = gradCol * vColorHdr.rgb;
                    // Pure blinding white-hot filament center
                    vec3 coreWhite = mix(sparkTint, vec3(1.0, 0.99, 1.0) * max(vColorHdr.r, max(vColorHdr.g, vColorHdr.b)), 0.72);

                    float shape = (innerFilament * 1.65 + midGlow + outerHalo) * tailFade * edgeWindow * flick;
                    outRgb = mix(sparkTint, coreWhite, clamp(innerFilament * 0.85, 0.0, 1.0)) * shape * energyScale;
                }
                else if (kind < 1.5)
                {
                    // ==============================================================
                    // KIND 1: BLINDING ELECTRIC BLUE-WHITE SWORD CLASH FLASH
                    // ==============================================================
                    float rays = vParams.x;
                    float spin = vParams.y;
                    float ringProg = clamp(vParams.z, 0.0, 1.0);
                    float anamLocal = vParams.w * uScreen.w;
                    float starSharp = max(uTuning.x, 0.3);
                    float shockAmt = uTuning.y;
                    float chromaAmt = uTuning.z;
                    float filAmt = uTuning.w;

                    // Undo quad X aspect stretch so radial glare is circular while anamorphic streak spans wide X
                    vec2 q = vec2(vUv.x * aspect, vUv.y);
                    float r = length(q);
                    float ang = (dot(q, q) > 1e-8) ? atan(q.y, q.x) : 0.0;

                    // Smooth radial window inside circular radius=1 (and wide window for anamorphic X)
                    float radialMask = smoothstep(1.0, 0.22, r);
                    float boxMask = smoothstep(1.0, 0.72, abs(vUv.x)) * smoothstep(1.0, 0.65, abs(vUv.y));

                    // 1. Lorentzian optical core peak: razor-hot blinding white center + silky wide glare
                    float corePeak = (0.022 / (r * r * 115.0 + 0.016)) * radialMask;
                    float hotInner = exp(-r * 9.5) * 1.85;

                    // 2. Electric sapphire-cyan ionized halo with subtle optical chromatic fringe
                    float haloMain = (0.045 / (r * r * 14.0 + 0.045)) * smoothstep(1.0, 0.08, r);
                    float rRed = length(q * (1.0 + 0.055 * chromaAmt));
                    float rBlue = length(q * (1.0 - 0.065 * chromaAmt));
                    vec3 haloRgb = vec3(
                        uFlashHalo.r * exp(-rRed * 3.8),
                        uFlashHalo.g * exp(-r * 3.4),
                        uFlashHalo.b * exp(-rBlue * 2.85)
                    ) * (0.85 + 0.95 * haloMain);

                    // 3. Organic multi-point diffraction starburst spikes (primary + alternating secondary needles)
                    float starVal = 0.0;
                    if (rays > 0.5)
                    {
                        float a = ang + spin;
                        float primarySpikes = pow(abs(cos(a * rays * 0.5)), 16.0 * starSharp);
                        float subSpikes = pow(abs(cos((a + 3.14159 / max(rays, 2.0)) * rays * 0.5)), 24.0 * starSharp) * 0.52;
                        float spikeProfile = (primarySpikes + subSpikes) * exp(-r * 3.1) * radialMask;
                        // Pin-sharp needle highlight down the center of each spike
                        float spikeNeedle = pow(abs(cos(a * rays * 0.5)), 48.0 * starSharp) * exp(-r * 2.2) * radialMask;
                        starVal = spikeProfile * 0.95 + spikeNeedle * 1.15;
                    }

                    // 4. Blade-aligned anamorphic cinema lens streak (blinding white center -> electric blue tips)
                    float anamVal = 0.0;
                    if (anamLocal > 0.02)
                    {
                        float ax = abs(vUv.x);
                        float ay = abs(vUv.y);
                        float thinBand = exp(-ay * (34.0 + 10.0 * starSharp)) * exp(-ax * (3.2 / max(0.55, anamLocal * 0.65)));
                        float wideBand = exp(-ay * 11.0) * exp(-ax * 4.2) * 0.32;
                        anamVal = (thinBand + wideBand) * boxMask * min(anamLocal, 2.5);
                    }

                    // 5. High-frequency angular plasma corona filaments
                    float filaments = 0.0;
                    if (filAmt > 0.01)
                    {
                        float pNoise = angularPlasma(ang + spin * 0.5, spin * 3.7);
                        filaments = pNoise * exp(-r * 4.4) * smoothstep(0.02, 0.14, r) * radialMask * filAmt * 0.85;
                    }

                    // 6. Fast-expanding ionized plasma shock-ring
                    float ringVal = 0.0;
                    if (shockAmt > 0.01 && ringProg > 0.01 && ringProg < 0.98)
                    {
                        float ringR = mix(0.08, 0.84, pow(ringProg, 0.68));
                        float ringThick = mix(0.055, 0.018, ringProg);
                        float dRing = abs(r - ringR);
                        float ringFade = (1.0 - ringProg) * (1.0 - ringProg);
                        ringVal = exp(-(dRing * dRing) / max(ringThick * ringThick, 1e-5)) * ringFade * shockAmt * radialMask * 0.72;
                    }

                    // Crisp nonlinear flash envelope: explosive blinding onset, silky cool-down into electric blue
                    float coreEnv = pow(life, 1.55);
                    float haloEnv = pow(life, 0.85);

                    vec3 coreCol = uFlashCore.rgb;
                    vec3 electricCol = mix(uFlashHalo.rgb, coreCol, 0.35);

                    vec3 flash = coreCol * (corePeak * 1.45 + hotInner) * coreEnv
                               + haloRgb * 1.15 * haloEnv
                               + mix(uFlashHalo.rgb, coreCol, 0.62) * starVal * coreEnv
                               + mix(uFlashHalo.rgb, coreCol, exp(-abs(vUv.x) * 3.5)) * anamVal * coreEnv
                               + electricCol * (filaments + ringVal) * haloEnv;

                    // Scale by per-instance HDR intensity (vColorHdr.rgb holds intensity * tint)
                    outRgb = flash * vColorHdr.rgb;
                }
                else
                {
                    // ==============================================================
                    // KIND 2: CARBON-STEEL OXIDATION FORK STAR / SIZZLING EMBER
                    // ==============================================================
                    float temp = clamp(vParams.x, 0.0, 1.0);
                    float seed = vParams.y;
                    float starAmt = vParams.z;
                    float boost = vParams.w;

                    float r = length(vUv);
                    if (r >= 1.0) discard;
                    float mask = smoothstep(1.0, 0.35, r);

                    float core = exp(-r * r * 14.0);
                    float glow = exp(-r * r * 3.2) * 0.45;
                    float star = 0.0;
                    if (starAmt > 0.05)
                    {
                        float ang = (dot(vUv, vUv) > 1e-8) ? atan(vUv.y, vUv.x) + seed * 6.28 : 0.0;
                        star = pow(abs(cos(ang * 2.0)), 14.0) * exp(-r * 3.8) * starAmt;
                    }

                    float sizzle = 0.68 + 0.32 * sin(t * (55.0 + seed * 42.0) + seed * 31.0);
                    vec3 col = mix(uEmberCol.rgb, mix(uStreakTail.rgb, uStreakHead.rgb, temp), clamp(temp + core * 0.4, 0.0, 1.0));
                    outRgb = col * vColorHdr.rgb * (core * 1.4 + glow + star) * mask * sizzle * life * boost * energyScale;
                }

                // Discard near-zero fragments to save HDR fill-rate
                float luma = max(outRgb.r, max(outRgb.g, outRgb.b));
                if (luma <= 0.002) discard;

                // Additive HDR output (alpha = 0 so dst alpha stays untouched)
                fragColour = vec4(clamp(outRgb, 0.0, 96.0), 0.0);
            }
            """;
    }
}
