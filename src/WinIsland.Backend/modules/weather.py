"""Cuaca lokal via Open-Meteo (tanpa API key); lokasi dari IP, hasil di-cache."""

import json
import time
import urllib.parse
import urllib.request

_TTL = 900  # detik; cuaca tidak berubah cepat, hemat panggilan jaringan
_cache = {"loc": None, "data": None, "at": 0.0}

_RAIN = {51, 53, 55, 56, 57, 61, 63, 65, 66, 67, 80, 81, 82, 95, 96, 99}
_LIGHT_RAIN = {51, 53, 55, 56, 57, 80}
_CLEAR = {0, 1, 2}


def _get(url: str) -> dict:
    with urllib.request.urlopen(url, timeout=8) as r:
        return json.load(r)


def _location():
    if _cache["loc"] is None:
        d = _get("https://ipwho.is/")
        if not d.get("success"):
            raise RuntimeError("location lookup failed")
        _cache["loc"] = (d["latitude"], d["longitude"], d.get("city") or d.get("region") or "")
    return _cache["loc"]


def _icon(code: int, is_day: int, wind: float) -> str:
    """Kode WMO -> kunci ikon (Assets/weather_sunny, cloudly, rain, sunny_rain, night_rain, winddy)."""
    if code in _RAIN:
        if not is_day:
            return "night_rain"
        return "sunny_rain" if code in _LIGHT_RAIN else "rain"
    if wind >= 30:
        return "windy"
    # shortcut: tidak ada ikon bulan, malam cerah memakai ikon berawan; tambahkan ikon bulan bila perlu.
    if code in _CLEAR:
        return "sunny" if is_day else "cloudy"
    return "cloudy"  # berawan, kabut, salju (tidak ada ikon salju)


def get_weather() -> dict:
    """Cuaca sekarang + 5 titik prakiraan tiap 3 jam. Raise bila jaringan gagal."""
    if _cache["data"] and time.time() - _cache["at"] < _TTL:
        return _cache["data"]
    lat, lon, city = _location()
    vars_ = "temperature_2m,weather_code,is_day,wind_speed_10m"
    d = _get("https://api.open-meteo.com/v1/forecast?" + urllib.parse.urlencode({
        "latitude": lat, "longitude": lon, "timezone": "auto",
        "forecast_hours": 16, "current": vars_, "hourly": vars_,
    }))
    c, h = d["current"], d["hourly"]
    data = {
        "city": city,
        "temp": round(c["temperature_2m"]),
        "icon": _icon(c["weather_code"], c["is_day"], c["wind_speed_10m"]),
        "forecast": [
            {
                "time": h["time"][i][11:16],  # "2026-11-27T15:00" -> "15:00"
                "temp": round(h["temperature_2m"][i]),
                "icon": _icon(h["weather_code"][i], h["is_day"][i], h["wind_speed_10m"][i]),
            }
            for i in range(3, 16, 3)
        ],
    }
    _cache["data"], _cache["at"] = data, time.time()
    return data