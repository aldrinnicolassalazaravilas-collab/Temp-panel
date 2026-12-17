<script>
  import { app, cmd, copySummary, seriesOf, timesOf } from "../lib/state.svelte.js";
  import Chart from "../components/Chart.svelte";
  import Stats from "../components/Stats.svelte";
  import Icon from "../components/Icon.svelte";
  import { degT, txt, nf, tempClass, tempColor, isNil } from "../lib/format.js";

  let s = $derived(app.snap);
  let unit = $derived(app.cfg.unit);
  const convertTemps = (values) => unit === "F"
    ? values.map((value) => isNil(value) ? null : value * 9 / 5 + 32)
    : values;

  let cpuSeries = $derived(convertTemps(seriesOf("cpuTemp", 300)));
  let gpuSeries = $derived(convertTemps(seriesOf("gpuTemp", 300)));
  let cpuTimes = $derived(timesOf(300));
  let gpuTimes = $derived(timesOf(300));
  let cpuTemp = $derived(s?.cpu?.packageTemp ?? null);
  let gpuTemp = $derived(s?.gpu?.temp ?? null);
  let fps = $derived(s?.frameRate?.framesPerSecond ?? null);
  let ram = $derived(s?.memory?.percentUsed ?? null);
  let battery = $derived(s?.battery?.present ? (s.battery.percent ?? null) : null);

  let sources = $derived.by(() => {
    if (!s) return [];
    return [
      { key: "CPU", name: txt(s.cpu.packageTempSource || "Temperatura del paquete"), value: degT(cpuTemp, unit), ok: cpuTemp != null },
      { key: "GPU", name: txt(s.gpu.tempSource || s.gpu.name || "Temperatura y actividad"), value: degT(gpuTemp, unit), ok: gpuTemp != null },
      { key: "FPS", name: s.frameRate.processName ? `Proceso · ${txt(s.frameRate.processName)}` : txt(s.frameRate.status), value: fps != null ? `${Math.round(fps)} FPS` : "—", ok: fps != null },
      { key: "RAM", name: txt(s.memory.source || "Memoria física"), value: ram != null ? `${ram.toFixed(1)} %` : "—", ok: ram != null },
      { key: "Batería", name: s.battery.present ? txt(s.battery.status || "Estado de Windows") : "Este equipo no expone batería", value: battery != null ? `${battery.toFixed(1)} %` : "—", ok: battery != null }
    ];
  });

  let details = $derived.by(() => {
    if (!s) return [];
    return [
      { name: "Carga del procesador", value: s.cpu.totalLoad != null ? `${s.cpu.totalLoad.toFixed(1)} %` : "No disponible", source: s.cpu.coresLogical ? `${s.cpu.coresLogical} hilos lógicos` : "CPU" },
      { name: "Carga gráfica", value: s.gpu.load != null ? `${s.gpu.load.toFixed(1)} %` : "No disponible", source: txt(s.gpu.name || "GPU") },
      { name: "Frecuencia gráfica", value: s.gpu.clock != null ? `${Math.round(s.gpu.clock)} MHz` : "No disponible", source: s.gpu.memoryUsedMb != null ? `${Math.round(s.gpu.memoryUsedMb)} MB de memoria gráfica` : "Frecuencia publicada por el controlador" },
      { name: "Memoria en uso", value: s.memory.usedMb != null && s.memory.totalMb != null ? `${nf(Math.round(s.memory.usedMb))} / ${nf(Math.round(s.memory.totalMb))} MB` : "No disponible", source: txt(s.memory.source || "Memoria física") },
      { name: "Autonomía", value: s.battery.present && s.battery.remainingMinutes != null ? `${Math.round(s.battery.remainingMinutes)} min` : "No disponible", source: s.battery.present ? "Estimación de Windows" : "Sin batería detectada" },
      { name: "Sesión de TempPanel", value: txt(s.meta?.appUptime), source: s.meta?.lastReadLocal ? `Última lectura · ${txt(s.meta.lastReadLocal)}` : "Hora local del equipo" }
    ];
  });

  const currentTempColor = (value, warn, crit) => tempColor(value, warn, crit);
</script>

