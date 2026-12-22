<script>
  import { app, cmd, toast, saveUiPrefs, PERF_LABELS } from "../lib/state.svelte.js";
  import Card from "../components/Card.svelte";
  import Kv from "../components/Kv.svelte";
  import Icon from "../components/Icon.svelte";

  // Formulario local: nada se aplica hasta pulsar su botón (igual que antes).
  let f = $state({ refresh: 2, cpuWarn: 85, cpuCrit: 95, gpuWarn: 80, gpuCrit: 90, batTh: 80, batRe: 75 });
  $effect(() => {
    f.refresh = Math.round((app.cfg.refreshMs || 2000) / 1000);
    f.cpuWarn = app.cfg.cpuWarnTemp; f.cpuCrit = app.cfg.cpuCritTemp;
    f.gpuWarn = app.cfg.gpuWarnTemp; f.gpuCrit = app.cfg.gpuCritTemp;
    f.batTh = app.cfg.batteryThreshold ?? 80; f.batRe = app.cfg.batteryRearm ?? 75;
  });

  const MINI_KEYS = [
    { k: "cpu", l: "CPU", c: "#86c8d3" },
    { k: "temp", l: "Temp", c: "#df7956" },
    { k: "bat", l: "Batería", c: "#91c8a9" },
    { k: "ram", l: "RAM", c: "#afc1b6" },
    { k: "gpu", l: "GPU", c: "#d49a81" }
  ];
  const MINI_METRICS = [
    { k: "cpu_temp", l: "Temp CPU", c: "#df7956" },
    { k: "cpu_load", l: "Carga CPU", c: "#86c8d3" },
    { k: "cpu_power", l: "Potencia CPU", c: "#e7be78" },
    { k: "gpu_temp", l: "Temp GPU", c: "#d49a81" },
    { k: "gpu_load", l: "Carga GPU", c: "#a4c1b4" },
    { k: "fps", l: "FPS mostrados", c: "#df7956" },
    { k: "ram", l: "RAM", c: "#afc1b6" },
    { k: "battery", l: "Batería", c: "#91c8a9" },
    { k: "battery_time", l: "Autonomía", c: "#91c8a9" },
    { k: "session", l: "Sesión CPU", c: "#86c8d3" }
  ];
  let mini = $state({ cpu: true, temp: true, bat: true, ram: true, gpu: true, expanded: false });
  let miniLayout = $state({ primary: "cpu_temp", secondary: ["cpu_load", "fps"] });
  let lowPct = $state(20);
  $effect(() => {
    const set = new Set(String(app.cfg.miniSeries || "").split(",").filter(Boolean));
    MINI_KEYS.forEach((m) => { mini[m.k] = set.has(m.k); });
    mini.expanded = !!app.cfg.miniExpanded;
    miniLayout.primary = app.cfg.miniPrimary || "cpu_temp";
    const secondary = String(app.cfg.miniSecondary || "cpu_load,fps")
      .split(",").filter((k) => MINI_METRICS.some((m) => m.k === k)).slice(0, 4);
    miniLayout.secondary = secondary.length ? secondary : ["cpu_load"];
    lowPct = app.cfg.batteryLowPct ?? 20;
  });
  function postMini() {
    let series = MINI_KEYS.filter((m) => mini[m.k]).map((m) => m.k).join(",");
    if (!series) { series = "cpu"; mini.cpu = true; } // nunca dejar el gráfico vacío
    cmd.setMiniOptions(series, mini.expanded);
  }
  function postMiniLayout() {
    let sec = miniLayout.secondary.slice(0, 4);
    if (!sec.length) { sec = ["cpu_load"]; miniLayout.secondary = sec; }
    cmd.setMiniLayout(miniLayout.primary, sec.join(","));
  }
  function onPrimary(e) {
    miniLayout.primary = e.currentTarget.value;
    postMiniLayout();
  }
  function toggleSecondary(k) {
    const i = miniLayout.secondary.indexOf(k);
    if (i >= 0) {
      if (miniLayout.secondary.length === 1) { toast("Elige al menos un dato secundario", "err"); return; }
      miniLayout.secondary.splice(i, 1);
    } else {
      if (miniLayout.secondary.length >= 4) { toast("Máximo 4 datos secundarios", "err"); return; }
      miniLayout.secondary.push(k);
    }
    postMiniLayout();
  }

  function applyRefresh() {
    const s = Math.min(10, Math.max(1, parseInt(f.refresh, 10) || 2));
    cmd.setRefresh(s * 1000);
    toast(`Intervalo aplicado: cada ${s} s`, "ok");
  }
  function saveThresholds() {
    cmd.setThresholds({
      cpuWarn: parseFloat(f.cpuWarn) || 80, cpuCrit: parseFloat(f.cpuCrit) || 90,
      gpuWarn: parseFloat(f.gpuWarn) || 80, gpuCrit: parseFloat(f.gpuCrit) || 90
    });
    toast("Umbrales guardados", "ok");
  }
  function saveBattery() {
    let th = Math.min(100, Math.max(50, parseFloat(f.batTh) || 80));
    let re = Math.min(99, Math.max(10, parseFloat(f.batRe) || 75));
    if (re >= th) { toast("El segundo valor debe ser menor que el primero", "err"); return; }
    let low = Math.min(40, Math.max(5, parseFloat(lowPct) || 20));
    cmd.setBatteryAlert({
      enabled: app.cfg.batteryEnabled !== false, threshold: th, rearm: re,
      sound: app.cfg.batterySound !== false, mode: app.cfg.batteryMode, full: app.cfg.batteryFull !== false,
      unplug: app.cfg.batteryUnplug !== false, low: app.cfg.batteryLow !== false, lowPct: low
    });
    toast("Alerta de batería guardada", "ok");
  }
  function toggleStartup(e) {
    const on = e.currentTarget.checked;
    if (on && !confirm("TempPanel se iniciará con Windows. Puedes desactivarlo aquí o en el Administrador de tareas > Aplicaciones de arranque. ¿Continuar?")) {
      e.currentTarget.checked = false;
      return;
    }
    cmd.setStartWithWindows(on);
  }
  function resetAll() {
    if (confirm("¿Restablecer todos los ajustes a sus valores predeterminados?")) cmd.resetSettings();
  }
  function restartAdmin() {
    if (confirm("Se reiniciará TempPanel con permisos de administrador. ¿Continuar?")) cmd.restartAdmin();
  }

  let verRows = $derived([
    { k: "TempPanel", v: `${app.cfg.version} (WPF + WebView2)` },
    { k: "Sensores", v: "LibreHardwareMonitorLib 0.9.6" },
    { k: "Interfaz", v: `Svelte ${__SVELTE_VERSION__} compilada a HTML/JS/CSS local (sin CDN)` },
    { k: "WebView2", v: "Microsoft.Web.WebView2 1.0.4258.31 (runtime del sistema)" },
    { k: "Cristal de Windows", v: app.cfg.glass ? "Activado (acrílico + esquinas redondeadas)" : "No disponible: tema oscuro sólido" },
    { k: "Ahorro de RAM", v: "Tabla virtualizada, interfaz en pausa al ocultarse (sin suspender WebView2: evita pantallas negras) y motor en bajo consumo" },
    { k: "Integración con Windows", v: "Atajo global, Snap Layouts, barra de tareas, eventos de energía y tema del sistema" },
    { k: ".NET", v: "8.0 autocontenido x64" }
  ]);

  // v3.0.0 — datos reales que envía la app nativa (no se inventan).
  let osRows = $derived([
    { k: "Sistema", v: app.cfg.os?.name ? `${app.cfg.os.name} (build ${app.cfg.os.build})` : "Windows" },
    { k: "Tema del sistema", v: app.cfg.os?.theme === "light" ? "Claro (TempPanel conserva su tema oscuro)" : "Oscuro" },
    { k: "Color de acento", v: app.cfg.os?.accent || "#4f8cff" },
    { k: "Alto contraste", v: app.cfg.os?.highContrast ? "Activado (se respeta en toda la interfaz)" : "Desactivado" },
    { k: "Ahorro de energía", v: app.cfg.os?.powerSaver ? "Activo en Windows" : "Inactivo" },
    { k: "Atajo Ctrl+Alt+T", v: app.cfg.os?.hotkey ? "Registrado" : "No registrado (lo usa otra app o está desactivado)" },
    { k: "Snap Layouts", v: app.cfg.os?.glass ? "Sí: pasa el ratón por el botón maximizar" : "Solo con cristal (Windows 11)" },
    { k: "Ritmo actual", v: `${((app.cfg.effectiveMs || app.cfg.refreshMs) / 1000)} s · ${PERF_LABELS[app.cfg.perf] || "primer plano"}` }
  ]);

  function alphaInput(e) {
    app.uiAlpha = Math.min(0.6, Math.max(0.1, Number(e.currentTarget.value) / 100));
    saveUiPrefs();
  }
