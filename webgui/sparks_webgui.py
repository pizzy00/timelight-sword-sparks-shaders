#!/usr/bin/env python3
"""TimeLight Real Sword Sparks 1.1.0: Live WebGUI control server.
Serves the interactive shader preview & control deck on 0.0.0.0:9201 and syncs
live JSON config/triggers/telemetry through /tmp/meitou-ctl so it works seamlessly
with MeitouClient running inside bwrap --unshare-net.
"""
import argparse
import copy
import json
import os
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlparse

def _detect_paths(mod_dir_arg: str = None):
    ctl_dir = Path("/tmp/meitou-ctl")
    script_parent = Path(__file__).resolve().parent.parent
    mod_dir = Path(mod_dir_arg) if mod_dir_arg else script_parent
    use_ctl = ctl_dir.exists() and not mod_dir_arg

    live_cfg = Path(os.environ.get(
        "SPARKS_LIVE_CONFIG",
        str(ctl_dir / "timelight_sparks.json") if use_ctl else str(mod_dir / "timelight-sparks.json")
    ))
    live_status = Path(os.environ.get(
        "SPARKS_LIVE_STATUS",
        str(ctl_dir / "timelight_sparks_status.json") if use_ctl else str(mod_dir / "timelight_sparks_status.json")
    ))
    live_cmd = Path(os.environ.get(
        "SPARKS_LIVE_CMD",
        str(ctl_dir / "timelight_sparks_cmd.json") if use_ctl else str(mod_dir / "timelight_sparks_cmd.json")
    ))
    persist_paths = [mod_dir / "timelight-sparks.json"]
    extra = os.environ.get("SPARKS_PERSIST_PATHS", "")
    if extra:
        for p in extra.split(os.pathsep):
            if p.strip():
                persist_paths.append(Path(p.strip()))
    return live_cfg, live_status, live_cmd, persist_paths


LIVE_CONFIG_PATH, LIVE_STATUS_PATH, LIVE_CMD_PATH, MOD_CONFIG_PATHS = _detect_paths()

# Dialed-back Natural Steel Balanced defaults: realistic white-hot -> gold -> orange -> ember steel sparks
BASE_DEFAULTS = {
    "On": True,
    "Preset": "combat_balanced",
    "ReplaceVanillaSparks": True,
    "GlobalScale": 1.0,
    "FlashIntensity": 6.2,
    "FlashSize": 2.8,
    "FlashDurationMs": 52.0,
    "StarRays": 4.0,
    "StarSharpness": 1.75,
    "AnamorphicStreak": 0.28,
    "ShockRingStrength": 0.06,
    "ChromaticFringe": 0.10,
    "CoronaFilaments": 0.30,
    "SparkCount": 28,
    "SparkHdrGain": 6.8,
    "StreakLength": 0.88,
    "StreakThickness": 0.085,
    "MinPixelWidth": 1.10,
    "SparkSpeed": 76.0,
    "Gravity": 165.0,
    "AirDrag": 3.1,
    "Turbulence": 15.0,
    "LifetimeMs": 255.0,
    "Scintillation": 0.60,
    "CarbonForkChance": 0.30,
    "GroundBounce": True,
    "BounceElasticity": 0.44,
    "EmberRatio": 0.20,
    "FlashCoreHex": "#FFFDF5",
    "FlashHaloHex": "#FFD17A",
    "StreakHeadHex": "#FFF8DF",
    "StreakMidHex": "#FFBE42",
    "StreakTailHex": "#FF6E14",
    "EmberHex": "#E03208",
    "DynamicLightOn": True,
    "LightBrightness": 1.9,
    "LightRadius": 48.0,
    "LightDecayMs": 68.0,
    "LightColorHex": "#FFDCA0",
    "TriggerOnBlock": True,
    "TriggerOnArmorHit": True,
    "TriggerOnRobotHit": True,
    "NoAnimalSparks": True,
    "ArmorMinAbsorb": 28.0,
    "HeavyScale": 1.20,
    "NightBoost": 1.10,
    "ClashCooldownMs": 85.0,
    "MaxActiveFlashes": 4,
}


