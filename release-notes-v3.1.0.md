**TempPanel 3.1.0** corrige la pantalla negra intermitente, hace configurable la mini ventana, añade avisos de batería al desconectar el cargador y de batería baja, y refina la interfaz manteniendo la identidad visual de siempre.

### Pantalla negra: corrección preventiva

- La app **ya no suspende ni colapsa WebView2** al ocultar y restaurar la ventana. Esa suspensión era la causa más probable de las pantallas negras intermitentes.
- Al ocultarse, la interfaz deja de recibir lecturas y WebView2 pasa a **modo de bajo consumo de memoria**; al volver se fuerza un repintado.
- **Latido de la interfaz** cada 5 s: si pasan 20 s sin respuesta, la app recupera la interfaz sola (máximo una recarga cada 120 s). `ProcessFailed` también dispara la recuperación.
- Nuevo botón **Configuración → Recargar interfaz** para reiniciarla sin cerrar la app.

### Mini ventana a tu medida

- Elige un **dato principal** en grande y hasta **4 datos secundarios** entre 9 métricas reales: temperatura, carga y potencia de CPU; GPU; RAM; batería; autonomía; rango de la sesión.
- En tamaño compacto se ven 2 secundarios; al ampliar, hasta 4.
- Se configura desde **Configuración → Mini ventana flotante** o con clic derecho en la propia mini ventana. Un sensor ausente se muestra como «—», nunca como un valor inventado.

### Avisos de batería

- **Cargador desconectado**: aviso al pasar de cargar a descargar, una vez por transición.
- **Batería baja**: aviso al bajar del umbral configurable (20 % por defecto, 5–40 %), una sola vez por descarga. Se rearma al cargar o al superar el umbral + 5.
- Ambos usan el canal de notificación que ya elijas (ventana OK o notificación de Windows) y se pueden desactivar por separado.

### Interfaz refinada

- Cabecera con mini-resumen de CPU, GPU, RAM y batería, y acciones más claras.
- Barra lateral agrupada en **Monitor / Datos / Sistema**, con versión, cristal y atajo visibles.
- Resumen sin valores duplicados: tarjetas con tendencia, barras y estado; estados vacíos más claros.
- Configuración en dos columnas y controles de la mini ventana integrados.
- Mismo lenguaje visual Svelte 5, local y sin CDN.

### Verificación

- `dotnet test`: **104/104** pruebas (18 nuevas de avisos y mini ventana).
- `node uitest\run.js`: **83/83** comprobaciones DOM.
- CSS: 0 problemas.
- `--uicheck`: interfaz + **control de cristal** + sensores; sin excepciones en el registro.
- Instalador y exe: se indican al publicar esta versión.

### Instalar

1. **Cierra TempPanel antes de instalar** (si está abierto, el instalador por usuario no puede cerrarlo porque la app se ejecuta elevada).
2. Ejecuta `TempPanel-Setup-x64.exe` encima de la versión anterior; conserva tus ajustes.
3. Al abrir la app, Windows pedirá elevación para leer temperaturas.

> La build es x64 (Windows 10/11). En Windows 11 ARM64 funciona por emulación.

### Para probar en tu equipo

La confirmación real de la pantalla negra, el aspecto de la mini ventana configurable, la pulsación física de Ctrl+Alt+T y el menú de Snap Layouts necesitan uso normal del escritorio; la lógica está verificada, pero la prueba final es tuya. Si algo va mal, el registro está en `%APPDATA%\TempPanel\logs`.
