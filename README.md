# 🚀 Nexo (NEXA) — Windows Dynamic Island v2.2

<div align="center">

![Nexo Logo](src/WinIsland.UI/Assets/logo.png)

**A modern, matte-black Dynamic Island for Windows 10/11 featuring a customizable Vertical/Horizontal Dock, Dynamic Wallpaper/Device Theming, SMTC Media Controls, and AMD Adrenalin Gaming Sync.**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat&logo=windows)](https://microsoft.com/windows)
[![.NET](https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat&logo=dotnet)](https://dotnet.microsoft.com/)
[![Python](https://img.shields.io/badge/Python-3.11%2B-3776AB?style=flat&logo=python)](https://www.python.org/)
[![License](https://img.shields.io/badge/License-MIT-050505?style=flat)](#lisensi)

<br/>

| Normal Telemetry Pill | Beranda Dashboard |
|:---:|:---:|
| ![Normal Pill](normal.png) | ![Beranda](beranda.png) |

| Music Vertical Card | AI Vertical Quick Dock |
|:---:|:---:|
| ![Music Vertical](music.png) | ![AI Dock](Ai.png) |

| Control & Volume | Gaming (AMD Adrenalin Sync) |
|:---:|:---:|
| ![Control](control.png) | ![Gaming](Gaming.png) |

| Weather Forecast | Settings (Draft & Confirm) |
|:---:|:---:|
| ![Weather](Weather.png) | ![Settings](Settings.png) |

</div>

---

## ✨ Fitur Utama (v2.2)

### 1. 🏝️ 3 Mode Compact Dock (Vertical & Horizontal)
* **Normal Telemetry Pill (`44 × 230`):** Menampilkan logo Nexo, jam digital, 3 dot indikator status, dan cincin progres CPU (berubah merah `#E11D2E` saat beban tinggi `>= 80%`).
* **AI Vertical Quick Dock (`44 × 210`):** Akses cepat vertikal ke **Claude**, **ChatGPT**, dan **Gemini** tanpa melebarkan kartu ke samping.
* **Music Vertical Card (`54 × 245`):** *Album art* otomatis dari **Spotify** atau **YouTube** (via Windows SMTC), kontrol playback vertikal (*Prev*, *Play/Pause*, *Next*), serta ikon sumber pemutar aktif.
* Klik kanan pada mode *Compact* untuk berpindah antar mode (*Normal → AI → Music*), atau klik kiri untuk membuka **Beranda**.

### 2. 🎨 Kustomisasi Appearance & Posisi Dock
* **Color Mode Dinamis (Settings → Appearance):**
  * `MatteBlack` (`#050505`, monokrom pekat tanpa border merah).
  * `Wallpaper` (mengambil warna dominan wallpaper Windows saat ini secara otomatis).
  * `Device` (mengikuti warna aksen sistem Windows dari DWM).
  * `Custom` (pilihan palet warna gelap pilihan).
* **Dock Position Fleksibel (Settings → Position):**
  * **Orientation:** Bisa diubah antara **Vertical** (tepi layar) dan **Horizontal** (bagian atas layar).
  * **Dock Side:** Bisa ditempatkan di **Right**, **Left**, atau **Center** (saat Horizontal) lengkap dengan animasi morphing halus `300ms CubicEase`.

### 3. 🎛️ Modul Dashboard
* **Beranda:** Cincin telemetri **CPU** & **RAM** real-time, kartu *Mini Music Player*, dan navigasi dok 7 menu.
* **Control:** Slider volume sistem real-time dua arah (Windows Core Audio API), tombol kapsul `Mute`/`Unmute`, tombol **`Exit Nexo`**, serta kontrol daya (**Lock**, **Sleep**, **Restart**, **Shutdown**).
* **Gaming (AMD Adrenalin Sync):** 4 profil performa (**Performance**, **Quality**, **Power saving**, **Default**) yang mengatur skema daya `powercfg`, `UserGpuPreferences`, penjadwalan `MMCSS`, dan sinkronisasi AMD Software: Adrenalin Edition.
* **Weather, Clipboard & Quick Notes:** Prakiraan cuaca 5 periode, riwayat clipboard otomatis dengan *pin*, catatan cepat auto-save ke `%APPDATA%/Nexo/notes.txt`, serta opsi **Exit Nexo** di Control dan Settings.

---

## 🏗️ Arsitektur

```
┌────────────────────────────────────────────────────────┐
│                   Nexo.UI (C# WPF)                     │
│  - net8.0-windows10.0.19041.0 (WinRT SMTC & Core Audio)│
│  - Strict Matte Monochrome XAML + CubicEase Morphing   │
│  - Dynamic Wallpaper / Device Theme Engine             │
└──────────────────────────┬─────────────────────────────┘
                           │ WebSocket IPC (localhost:9123)
┌──────────────────────────▼─────────────────────────────┐
│               Nexo.Backend (Python)                    │
│  - Asyncio WebSocket Server                            │
│  - psutil System Telemetry (CPU & RAM)                 │
│  - powercfg, GPU Preference & Weather (Open-Meteo)     │
└────────────────────────────────────────────────────────┘
```

---

## 🚀 Panduan Menjalankan

```powershell
# Clone repositori
git clone https://github.com/aditya175-cyber/Nexo_App.git
cd Nexo_App

# Jalankan via startup script (otomatis setup venv & build)
powershell -ExecutionPolicy Bypass -File start.ps1
```

Atau jalankan **`Run_Nexo.vbs`** / **`Nexo.exe`** langsung tanpa membuka terminal.

---

## 📄 Lisensi

Proyek ini dilisensikan di bawah lisensi **MIT**.
