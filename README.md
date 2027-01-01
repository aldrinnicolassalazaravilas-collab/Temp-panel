# TempPanel — Monitor de hardware en tiempo real

Aplicación de escritorio para Windows (WPF + WebView2) que muestra temperaturas,
cargas, memoria, batería, ventiladores y FPS en una interfaz de cristal menta.
Las lecturas se presentan en tiempo real con gráficas temporales, fuentes
disponibles y detalle del sistema. Funciona en local, sin
CDN ni conexión a Internet durante su uso.

## Instalar (sin programar nada)

1. Haz doble clic en `TempPanel-Setup-x64-v5.0.1.exe` (carpeta `dist/`).
2. Elige la carpeta → marca «icono en el escritorio» si lo quieres → Instalar → Finalizar.
3. Abre **TempPanel** desde el escritorio o el menú Inicio.

No necesitas instalar .NET (autocontenida) ni abrir PowerShell o VS Code.
Si falta WebView2, el instalador te muestra el enlace oficial de Microsoft.

> TempPanel puede ejecutarse como usuario estándar. Algunos sensores y la captura
> de FPS requieren elevación o pertenecer al grupo de Windows Performance Log Users;
> Configuración → Permisos permite reiniciarlo como administrador.

## Qué verás

- **Resumen**: CPU, GPU, FPS, RAM y batería en una banda de lecturas; gráficas
  con ejes y hora local, estado de fuentes y detalle del equipo.
- **CPU**: modelo, temperatura del paquete y por núcleo (si el equipo las expone),
  carga total y por núcleo/hilo, frecuencia, potencia, margen a TjMax y
  estadísticas de sesión (mín/máx/promedio).
- **GPU**: sensores reales disponibles y FPS mostrados por la aplicación gráfica
  activa. El contador usa PresentMon; si Windows bloquea ETW, reinicia TempPanel
  como administrador.
- **RAM**: total, usada, disponible y %.
- **Batería**: nivel con **1 decimal** calculado con las capacidades reales del
  firmware (mWh, el mismo dato que usa Windows pero sin redondear a entero),
  estado de carga real (cargando / conectada sin cargar / retenida por el
  equipo), tendencia observada (%/hora medidos en la sesión, nunca inventados),
  potencia de carga, alimentación externa, autonomía estimada, capacidades de
  diseño/carga completa/restante, tensión y tasa de descarga (cuando
  Windows/LHM los exponen). Avisos al llegar al valor configurado y al
  completar la carga (99 %). Sin temperatura ni ciclos inventados.
- **Ayuda**: diagnóstico del driver de temperatura (funcionando, bloqueado,
  sin intentar…) para saber exactamente por qué no hay lecturas.
- **Refrigeración**: RPM si el EC las publica + temperaturas auxiliares +
  temperatura de almacenamiento (NVMe) si existe sensor.
- **Todos los sensores**: tabla completa con filtro en vivo y ordenación por
  cualquier columna (clic en la cabecera); los que no tienen lectura quedan al
  final, nunca como cero.
- **Historial**: 60 s / 5 min / 15 min / 30 min, mín/máx/promedio, pausar,
  exportar CSV (siempre en °C), guardar sesión, limpiar.
- **Configuración**: intervalo 1–10 s, °C/°F, umbrales térmicos (85/95 CPU por
  defecto, con histéresis), alerta de batería, aviso al desconectar el cargador
  y de batería baja, datos de la mini ventana, inicio con Windows (off por
  defecto), iniciar minimizado, restablecer ajustes, versión.

> «No disponible» significa que tu hardware no publica ese sensor. Nunca se
> muestran cifras inventadas.

## v5.0.1 — Cristal menta

La interfaz adopta la paleta aqua y menta de la nueva referencia con paneles de
vidrio claro, texto teal y selección turquesa. El panel principal vuelve a recibir
las instantáneas del lector sin consultar estado WPF desde el hilo de sensores.
La mini ventana comparte el diseño y mantiene configurables sus métricas. Exo se
incluye localmente con licencia SIL OFL.

## v5.0.0 — Atlas de observación

La versión inicial renovó el Resumen con el contador FPS en vivo junto a CPU, GPU,
RAM y batería; las series muestran valores y horas reales. La mini ventana WPF
usa la misma paleta y conserva la selección de métricas. Los sensores ausentes
siguen marcados como no disponibles.

## v4.1.0 — mini ventana y núcleo Rust

La mini ventana muestra de inmediato la última lectura y solicita otra al abrirse,
incluso cuando la interfaz principal está en pausa. El núcleo Rust procesa el flujo
de PresentMon con búferes acotados, evitando listas y asignaciones por cada frame.
Las lecturas de sensores y la interfaz WPF/Svelte permanecen iguales.

## v4.0.1 — detección de actualizaciones

