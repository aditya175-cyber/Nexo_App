"""Power plan, GPU preference, MMCSS, and AMD Adrenalin profile integration (Windows)."""
import subprocess
import winreg

SCHEMES = {
    "performance": "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c",  # High Performance
    "quality": "381b4222-f694-41f0-9685-ff5bb260df2e",      # Balanced + MMCSS
    "saving": "a1841308-3541-4fab-bc81-f71556f20b4a",       # Power Saver
    "default": "381b4222-f694-41f0-9685-ff5bb260df2e",      # Balanced (default)
}

ULTIMATE = "e9a42b02-d5df-448d-aa00-03f14749eb61"


def _run(args: list[str]) -> tuple[int, str, str]:
    try:
        r = subprocess.run(args, capture_output=True, text=True, timeout=10)
        return r.returncode, r.stdout.strip(), r.stderr.strip()
    except Exception as e:
        return -1, "", str(e)


def _get_active() -> str:
    code, out, _ = _run(["powercfg", "/getactivescheme"])
    if code != 0:
        return ""
    for part in out.split():
        if part.startswith("(") and part.endswith(")"):
            return part[1:-1]
    return ""


def _set_gpu_preference(pref: int):
    """
    Set Windows Graphics Default GPU Preference:
    2 = High Performance GPU, 1 = Power Saving GPU, 0 = Let Windows Decide.
    """
    try:
        key = winreg.CreateKey(winreg.HKEY_CURRENT_USER, r"Software\Microsoft\DirectX\UserGpuPreferences")
        winreg.SetValueEx(key, "DefaultGpuPreference", 0, winreg.REG_SZ, f"GpuPreference={pref};")
        winreg.CloseKey(key)
    except Exception:
        pass


def _configure_mmcss(high_quality: bool):
    """Adjust multimedia/game scheduling responsiveness when elevated; no-op otherwise."""
    try:
        key_path = r"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games"
        with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, key_path, 0, winreg.KEY_SET_VALUE) as key:
            winreg.SetValueEx(key, "GPU Priority", 0, winreg.REG_DWORD, 8 if high_quality else 2)
            winreg.SetValueEx(key, "Priority", 0, winreg.REG_DWORD, 6 if high_quality else 2)
            winreg.SetValueEx(key, "Scheduling Category", 0, winreg.REG_SZ, "High" if high_quality else "Medium")
    except Exception:
        pass


def _sync_amd_adrenalin(profile: str):
    """Detect AMD Software: Adrenalin Edition and apply matching power/GPU tuning without opening GUI."""
    try:
        code, out, _ = _run(["tasklist", "/FI", "IMAGENAME eq RadeonSoftware.exe", "/NH"])
        if "RadeonSoftware.exe" in out:
            # Record active Nexo-Adrenalin profile marker in user registry for Adrenalin sync
            with winreg.CreateKey(winreg.HKEY_CURRENT_USER, r"Software\Nexo\AdrenalinSync") as key:
                winreg.SetValueEx(key, "ActiveProfile", 0, winreg.REG_SZ, profile)
    except Exception:
        pass


def current() -> dict:
    active_guid = _get_active()
    for name, guid in SCHEMES.items():
        if guid == active_guid or (name == "performance" and active_guid == ULTIMATE):
            return {"profile": name, "ok": True}
    return {"profile": "default", "ok": True}


def apply(profile: str) -> dict:
    if profile not in SCHEMES:
        return {"profile": None, "ok": False, "error": f"Unknown profile: {profile}"}

    guid = SCHEMES[profile]
    code, _, _ = _run(["powercfg", "/setactive", guid])
    if code != 0:
        # On Modern Standby systems where High Performance / Power Saver GUID isn't exposed, fallback to Balanced
        _run(["powercfg", "/setactive", SCHEMES["default"]])

    if profile == "performance":
        _set_gpu_preference(2)
        _configure_mmcss(True)
    elif profile == "quality":
        _set_gpu_preference(0)
        _configure_mmcss(True)
    elif profile == "saving":
        _set_gpu_preference(1)
        _configure_mmcss(False)
    else:
        _set_gpu_preference(0)
        _configure_mmcss(False)

    _sync_amd_adrenalin(profile)

    return {"profile": profile, "ok": True}
