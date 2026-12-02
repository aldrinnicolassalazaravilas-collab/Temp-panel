# TempPanel 4.0.0

- The mini window shows FPS by default beside CPU load; the main metric and up to four secondary metrics remain selectable in Configuration.
- FPS refreshes once per second and identifies the selected graphics process.
- Sensor snapshots now run outside the UI thread and overlapping reads are skipped, keeping restore and repaint responsive.
- Resuming the window refreshes the WebView heartbeat baseline, preventing an unnecessary full interface reload after time hidden.
- Windows startup uses the current user's Run entry; cleanup of the previous scheduled task happens in the background.
- Existing default mini layouts migrate to include FPS while custom layouts remain intact.
- Includes PresentMon 2.6.0 and its license notices for displayed-frame measurement.

FPS capture may require TempPanel to run as administrator or the user to belong to Windows Performance Log Users.
