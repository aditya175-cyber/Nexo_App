"""Self-check: python test_weather.py (jaringan dipalsukan)."""

from modules import weather as w

calls = []


def fake_get(url):
    calls.append(url)
    if "ipwho.is" in url:
        return {"success": True, "latitude": 1.0, "longitude": 2.0, "city": "Kota"}
    n = 16
    return {
        "current": {"temperature_2m": 28.6, "weather_code": 0, "is_day": 1, "wind_speed_10m": 5},
        "hourly": {
            "time": [f"2026-11-27T{(12 + i) % 24:02d}:00" for i in range(n)],
            "temperature_2m": [20.0 + i for i in range(n)],
            "weather_code": [0, 0, 0, 3, 0, 0, 61, 0, 0, 80, 0, 0, 0, 0, 0, 0],
            "is_day": [1] * 6 + [0] * 10,
            "wind_speed_10m": [5] * 12 + [40, 5, 5, 5],
        },
    }


w._get = fake_get

assert w._icon(0, 1, 5) == "sunny" and w._icon(0, 0, 5) == "cloudy"
assert w._icon(61, 0, 5) == "night_rain" and w._icon(80, 1, 5) == "sunny_rain" and w._icon(95, 1, 5) == "rain"
assert w._icon(3, 1, 40) == "windy" and w._icon(63, 1, 40) == "rain"   # hujan menang atas angin

d = w.get_weather()
assert d["city"] == "Kota" and d["temp"] == 29 and d["icon"] == "sunny"
assert [f["time"] for f in d["forecast"]] == ["15:00", "18:00", "21:00", "00:00", "03:00"]
assert [f["icon"] for f in d["forecast"]] == ["cloudy", "night_rain", "night_rain", "windy", "cloudy"]
n = len(calls)
assert w.get_weather() is d and len(calls) == n                          # cache: tidak ada panggilan baru
print("ok")