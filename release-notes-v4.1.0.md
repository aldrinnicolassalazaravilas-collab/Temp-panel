# TempPanel 4.1.0

## Mejoras

- La mini ventana pinta la lectura más reciente al abrir y solicita un sondeo nuevo sin esperar al siguiente ciclo.
- El mini panel continúa recibiendo snapshots nativos aunque WebView2 esté pausado.
- El núcleo Rust procesa las filas de PresentMon en buffers acotados, sin crear listas administradas por cada frame.
- El instalador incluye `temppanel_core.dll` al lado de `TempPanel.exe`; la UI y los sensores siguen usando las mismas lecturas reales.
- El release conserva el nombre de instalador compatible con versiones anteriores para que el actualizador pueda descargarlo.