def make_preset(name: str) -> dict:
    key = (name or "combat_balanced").strip().lower()
    if key == "subtle_realistic":
        key = "tactical_crisp"
    d = copy.deepcopy(BASE_DEFAULTS)
    d["Preset"] = key
    if key == "combat_balanced":
        pass
    elif key == "tactical_crisp":
        d.update({
            "FlashIntensity": 4.2,
            "FlashSize": 2.1,
            "FlashDurationMs": 42.0,
            "StarRays": 4.0,
            "StarSharpness": 1.95,
            "AnamorphicStreak": 0.14,
            "ShockRingStrength": 0.0,
            "ChromaticFringe": 0.05,
            "CoronaFilaments": 0.20,
            "SparkCount": 18,
            "SparkHdrGain": 5.2,
            "StreakLength": 0.76,
            "StreakThickness": 0.075,
            "MinPixelWidth": 1.00,
            "SparkSpeed": 68.0,
            "Gravity": 175.0,
            "LifetimeMs": 215.0,
            "CarbonForkChance": 0.22,
            "EmberRatio": 0.16,
            "FlashCoreHex": "#FFFDF5",
            "FlashHaloHex": "#FFCF78",
            "StreakHeadHex": "#FFF8DF",
            "StreakMidHex": "#FFB83D",
            "StreakTailHex": "#FF6810",
            "EmberHex": "#D92E06",
            "LightBrightness": 1.2,
            "LightRadius": 38.0,
            "LightDecayMs": 55.0,
            "LightColorHex": "#FFDCA0",
            "ArmorMinAbsorb": 34.0,
            "ClashCooldownMs": 110.0,
            "MaxActiveFlashes": 3,
        })
    elif key == "electric_katana":
        d.update({
            "FlashIntensity": 12.5,
            "FlashSize": 4.8,
            "FlashDurationMs": 76.0,
            "StarRays": 6.0,
            "StarSharpness": 1.50,
            "AnamorphicStreak": 0.85,
            "ShockRingStrength": 0.35,
            "ChromaticFringe": 0.30,
            "CoronaFilaments": 0.58,
            "SparkCount": 54,
            "SparkHdrGain": 10.0,
            "StreakLength": 1.12,
            "StreakThickness": 0.11,
            "SparkSpeed": 86.0,
            "LifetimeMs": 340.0,
            "CarbonForkChance": 0.30,
            "EmberRatio": 0.20,
            "FlashCoreHex": "#F4FBFF",
            "FlashHaloHex": "#3A98FF",
            "StreakHeadHex": "#EDF7FF",
            "StreakMidHex": "#74C2FF",
            "StreakTailHex": "#FFB44C",
            "EmberHex": "#FF5A18",
            "LightBrightness": 3.8,
            "LightRadius": 74.0,
            "LightDecayMs": 92.0,
            "LightColorHex": "#8AC8FF",
            "ArmorMinAbsorb": 18.0,
            "ClashCooldownMs": 65.0,
            "MaxActiveFlashes": 6,
        })
    elif key == "arc_plasma_blue":
        d.update({
            "FlashIntensity": 24.0,
            "FlashSize": 8.0,
            "FlashDurationMs": 110.0,
            "StarRays": 8.0,
            "StarSharpness": 1.65,
            "AnamorphicStreak": 1.65,
            "ShockRingStrength": 0.95,
            "ChromaticFringe": 0.55,
            "CoronaFilaments": 0.95,
            "SparkCount": 105,
            "SparkHdrGain": 16.0,
            "StreakLength": 1.45,
            "StreakThickness": 0.13,
            "SparkSpeed": 108.0,
            "LifetimeMs": 420.0,
            "CarbonForkChance": 0.44,
            "EmberRatio": 0.18,
            "FlashCoreHex": "#FFFFFF",
            "FlashHaloHex": "#1A75FF",
            "StreakHeadHex": "#F2FAFF",
            "StreakMidHex": "#38A8FF",
            "StreakTailHex": "#5A7CFF",
            "EmberHex": "#74D4FF",
            "LightBrightness": 8.5,
            "LightRadius": 125.0,
            "LightColorHex": "#58B2FF",
            "ClashCooldownMs": 40.0,
            "MaxActiveFlashes": 12,
        })
    elif key == "forged_steel":
        d.update({
            "FlashIntensity": 9.5,
            "FlashSize": 3.8,
            "FlashDurationMs": 64.0,
            "StarRays": 6.0,
            "StarSharpness": 1.50,
            "AnamorphicStreak": 0.45,
            "ShockRingStrength": 0.12,
            "ChromaticFringe": 0.14,
            "CoronaFilaments": 0.42,
            "SparkCount": 52,
            "SparkHdrGain": 9.0,
            "StreakLength": 1.08,
            "StreakThickness": 0.095,
            "SparkSpeed": 88.0,
            "Gravity": 165.0,
            "LifetimeMs": 330.0,
            "CarbonForkChance": 0.48,
            "EmberRatio": 0.26,
            "FlashCoreHex": "#FFFDF6",
            "FlashHaloHex": "#FFC96E",
            "StreakHeadHex": "#FFFBE6",
            "StreakMidHex": "#FFC44A",
            "StreakTailHex": "#FF6D14",
            "EmberHex": "#E63508",
            "LightBrightness": 3.0,
            "LightRadius": 64.0,
            "LightDecayMs": 82.0,
            "LightColorHex": "#FFE0A8",
            "ArmorMinAbsorb": 20.0,
            "ClashCooldownMs": 65.0,
            "MaxActiveFlashes": 6,
        })
    elif key == "meitou_overdrive":
        d.update({
            "FlashIntensity": 34.0,
            "FlashSize": 10.5,
            "FlashDurationMs": 135.0,
            "StarRays": 10.0,
            "StarSharpness": 1.50,
            "AnamorphicStreak": 2.20,
            "ShockRingStrength": 1.30,
            "ChromaticFringe": 0.70,
            "CoronaFilaments": 1.15,
            "SparkCount": 160,
            "SparkHdrGain": 20.0,
            "StreakLength": 1.65,
            "StreakThickness": 0.15,
            "SparkSpeed": 122.0,
            "LifetimeMs": 540.0,
            "CarbonForkChance": 0.52,
            "EmberRatio": 0.26,
            "FlashCoreHex": "#FFFFFF",
            "FlashHaloHex": "#2EA2FF",
            "StreakHeadHex": "#F5FCFF",
            "StreakMidHex": "#62C2FF",
            "StreakTailHex": "#FFA83C",
            "EmberHex": "#FF4E14",
            "LightBrightness": 11.5,
            "LightRadius": 155.0,
            "LightDecayMs": 150.0,
            "LightColorHex": "#80CCFF",
            "ClashCooldownMs": 20.0,
            "MaxActiveFlashes": 16,
        })
    elif key == "vanilla_compare":
        d["On"] = False
        d["ReplaceVanillaSparks"] = False
    else:
        d["Preset"] = "combat_balanced"
    return d


