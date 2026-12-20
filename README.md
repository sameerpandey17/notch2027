# Notch2027

A lightweight, native Windows 11 (.NET 8 WPF) desktop shell combining:
1. **A macOS-style interactive Notch** at the top-center of your screen with a customizable top navbar (all 10 modules can be toggled on/off).
2. **A 2027 Planner Desktop Layer** placed behind your desktop icons over an optional **live video wallpaper** (`.mp4`/`.webm`, auto-pauses when covered).

## Shortcuts & Controls
- **Hover / click top-center pill**: expand the notch.
- **Scroll wheel over the notch navbar**: scroll horizontally through tabs if many are enabled.
- **`Win + Alt + D`** (or click **`✦`** in the notch): toggle the 2027 Planner between **Wallpaper Mode (behind desktop icons)** and **Interactive Edit Mode (on top so you can click & type)**.
- **System Tray icon**: right-click to toggle the Planner, toggle the Notch, switch themes, open Settings, or Exit.

## Project Map (for tweaking)
- `Themes/ReelDark.xaml` & `Themes/LiquidGlass.xaml` — Colors, glass opacity, and accents (`AccentPeriwinkleColor`, `AccentGoldColor`).
- `NotchWindow.xaml(.cs)` — Top-center pill, hover animation, navbar, global `Win+Alt+D` hotkey, and Game Mode auto-hide.
- `Controls/` — All 10 notch panels (`MediaPanel`, `ClockPanel`, `FocusPanel`, `VolumePanel`, `ClipboardPanel`, `ShelfPanel`, `StatsPanel`, `LauncherPanel`, `NotifsPanel`, `WeatherPanel`) + `SettingsPanel`.
- `DesktopWindow.xaml(.cs)` — Full-screen wallpaper host (`WorkerW` parenting, live video `MediaElement`, occlusion auto-pause) + tab switcher.
- `Planner/` — `TodayBentoView` (all daily widgets), `VisionMapView` (2027 radial overview + zoomable/pannable mind maps), and `WeekNotesView`.
- `Services/PlannerDbService.cs` — Local SQLite database stored at `%AppData%\Notch2027\planner.db`.
- `Services/SettingsService.cs` — JSON preferences stored at `%AppData%\Notch2027\settings.json`.

## Building & Running
```powershell
dotnet build -c Release
.\bin\Release\net8.0-windows10.0.19041.0\Notch2027.exe
```