El actualizador reconoce el nombre versionado del instalador publicado en GitHub y
ya diferencia una comprobación fallida de una instalación al día.

## Novedades v4.0.0 — mini FPS, retorno fluido e inicio confiable

- **FPS en la mini ventana**: CPU temperatura sigue como dato grande y ahora FPS
  aparece por defecto junto con la carga CPU. Configuración permite elegir el
  dato principal y hasta cuatro secundarios entre las diez métricas; FPS se
  actualiza cada segundo.
- **Restauración sin recargas repetidas**: las lecturas de hardware corren fuera
  del hilo de la ventana, las solicitudes simultáneas se agrupan y el vigilante
  de WebView da tiempo a que vuelva el latido después de mostrarla.
- **Inicio con Windows confiable**: se registra para la cuenta actual y la
  limpieza de tareas antiguas corre en segundo plano. Se activa desde
  Configuración → Inicio y bandeja.

## Novedades v3.1.0 — mini ventana a tu medida y avisos de batería

- **Mini ventana configurable**: elige el dato principal (se muestra en grande) y
  hasta **4 datos secundarios** entre 10 métricas reales (temperatura, carga y
  potencia de CPU; GPU; FPS; RAM; batería; autonomía; rango de la sesión). En tamaño
  compacto se ven 2 y al ampliar hasta 4. Se cambia en Configuración → Mini
  ventana flotante o con clic derecho sobre la propia mini ventana.
- **Aviso al desconectar el cargador**: notifica cuando el equipo pasa de estar
  cargando a descargarse. No se repite hasta que vuelvas a enchufarlo.
- **Aviso de batería baja**: avisa una sola vez por descarga al bajar del umbral
  (20 % por defecto, ajustable entre 5 y 40 %). Se rearma al cargar o al superar
  el umbral + 5 puntos. Ambos avisos se pueden desactivar por separado.
- **Pantalla en negro corregida**: la app ya no suspende WebView2 al ocultar y
  restaurar la ventana. Ahora pausa el envío de lecturas, usa el modo de bajo
  consumo de memoria de WebView2 y vigila un latido de la interfaz; si deja de
  responder, la recupera sola. También hay un botón **Recargar interfaz** en
  Configuración.
- **Interfaz refinada, misma identidad**: cabecera con mini-resumen de CPU, GPU,
  RAM y batería; barra lateral agrupada (Monitor / Datos / Sistema); tarjetas del
  Resumen con tendencia y estado; Configuración en dos columnas y estados vacíos
  más claros. Todo sigue siendo Svelte 5 local, sin CDN.

## Novedades v3.0.0 — más integración con Windows, menos consumo

- **Atajo global Ctrl+Alt+T**: muestra u oculta TempPanel desde cualquier
  aplicación (se puede desactivar en Configuración → Integración con Windows).
- **Snap Layouts de Windows 11**: al pasar el ratón por el botón maximizar
  aparece el menú de distribuciones de ventanas, como en cualquier app nativa.
- **Barra de tareas**: distintivo de alerta (amarillo/rojo) cuando una
  temperatura supera tu umbral y progreso de carga mientras la batería carga.
- **Bandeja más útil**: doble clic para abrir, accesos directos a «Sensores» y
  «Configuración» y resumen vivo (CPU, carga y batería) en el tooltip.
- **Eventos del sistema**: al bloquear la sesión o suspender el equipo se reduce
  la actividad y se refresca al volver; los cambios de tema, color de acento y
  alto contraste se aplican a la interfaz sin reiniciar.
- **Accesos a Windows**: botones para abrir «Colores» y «Ahorro de energía» de
  Configuración de Windows desde la propia app.
- **Rendimiento adaptativo**: en primer plano se usa tu intervalo; sin foco,
  mínimo 3 s; oculto/minimizado, bloqueado o con un juego a pantalla completa,
  5 s y el motor de interfaz se suspende. Todo se puede desactivar.
- **Arranque más rápido y menos RAM**: el lector de sensores ya no bloquea el
  primer pintado (pantalla de carga nativa) y la tabla de sensores solo monta
  las filas visibles (virtualización), incluso con cientos de sensores.
- **Más compatible**: ventana mínima de 820×560 con barra lateral de iconos en
  pantallas estrechas, equipos de sobremesa sin batería (se explica, no se
  inventa un nivel), alto contraste de Windows y Windows 10 con tema sólido.
  La build x64 también funciona en Windows 11 ARM por emulación.

## Interfaz translúcida y consumo (v2.5.0; ventana en negro corregida en v2.5.1)

- **v3.0.0 — integración y rendimiento**: atajo global, Snap Layouts, barra de
  tareas, eventos de energía y reducción adaptativa de actividad (ver arriba).