PRESETS = {
    name: make_preset(name)
    for name in (
        "combat_balanced",
        "tactical_crisp",
        "electric_katana",
        "forged_steel",
        "arc_plasma_blue",
        "meitou_overdrive",
        "vanilla_compare",
    )
}


def atomic_write_json(path: Path, data: dict) -> bool:
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
        tmp = path.with_suffix(path.suffix + ".tmp")
        tmp.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
        os.replace(tmp, path)
        return True
    except Exception:
        return False


def sanitize_config(raw: dict) -> dict:
    out = copy.deepcopy(BASE_DEFAULTS)
    for k, default_val in BASE_DEFAULTS.items():
        if k not in raw:
            continue
        v = raw[k]
        if isinstance(default_val, bool):
            out[k] = bool(v)
        elif isinstance(default_val, int):
            try:
                out[k] = int(round(float(v)))
            except Exception:
                pass
        elif isinstance(default_val, float):
            try:
                out[k] = float(v)
            except Exception:
                pass
        elif isinstance(default_val, str):
            out[k] = str(v)

    bounds = {
        "GlobalScale": (0.2, 2.0),
        "FlashIntensity": (0.0, 60.0),
        "FlashSize": (0.5, 35.0),
        "FlashDurationMs": (20.0, 500.0),
        "StarRays": (0.0, 16.0),
        "StarSharpness": (0.25, 4.0),
        "AnamorphicStreak": (0.0, 4.0),
        "ShockRingStrength": (0.0, 2.5),
        "ChromaticFringe": (0.0, 2.0),
        "CoronaFilaments": (0.0, 2.0),
        "SparkCount": (0, 260),
        "SparkHdrGain": (0.5, 45.0),
        "StreakLength": (0.2, 4.0),
        "StreakThickness": (0.03, 1.2),
        "MinPixelWidth": (0.5, 4.0),
        "SparkSpeed": (10.0, 280.0),
        "Gravity": (0.0, 400.0),
        "AirDrag": (0.0, 10.0),
        "Turbulence": (0.0, 120.0),
        "LifetimeMs": (80.0, 2000.0),
        "Scintillation": (0.0, 1.5),
        "CarbonForkChance": (0.0, 0.9),
        "BounceElasticity": (0.05, 0.9),
        "EmberRatio": (0.0, 0.8),
        "LightBrightness": (0.0, 25.0),
        "LightRadius": (15.0, 350.0),
        "LightDecayMs": (30.0, 600.0),
        "ArmorMinAbsorb": (1.0, 100.0),
        "HeavyScale": (0.5, 3.0),
        "NightBoost": (0.5, 2.5),
        "ClashCooldownMs": (0.0, 400.0),
        "MaxActiveFlashes": (1, 32),
    }
    for k, (lo, hi) in bounds.items():
        if isinstance(lo, int):
            out[k] = max(lo, min(hi, int(out[k])))
        else:
            out[k] = max(lo, min(hi, float(out[k])))
    return out


def read_live_config() -> dict:
    for p in [LIVE_CONFIG_PATH] + MOD_CONFIG_PATHS:
        try:
            if p.exists():
                raw = json.loads(p.read_text(encoding="utf-8-sig"))
                return sanitize_config(raw)
        except Exception:
            pass
    return make_preset("combat_balanced")