</script>

<div class="settings-grid">
<Card title="Actualización">
  <label class="fld">Intervalo de lectura (1–10 s):
    <input id="cfg-refresh" type="number" min="1" max="10" step="1" bind:value={f.refresh}> s
  </label>
  <button id="btn-save-refresh" class="btn" onclick={applyRefresh}>Aplicar</button>
  <div class="muted small">Predeterminado: cada 2 segundos. Para gráficas cada 1 s, pon 1.
    Este es el ritmo en primer plano; en segundo plano o con un juego a pantalla completa la app
    puede espaciarlo para consumir menos (ver «Integración con Windows»).</div>
  <label class="fld">Unidades de temperatura:
    <select id="cfg-unit" bind:value={app.cfg.unit} onchange={() => cmd.setUnit(app.cfg.unit)}>
      <option value="C">Celsius (°C)</option>
      <option value="F">Fahrenheit (°F)</option>
    </select>
  </label>
</Card>

<Card title="Alertas térmicas (informativas)">
  <div class="grid cards-2">
    <label class="fld">CPU aviso (°C): <input id="cfg-cpu-warn" type="number" bind:value={f.cpuWarn}></label>
    <label class="fld">CPU crítica (°C): <input id="cfg-cpu-crit" type="number" bind:value={f.cpuCrit}></label>
    <label class="fld">GPU aviso (°C): <input id="cfg-gpu-warn" type="number" bind:value={f.gpuWarn}></label>
    <label class="fld">GPU crítica (°C): <input id="cfg-gpu-crit" type="number" bind:value={f.gpuCrit}></label>
  </div>
  <button id="btn-save-th" class="btn" onclick={saveThresholds}>Guardar umbrales</button>
  <div class="muted small">Son avisos visuales con histéresis (3 °C) y pausa de 10 min entre avisos.
    No son límites universales ni garantías de seguridad. TempPanel nunca modifica voltajes,
    ventiladores ni firmware.</div>
