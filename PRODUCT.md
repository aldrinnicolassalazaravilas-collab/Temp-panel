<!-- impeccable:product-schema 1 -->

## Platform
web

## Stack
- Windows desktop host: WPF on .NET 8 with WebView2.
- Interface: Svelte 5 and Vite, bundled locally with the application.
- Sensor collection: LibreHardwareMonitor, Windows and firmware interfaces, plus PresentMon for displayed FPS when permissions and ETW support allow it.
- Rust core: small allocation-free parser for PresentMon frame data, with a managed fallback.

## Product
TempPanel is a Spanish-language, local Windows hardware monitor. It helps people see the current state of their computer, inspect detailed sensor readings, and keep selected live metrics visible in a configurable mini window.

The v5.0.0 overview and mini window should support three confirmed priorities equally: gaming and PC performance, daily laptop health, and technical sensor diagnostics.

## Positioning
TempPanel combines a quick overview, detailed hardware pages, history, and a configurable mini window in one desktop application. Its distinguishing commitment is that a sensor the computer does not expose remains unavailable instead of being guessed or shown as zero.

## Operating Context
- Used on Windows laptops and desktop computers, including systems with different sensors and firmware capabilities.
- Runs locally and does not require an Internet connection for normal monitoring.
- The user moves between an overview, hardware-specific pages, all-sensor inspection, history, help, and configuration.
- A compact mini window can show a selected primary reading and up to four secondary readings.
- Some FPS capture and hardware readings depend on Windows permissions, ETW, drivers, and hardware support.

## Capabilities and Constraints
- Current capabilities include CPU and GPU temperatures and loads, memory, battery, fan and storage temperatures when exposed, history and CSV export, alerts, configurable refresh, and displayed FPS through PresentMon.
- Sensor values are real readings. Missing readings remain explicitly unavailable; the interface must not invent values or imply unsupported precision.
- The mini window supports selecting available metrics, including FPS, CPU/GPU values, RAM, battery, and session statistics.
- The application is packaged for Windows. The Svelte interface is bundled with the installer; external CDNs, remote fonts, and network-dependent UI assets are not allowed.
- Existing native window behavior, including its title bar controls and drag region, must continue to work.
- Startup behavior and FPS availability can depend on Windows permissions or system configuration.
- The three workflows—gaming and performance, daily laptop health, and technical diagnostics—have equal priority in the summary and mini window.

## Brand Commitments
- Product name: TempPanel.
- Interface language: Spanish.
- The v5.0.0 redesign should feel futuristic and elegant, as requested by the user.

## Evidence on Hand
- Repository documentation: README.md, TUTORIAL.md, and LIMITACIONES.md.
- Implementation: TempPanel/Web/src, TempPanel/Services, TempPanel/Sensors, and TempPanel/Native.
- The repository includes a screenshot supplied by the user as a reference for the mini panel. No fabricated readings or unsupported hardware claims should be added to future visual work.

## Product Principles
- Prefer accurate readings and clear unavailable states over filling every space.
- Make the computer's current condition understandable at a glance, with detail available when requested.
- Keep the compact view configurable around the user's chosen metrics.
- Keep ordinary monitoring local and responsive, with a restrained resource footprint.

## Accessibility & Inclusion
- Keep labels and status understandable in Spanish, preserve keyboard navigation and visible control states, and maintain readable contrast at the application's compact window sizes.