- **v2.5.1 — ventana en negro corregida**: la 2.5.0 podía abrirse sin interfaz
  (faltaba un ensamblado del SDK de Windows que necesita el cristal). La 2.5.1 lo
  incluye y, si el cristal no está disponible, la app pasa sola al tema oscuro
  opaco en vez de quedarse vacía.
- **Cristal real de Windows 11**: la ventana no tiene marco; el fondo es
  acrílico translúcido con esquinas redondeadas dibujado por Windows (efecto
  «Mica»/«Acrílico»), y la interfaz se adapta a él. La barra superior
  personalizada permite arrastrar la ventana y tiene los botones
  minimizar / maximizar / cerrar.
- **Sin Windows 11 no se rompe nada**: la app detecta si el cristal está
  disponible y, si no, usa el mismo diseño en tema oscuro sólido.
- **Menos RAM**: al minimizar, ocultar a la bandeja o usar la mini ventana, la
  interfaz deja de recibir lecturas y WebView2 pasa a modo de bajo consumo; los
  sensores siguen midiendo. Desde v3.1.0 **no** se suspende el motor (esa
  suspensión causaba pantallas negras al restaurar). Además, la lista completa
  de sensores solo se lee cuando abres «Todos los sensores».
- **Precisión térmica**: se descartan lecturas imposibles (0 °C, negativas o
  superiores a 130 °C) que algunos drivers devuelven como «fantasma», en lugar
  de mostrarlas como si fueran reales.

### La interfaz, ahora en Svelte (más interactiva e inmersiva)

- **Escrita en Svelte 5 y compilada a HTML/JS/CSS local**: sigue sin Internet,
  sin CDN y sin dependencias en tiempo de ejecución. Los datos y su significado
  son exactamente los mismos que antes.
- **Fondo vivo**: auras animadas que cambian de color según la temperatura del
  equipo y el estado de la batería (decorativo: no son datos), rejilla sutil y
  brillo que recorre la pantalla. Se respeta «reducir movimiento» de Windows.
- **Transparencia ajustable**: en Configuración → Apariencia puedes mover el
  cristal de más transparente a más sólido; la preferencia se guarda en el
  equipo y no toca `config.json` (es solo de la interfaz).
- **Modo inmersivo** (botón o tecla **F**): la barra lateral y la cabecera se
  apartan y el fondo gana protagonismo; **Esc** vuelve.
- **Gráficas interactivas**: pasa el ratón para ver hora y valor exacto, haz
  clic para fijar un punto y doble clic para quitarlo. También se navegan con
  las flechas del teclado; muestran escala, horas locales y estadísticas reales.
- **Tarjetas con foco**: el resaltado sigue al cursor; los medidores y anillos
  se animan al cambiar de valor (el número siempre es el valor exacto, nunca un
  valor intermedio inventado).
- **Atajos de teclado**: **1-9** y **0** cambian de página, **F** inmersivo,
  **P** pausa (congela gráficas e historial; los sensores siguen midiendo),
  **R** pide una lectura ahora y **M** abre la mini ventana. **Ctrl+Alt+T**
  (global, funciona con la app en segundo plano) muestra u oculta la ventana.
- **Avisos flotantes** para acciones (copiar resumen, guardar, exportar) en
  lugar de ventanas de diálogo, y pestañas que se deslizan con transición.

## Alertas de batería (carga, descarga y batería baja)

Mientras TempPanel se ejecuta (incluso minimizado), vigila la batería cada 15 s.
Al llegar al umbral cargando, muestra «TempPanel — Batería al 80 %» (ventana con
botón **OK** o notificación de Windows, a elegir) y no repite hasta un nuevo
ciclo (reactivación bajo el 75 %).

Desde v3.1.0 también avisa **al desconectar el cargador** (una vez por transición)
y **cuando la batería baja del umbral** configurable (20 % por defecto, entre 5 y
40 %). El aviso de batería baja se rearma al volver a cargar o al superar el
umbral + 5 puntos. Notificar **no** detiene la carga física: ningún método seguro
existe para este modelo, así que solo avisa.

## Bandeja del sistema

Cerrar la ventana minimiza a la bandeja (sigue monitorizando). Doble clic o
«Abrir» restaura; el menú incluye «Mini ventana», «Sensores» y «Configuración»
para saltar directamente, y «Salir» cierra del todo. Solo puede haber una
instancia: abrir de nuevo restaura la existente. El icono muestra el resumen vivo
(CPU, carga y batería) y la barra de tareas puede mostrar un distintivo de alerta
y el progreso de carga. En Ajustes hay botón para abrir la carpeta de registros.

## Mini ventana