</Card>

<Card title="Batería y alimentación">
  <label class="fld"><input type="checkbox" id="cfg-bat-on" bind:checked={app.cfg.batteryEnabled}> Activar alertas de batería</label>
  <div class="group-title">Al cargar</div>
  <label class="fld"><input type="checkbox" id="cfg-bat-full" bind:checked={app.cfg.batteryFull}> Avisar al completar la carga (99 %)</label>
  <label class="fld">Avisar cuando la carga llegue a (%): <input id="cfg-bat-th" type="number" min="50" max="100" bind:value={f.batTh}></label>
  <label class="fld">Volver a avisar cuando baje de (%): <input id="cfg-bat-re" type="number" min="10" max="99" bind:value={f.batRe}></label>
  <div class="muted small">El aviso de carga aparece una vez por ciclo y se rearma al bajar del segundo valor.</div>

  <div class="group-title">Al usar la batería</div>
  <label class="fld"><input type="checkbox" id="cfg-bat-unplug" bind:checked={app.cfg.batteryUnplug}>
    Avisar al desconectar el cargador</label>
  <label class="fld"><input type="checkbox" id="cfg-bat-low" bind:checked={app.cfg.batteryLow}>
    Avisar cuando quede poca batería</label>
  <label class="fld">Umbral de batería baja (%): <input id="cfg-bat-low-pct" type="number" min="5" max="40" bind:value={lowPct}></label>
  <div class="muted small">La descarga se avisa una vez al pasar de cargando a batería. La batería baja se
    rearma al cargar o al superar el umbral + 5 %. Si el equipo no expone el estado de carga, no se
    inventa el aviso. El interruptor principal desactiva todos.</div>

  <label class="fld"><input type="checkbox" id="cfg-bat-sound" bind:checked={app.cfg.batterySound}> Sonido</label>
  <label class="fld">Tipo de aviso:
    <select id="cfg-bat-mode" bind:value={app.cfg.batteryMode}>
      <option value="popup">Ventana emergente con botón OK</option>
      <option value="balloon">Notificación de Windows (bandeja)</option>
    </select>
  </label>
  <div class="toolbar" style="margin-top:8px">
    <button id="btn-save-bat" class="btn" onclick={saveBattery}>Guardar alerta</button>
    <button id="btn-test-bat" class="btn ghost" onclick={cmd.testBatteryAlert}>Probar apariencia</button>
  </div>
  <div class="muted small">«Probar» muestra el aspecto del aviso de carga sin fingir un nivel real.
    Notificar no detiene la carga física.</div>
</Card>