def write_live_config(cfg: dict, persist: bool = False) -> dict:
    clean = sanitize_config(cfg)
    atomic_write_json(LIVE_CONFIG_PATH, clean)
    if persist:
        for p in MOD_CONFIG_PATHS:
            if p.parent.exists():
                atomic_write_json(p, clean)
    return clean


def read_live_status() -> dict:
    now = time.time()
    status = {
        "connected": False,
        "staleSeconds": None,
        "modInstalled": MOD_CONFIG_PATHS[0].parent.exists(),
        "liveConfigPath": str(LIVE_CONFIG_PATH),
    }
    try:
        if LIVE_STATUS_PATH.exists():
            mtime = LIVE_STATUS_PATH.stat().st_mtime
            age = max(0.0, now - mtime)
            data = json.loads(LIVE_STATUS_PATH.read_text(encoding="utf-8-sig"))
            status.update(data)
            status["staleSeconds"] = round(age, 2)
            status["connected"] = age < 3.5
    except Exception as exc:
        status["readError"] = str(exc)
    return status


class SparksHandler(BaseHTTPRequestHandler):
    html_path: Path = Path(__file__).parent / "index.html"

    def log_message(self, fmt, *args):
        pass

    def _send_json(self, code: int, payload: dict):
        body = json.dumps(payload).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def _send_html(self, path: Path):
        if not path.exists():
            self.send_error(404, "index.html missing")
            return
        body = path.read_bytes()
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def _read_body_json(self) -> dict:
        length = int(self.headers.get("Content-Length", "0") or "0")
        if length <= 0 or length > 262144:
            return {}
        raw = self.rfile.read(length)
        return json.loads(raw.decode("utf-8"))

    def do_GET(self):
        parsed = urlparse(self.path)
        if parsed.path in ("/", "/index.html"):
            return self._send_html(self.html_path)
        if parsed.path == "/api/config":
            return self._send_json(200, {
                "ok": True,
                "config": read_live_config(),
                "presets": PRESETS,
            })
        if parsed.path == "/api/status":
            return self._send_json(200, {
                "ok": True,
                "status": read_live_status(),
            })
        self.send_error(404, "Not found")

    def do_POST(self):
        parsed = urlparse(self.path)
        try:
            body = self._read_body_json()
        except Exception as exc:
            return self._send_json(400, {"ok": False, "error": f"bad json: {exc}"})

        if parsed.path == "/api/config":
            cfg_in = body.get("config", body)
            persist = bool(body.get("persist", False))
            saved = write_live_config(cfg_in, persist=persist)
            return self._send_json(200, {"ok": True, "config": saved, "persisted": persist})

        if parsed.path == "/api/preset":
            name = str(body.get("preset", "combat_balanced"))
            persist = bool(body.get("persist", False))
            preset = make_preset(name)
            saved = write_live_config(preset, persist=persist)
            return self._send_json(200, {"ok": True, "config": saved, "preset": saved["Preset"]})

        if parsed.path == "/api/trigger":
            action = str(body.get("action", "test")).strip().lower()
            if action not in ("test", "duel", "robot", "clear", "save"):
                return self._send_json(400, {"ok": False, "error": "unknown action"})
            ok = atomic_write_json(LIVE_CMD_PATH, {"action": action, "ts": time.time()})
            if action == "save":
                write_live_config(read_live_config(), persist=True)
            return self._send_json(200, {"ok": ok, "action": action})

        self.send_error(404, "Not found")


def main():
    global LIVE_CONFIG_PATH, LIVE_STATUS_PATH, LIVE_CMD_PATH, MOD_CONFIG_PATHS
    ap = argparse.ArgumentParser(description="TimeLight Sword Sparks Shaders WebGUI")
    ap.add_argument("--host", default="127.0.0.1", help="Bind address (use 0.0.0.0 for LAN access)")
    ap.add_argument("--port", type=int, default=int(os.environ.get("SPARKS_WEBGUI_PORT", "9201")))
    ap.add_argument("--mod-dir", default=None, help="Path to TimeLightSwordSparksShaders mod folder")
    args = ap.parse_args()

    if args.mod_dir:
        LIVE_CONFIG_PATH, LIVE_STATUS_PATH, LIVE_CMD_PATH, MOD_CONFIG_PATHS = _detect_paths(args.mod_dir)

    if LIVE_CONFIG_PATH.parent.exists() and not LIVE_CONFIG_PATH.exists():
        write_live_config(make_preset("combat_balanced"), persist=False)

    server = ThreadingHTTPServer((args.host, args.port), SparksHandler)
    print(f"TimeLight Sword Sparks Shaders WebGUI listening on http://{args.host}:{args.port}/", flush=True)
    print(f"Live config: {LIVE_CONFIG_PATH}", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()


if __name__ == "__main__":
    main()