Botón **Mini** (arriba a la derecha) o desde la bandeja: ventana flotante que se
puede fijar encima de otras apps. Desde v3.1.0 eliges qué se muestra: un **dato
principal** en grande y hasta **4 secundarios** (temperatura/carga/potencia de
CPU, GPU, RAM, batería, autonomía o rango de la sesión). En tamaño compacto se
ven 2 secundarios; al ampliar, hasta 4. Minigráfico suavizado con relleno
degradado y **leyenda conmutable**: haz clic en cada serie (CPU/Temp/Bat/RAM/GPU)
para mostrarla u ocultarla. Botón **⤢** para **ampliar o reducir**. La posición
se guarda sola y «Configuración → Mini ventana flotante» (o el clic derecho en la
mini ventana) permite elegir los datos, las series, el tamaño inicial y
recentrarla. Arrastrable, sin robar el foco: sigue visible mientras usas otras
aplicaciones.

## Desinstalar

Panel de control → Programas → TempPanel → Desinstalar. Solo borra lo suyo.

## Actualizaciones

- En **Configuración → Versión** pulsa «Buscar actualizaciones».
- Si hay release nueva en GitHub, puedes descargarla e instalarla desde la app.
- La comprobación automática está **desactivada por defecto** (la app no usa
  Internet salvo que lo pidas o la actives).
- Sin Internet o sin releases, la app sigue funcionando en local sin errores.
- Si Windows Defender retiene el instalador unos segundos (bloqueo de archivo),
  en **Ayuda → Antivirus, Defender y SmartScreen** puedes añadir o quitar una
  exclusión de Defender **solo para las rutas de TempPanel** (reversible, no
  desactiva ninguna protección). El aviso azul de SmartScreen del navegador
  solo desaparece con un certificado de firma de pago; desde la propia app el
  instalador sale con menos fricción (se quita la marca de Internet).

## Para desarrolladores

- `TempPanel.sln` — `TempPanel/` (WPF .NET 8) + `TempPanel.Tests/` (xUnit).
- Capas: `App/MainWindow` (WPF+WebView2), `Web/` (fuentes **Svelte 5 + Vite** de
  la interfaz) → `Frontend/` (salida compilada: HTML/JS/CSS planos, sin CDN),
  `Sensors/` (lectura LHM 0.9.6 + WMI + `BatteryReader`), `Services/` (alerta
  batería, notificaciones, arranque con Windows, actualizador, exclusiones de
  Defender), `WindowFx.cs` (cristal DWM), bandeja, instalador, pruebas.
- Comunicación frontend↔backend por **WebMessage** (sin HTTP, sin red).
- Interfaz: `cd TempPanel\Web` → `npm install` (solo la primera vez) →
  `npm run build`. El resultado se commitea en `TempPanel/Frontend/`, así que
  **publicar la app no necesita Node**.
- Comprobaciones: `node uitest\run.js` (83 pruebas DOM reales sobre el bundle,
  con JSDOM), `node uitest\preview.js` (genera `Frontend/_preview.html` con el
  puente emulado y datos reales del `--selftest`), `node uitest\csslint.js`
  (paréntesis desbalanceados en CSS, error silencioso clásico).
- `dotnet test TempPanel.sln -c Release` (104 pruebas) · publish autocontenido
  win-x64 · `--selftest` escribe `%TEMP%\temppanel-selftest.json` sin GUI ·
  `--uicheck` abre la ventana real y verifica interfaz + cristal + sensores.
- Instalador: `TempPanel/InnoSetup/setup.iss` (Inno Setup 6).
- Actualizador: `Services/UpdateService.cs` lee `releases/latest` de
  `aldrinnicolassalazaravilas-collab/Temp-panel` y descarga el asset
  `TempPanel-Setup-x64.exe`. Para publicar: sube versión en `.csproj` +
  `setup.iss`, compila el instalador y crea el Release en GitHub con el exe.

## Limitaciones conocidas

Ver `LIMITACIONES.md` y `INFORME-PRUEBAS.md`.

### Actualizaciones a partir de la versión 6

Las versiones 6 y posteriores pueden actualizarse desde Configuración sin ejecutar otro instalador. Con la actualización automática activada, TempPanel consulta GitHub al iniciarse, descarga el paquete `TempPanel-Update-x64-v<versión>.zip`, comprueba el resumen SHA-256 publicado por GitHub y reinicia la aplicación para aplicar los archivos. También se puede desactivar esta opción y buscar manualmente. Si falta el paquete o su resumen, no se aplica la actualización.

Cada publicación debe incluir el ZIP generado por `build.ps1` además del instalador habitual. El programa conserva un respaldo de los archivos sustituidos en la carpeta temporal de actualización e intenta restaurarlos si falla una copia. Los ajustes del usuario y el desinstalador no se incluyen en el paquete. Las versiones anteriores a la 6 todavía necesitan usar su flujo de instalador para llegar a esta versión; no se puede agregar retrospectivamente un actualizador a una copia ya instalada.