<Card title="⊞ Integración con Windows">
  <Kv rows={osRows} />
  <label class="fld"><input type="checkbox" id="cfg-hotkey" bind:checked={app.cfg.hotkeyEnabled}
    onchange={() => cmd.setHotkey(!!app.cfg.hotkeyEnabled)}> Atajo global <b>Ctrl+Alt+T</b> para mostrar u ocultar TempPanel</label>
  <label class="fld"><input type="checkbox" id="cfg-taskbar-badge" bind:checked={app.cfg.taskbarBadge}
    onchange={() => cmd.setTaskbarBadge(!!app.cfg.taskbarBadge)}> Distintivo de alerta y progreso de carga en la barra de tareas</label>
  <label class="fld"><input type="checkbox" id="cfg-adaptive" bind:checked={app.cfg.adaptivePerf}
    onchange={() => cmd.setAdaptivePerf(!!app.cfg.adaptivePerf)}> Reducir actividad en segundo plano, pantalla completa o ahorro de energía</label>
  <div class="muted small">Primer plano: el intervalo que elijas. Sin foco: mínimo 3 s. Oculto, minimizado,
    bloqueado o con otra app a pantalla completa: 5 s y la interfaz deja de recibir lecturas. El motor
    WebView2 no se suspende ni se colapsa: al volver, la ventana se repinta al instante (sin pantallas
    negras). Los avisos de batería siguen funcionando.</div>
  <div class="toolbar" style="margin-top:8px">
    <button id="btn-win-colors" class="btn ghost" onclick={() => cmd.openWindowsSettings("colors")}><Icon name="palette" size={14} /> Colores de Windows</button>
    <button id="btn-win-battery" class="btn ghost" onclick={() => cmd.openWindowsSettings("battery")}><Icon name="battery" size={14} /> Ahorro de energía</button>
  </div>
</Card>

<Card title="Inicio y bandeja">
  <label class="fld"><input type="checkbox" id="cfg-min" bind:checked={app.cfg.startMinimized}
    onchange={() => cmd.setStartMinimized(!!app.cfg.startMinimized)}> Iniciar minimizado en la bandeja</label>
  <label class="fld"><input type="checkbox" id="cfg-startup" checked={!!app.cfg.startWithWindows}
    onchange={toggleStartup}> Iniciar con Windows (desactivado por defecto)</label>
  <div class="muted small">TempPanel sigue monitorizando minimizado (la interfaz deja de actualizarse:
    menos CPU y RAM; al volver se recupera al instante). Cerrar la ventana minimiza a la bandeja; usa el
    menú de la bandeja para salir.</div>
</Card>