{#if s}
  <div class="atlas-intro">
    <div>
      <h2>Lecturas del equipo</h2>
      <p>Una vista para rendimiento, batería y diagnóstico. Cada lectura conserva la fuente que realmente la publica.</p>
    </div>
    <div class="atlas-actions">
      <button id="btn-copy" class="btn ghost" title="Copiar resumen en texto" onclick={copySummary}>
        <Icon name="copy" size={14} /> Copiar lectura
      </button>
      <button id="btn-mini-open" class="btn atlas-primary" title="Abrir mini ventana siempre visible" onclick={cmd.openMini}>
        <Icon name="mini" size={15} /> Abrir mini ventana
      </button>
    </div>
  </div>

  <section class="atlas-readings" aria-label="Lecturas actuales">
    <div class="atlas-measure">
      <span class="measure-name">CPU · temperatura</span>
      <strong class="measure-value {tempClass(cpuTemp, app.cfg.cpuWarnTemp, app.cfg.cpuCritTemp)}">{degT(cpuTemp, unit)}</strong>
      <span class="measure-note">{txt(s.cpu.packageTempSource || "Paquete del procesador")}</span>
    </div>
    <div class="atlas-measure">
      <span class="measure-name">GPU · temperatura</span>
      <strong class="measure-value {tempClass(gpuTemp, app.cfg.gpuWarnTemp, app.cfg.gpuCritTemp)}">{degT(gpuTemp, unit)}</strong>
      <span class="measure-note">{s.gpu.name ? txt(s.gpu.name) : "Sensor del equipo"}</span>
    </div>
    <div class="atlas-measure measure-fps">
      <span class="measure-name">Fotogramas por segundo</span>
      <strong class="measure-value accent">{fps != null ? Math.round(fps) : "—"}<small>FPS</small></strong>
      <span class="measure-note">{s.frameRate.processName ? txt(s.frameRate.processName) : txt(s.frameRate.status)}</span>
    </div>
    <div class="atlas-measure">
      <span class="measure-name">Memoria RAM</span>
      <strong class="measure-value {ram != null && ram >= 90 ? 'warn-t' : ''}">{ram != null ? `${ram.toFixed(1)} %` : "—"}</strong>
      <span class="measure-note">{s.memory.usedMb != null ? `${nf(Math.round(s.memory.usedMb))} MB en uso` : "Sin lectura de memoria"}</span>
    </div>
    <div class="atlas-measure">
      <span class="measure-name">Batería</span>
      <strong class="measure-value {battery != null && battery <= 15 ? 'crit-t' : battery != null && battery <= 35 ? 'warn-t' : 'ok-t'}">
        {s.battery.present && battery != null ? `${battery.toFixed(1)} %` : "—"}
      </strong>
      <span class="measure-note">{s.battery.present ? txt(s.battery.status || "Nivel reportado por el sistema") : "Sin batería detectada"}</span>
    </div>
  </section>

  <div class="atlas-workspace">
    <section class="atlas-trends" aria-label="Tendencia reciente">
      <div class="atlas-section-head">
        <h3>Registro de temperatura</h3>
        <span>Últimos cinco minutos</span>
      </div>
      <div class="atlas-chart-grid">
        <article class="atlas-chart-block">
          <div class="atlas-chart-title">
            <span><i class="atlas-swatch cpu-swatch"></i> Paquete CPU</span>
            <strong class="{tempClass(cpuTemp, app.cfg.cpuWarnTemp, app.cfg.cpuCritTemp)}">{degT(cpuTemp, unit)}</strong>
          </div>
          <Chart values={cpuSeries} times={cpuTimes} unit={unit === "F" ? "°F" : "°C"}
                 color={currentTempColor(cpuTemp, app.cfg.cpuWarnTemp, app.cfg.cpuCritTemp)}
                 warn={unit === "F" ? app.cfg.cpuWarnTemp * 9 / 5 + 32 : app.cfg.cpuWarnTemp}
                 crit={unit === "F" ? app.cfg.cpuCritTemp * 9 / 5 + 32 : app.cfg.cpuCritTemp}
                 height={154} animate={false} />
          <Stats values={cpuSeries} unit={unit === "F" ? "°F" : "°C"} />
        </article>
        <article class="atlas-chart-block">
          <div class="atlas-chart-title">
            <span><i class="atlas-swatch gpu-swatch"></i> Temperatura GPU</span>
            <strong class="{tempClass(gpuTemp, app.cfg.gpuWarnTemp, app.cfg.gpuCritTemp)}">{degT(gpuTemp, unit)}</strong>
          </div>
          <Chart values={gpuSeries} times={gpuTimes} unit={unit === "F" ? "°F" : "°C"}
                 color="#D35294"
                 warn={unit === "F" ? app.cfg.gpuWarnTemp * 9 / 5 + 32 : app.cfg.gpuWarnTemp}
                 crit={unit === "F" ? app.cfg.gpuCritTemp * 9 / 5 + 32 : app.cfg.gpuCritTemp}
                 height={154} animate={false} />
          <Stats values={gpuSeries} unit={unit === "F" ? "°F" : "°C"} />
        </article>
      </div>
    </section>

    <aside class="atlas-register" aria-label="Disponibilidad de sensores">
      <div class="atlas-section-head">
        <h3>Estado de las lecturas</h3>
        <span>{s.meta?.lastReadLocal ? txt(s.meta.lastReadLocal) : "En vivo"}</span>
      </div>
      <div class="register-list">
        {#each sources as item (item.key)}
          <div class="register-row">
            <span class="register-mark" class:active={item.ok}></span>
            <div class="register-copy">
              <strong>{item.key}</strong>
              <span title={item.name}>{item.name}</span>
            </div>
            <span class="register-value">{item.value}</span>
          </div>
        {/each}
      </div>
      <p class="register-foot">Una raya significa que la fuente no publicó una lectura en este momento.</p>
    </aside>
  </div>

  <section class="atlas-table-section">
    <div class="atlas-section-head">
      <h3>Detalle del sistema</h3>
      <span>Lecturas y origen disponible</span>
    </div>
    <div class="atlas-table-scroll">
      <table class="atlas-table">
        <thead><tr><th>Medición</th><th>Valor</th><th>Origen o contexto</th></tr></thead>
        <tbody>
          {#each details as row (row.name)}
            <tr><td>{row.name}</td><td>{row.value}</td><td>{row.source}</td></tr>
          {/each}
          <tr><td>Fotogramas por segundo</td><td>{fps != null ? `${Math.round(fps)} FPS` : "No disponible"}</td><td>{s.frameRate.processName ? txt(s.frameRate.processName) : txt(s.frameRate.status)}</td></tr>
        </tbody>
      </table>
    </div>
  </section>
{:else}
  <section class="atlas-empty" aria-live="polite">
    <span class="atlas-empty-mark" aria-hidden="true"></span>
    <h2>Esperando la primera lectura</h2>
    <p>La app nativa todavía no ha enviado datos. Revisa el estado de conexión en la parte inferior izquierda.</p>
  </section>
{/if}