<Card title="Mini ventana flotante">
  <div class="muted small">Elige el dato que quieres ver en grande y hasta cuatro datos secundarios.
    FPS se refresca cada segundo; el minigráfico conserva sus propias series, conmutables también desde su leyenda.</div>

  <div class="group-title">Dato principal</div>
  <label class="fld">Mostrar en grande:
    <select id="cfg-mini-primary" value={miniLayout.primary} onchange={onPrimary}>
      {#each MINI_METRICS as m (m.k)}
        <option value={m.k}>{m.l}</option>
      {/each}
    </select>
  </label>

  <div class="group-title">Datos secundarios <span class="muted small">(máx. 4)</span></div>
  <div class="toolbar" id="mini-secondary-chips">
    {#each MINI_METRICS as m (m.k)}
      <label class="chip" class:on={miniLayout.secondary.includes(m.k)}
             class:disabled={m.k === miniLayout.primary} id="chip-mini-sec-{m.k}">
        <input type="checkbox" checked={miniLayout.secondary.includes(m.k)}
               disabled={m.k === miniLayout.primary}
               onchange={() => toggleSecondary(m.k)}>
        <span class="dotchip" style="background:{m.c}"></span>{m.l}
      </label>
    {/each}
  </div>
  <div class="muted small">En tamaño compacto se ven 2; al ampliar, hasta 4. Un sensor ausente se muestra
    como «—» (nunca un valor inventado).</div>

  <div class="group-title">Series del minigráfico</div>
  <div class="toolbar" id="mini-series-chips">
    {#each MINI_KEYS as m (m.k)}
      <label class="chip" class:on={mini[m.k]} id="chip-mini-{m.k}">
        <input type="checkbox" bind:checked={mini[m.k]} onchange={postMini}>
        <span class="dotchip" style="background:{m.c}"></span>{m.l}
      </label>
    {/each}
  </div>
  <label class="fld"><input type="checkbox" id="mini-expanded" bind:checked={mini.expanded}
    onchange={postMini}> Abrir en tamaño ampliado (más datos y más gráfico)</label>
  <div class="toolbar" style="margin-top:6px">
    <button id="btn-mini-open" class="btn ghost" onclick={cmd.openMini}><Icon name="mini" size={14} /> Abrir mini ventana</button>
    <button id="btn-mini-reset-pos" class="btn ghost" onclick={cmd.resetMiniPos}>Centrar de nuevo</button>
  </div>
  <div class="muted small">La posición de la mini ventana se guarda sola. Usa el control de ampliar para
    ampliar o reducir; clic derecho abre el menú para configurarla.</div>
</Card>

<Card title="Apariencia">
  <label class="fld">Transparencia del cristal:
    <input id="cfg-alpha" type="range" min="10" max="60" step="2"
           value={Math.round(app.uiAlpha * 100)} oninput={alphaInput}>
    <span class="muted small">{Math.round(app.uiAlpha * 100)} % (solo interfaz; no cambia ninguna lectura)</span>
  </label>
  <label class="fld"><input id="cfg-immersive" type="checkbox" checked={!!app.immersive}
    onchange={() => { app.immersive = !app.immersive; saveUiPrefs(); }}> Modo inmersivo al abrir (la interfaz se aparta; atajo: F)</label>
  <div class="muted small">Las líneas de referencia son decorativas y no representan mediciones. La transparencia
    real la dibuja Windows 11; el modo inmersivo oculta los controles laterales para dar más espacio a los datos.</div>
</Card>

<Card title="Ajustes">
  <button id="btn-reset" class="btn ghost" onclick={resetAll}>Restablecer ajustes</button>
  <div class="muted small">Vuelve a los valores predeterminados.</div>
  <button id="btn-reload-ui" class="btn ghost" style="margin-top:8px" onclick={cmd.reloadUi}><Icon name="refresh" size={14} /> Recargar interfaz</button>
  <div class="muted small">Si la interfaz quedara en blanco o negra, recárgala sin cerrar la app.
    No cambia ningún ajuste ni ninguna lectura.</div>
  <button id="btn-logs" class="btn ghost" style="margin-top:8px" onclick={cmd.openLogs}><Icon name="folder" size={14} /> Abrir carpeta de registros</button>
</Card>

<Card title="Permisos">
  <Kv rows={[{ k: "Modo actual", v: app.snap?.meta?.isAdmin ? "Administrador (elevado)" : "Usuario estándar" }]} />
  <button id="btn-admin" class="btn ghost" onclick={restartAdmin}>Reiniciar como administrador</button>
  <div class="muted small">Algunos sensores y la captura de FPS requieren permisos elevados o pertenecer al grupo de Windows
    Performance Log Users. Si FPS no está disponible, reinicia TempPanel como administrador.</div>
</Card>

<Card title="Privacidad y archivos locales">
  <div class="muted">TempPanel funciona 100 % en local. No envía datos a Internet, no incluye analítica
    ni publicidad.<br>
    Archivos locales: <code>%AppData%\TempPanel\config.json</code> (ajustes) y
    <code>%AppData%\TempPanel\logs\</code> (errores).<br>
    El historial solo se guarda en disco si usas «Exportar CSV» o «Guardar registro de sesión»
    (CSV siempre en °C).</div>
</Card>

<Card title="Versión y dependencias">
  <Kv rows={verRows} />
  <div class="toolbar" style="margin-top:8px">
    <button id="btn-check-upd" class="btn ghost" onclick={cmd.checkUpdates}><Icon name="refresh" size={14} /> Buscar actualizaciones</button>
    {#if app.update.showDl}
      <button id="btn-dl-upd" class="btn" onclick={() => {
        if (confirm(`Se descargará TempPanel ${app.update.latest} y la aplicación se reiniciará para actualizarse. ¿Continuar?`))
          cmd.downloadUpdate(app.update.url, app.update.latest);
      }}><Icon name="download" size={14} /> Actualizar ahora</button>
    {/if}
    {#if app.update.showRetry}
      <button id="btn-retry-upd" class="btn" onclick={cmd.checkUpdates}><Icon name="refresh" size={14} /> Volver a buscar</button>
    {/if}
  </div>
  <div id="upd-status" class="muted small">{app.update.text}</div>
  <label class="fld"><input type="checkbox" id="cfg-auto-upd" bind:checked={app.cfg.autoCheckUpdates}
    onchange={() => cmd.setAutoUpdates(!!app.cfg.autoCheckUpdates)}> Actualizar automáticamente al abrir
    (la aplicación se reinicia cuando encuentra una versión nueva)</label>
</Card>
</div>
