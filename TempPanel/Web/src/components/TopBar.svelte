<script>
  import { app, TITLES, cmd, togglePause, toggleImmersive, PERF_LABELS } from "../lib/state.svelte.js";
  import { degT, tempClass } from "../lib/format.js";
  import Icon from "./Icon.svelte";

  let s = $derived(app.snap);
  let cpuT = $derived(s?.cpu?.packageTemp ?? null);
  let gpuT = $derived(s?.gpu?.temp ?? null);
  let ram = $derived(s?.memory?.percentUsed ?? null);
  let bat = $derived(s?.battery?.present ? (s.battery.percent ?? null) : null);
  let fps = $derived(s?.frameRate?.framesPerSecond ?? null);
  let rate = $derived((app.cfg.effectiveMs || app.cfg.refreshMs || 2000) / 1000);
  let batCls = $derived(bat == null ? "" : bat <= 15 ? "crit-t" : bat <= 35 ? "warn-t" : "ok-t");
</script>

<header id="topbar">
  <div class="tb-head">
    <h1 id="page-title">{TITLES[app.page] || ""}</h1>
    <div id="last-read" class="muted">
      {app.lastRead}<span class="dot-sep">·</span>cada {rate} s
    </div>
  </div>

  {#if s}
    <div id="quick-stats" class="quick-stats" aria-label="Resumen rápido de sensores">
      <div class="qs" title="Temperatura del paquete de CPU">
        <span class="qs-k">CPU</span>
        <span class="qs-v {tempClass(cpuT, app.cfg.cpuWarnTemp, app.cfg.cpuCritTemp)}">
          {cpuT != null ? degT(cpuT, app.cfg.unit) : "—"}
        </span>
      </div>
      <div class="qs" title="Temperatura de GPU">
        <span class="qs-k">GPU</span>
        <span class="qs-v {tempClass(gpuT, app.cfg.gpuWarnTemp, app.cfg.gpuCritTemp)}">
          {gpuT != null ? degT(gpuT, app.cfg.unit) : "—"}
        </span>
      </div>
      <div class="qs" title="Memoria RAM en uso">
        <span class="qs-k">RAM</span>
        <span class="qs-v {ram != null && ram >= 90 ? 'warn-t' : ''}">
          {ram != null ? ram.toFixed(0) + " %" : "—"}
        </span>
      </div>
      <div class="qs qs-fps" title={s.frameRate?.processName ? `FPS · ${s.frameRate.processName}` : "Fotogramas por segundo"}>
        <span class="qs-k">FPS</span>
        <span class="qs-v accent">{fps != null ? Math.round(fps) : "—"}</span>
      </div>
      {#if s.battery?.present}
        <div class="qs" title={s.battery.status || "Batería"}>
          <span class="qs-k">BAT</span>
          <span class="qs-v {batCls}">{bat != null ? bat.toFixed(0) + " %" : "—"}</span>
        </div>
      {/if}
    </div>
  {/if}

  <div class="top-actions">
    {#if app.cfg.perf && app.cfg.perf !== "normal"}
      <span id="perf-chip" class="alert info"
            title="TempPanel reduce la actividad mientras no lo miras (segundo plano, pantalla completa o ahorro de energía). Se puede desactivar en Configuración → Integración con Windows.">
        {PERF_LABELS[app.cfg.perf] || app.cfg.perf}
      </span>
    {/if}
    <span id="health-dot" class="health {app.health}" title="Estado general"></span>
    {#if app.alertCls}
      <span id="alert-banner" class="alert {app.alertCls}">{app.alertText}</span>
    {/if}
    <button id="btn-immersive" class="btn ghost icon-btn" class:on={app.immersive}
            title="Modo inmersivo (F): oculta los controles laterales para ampliar la vista"
            onclick={toggleImmersive} aria-label="Modo inmersivo">
      <Icon name="immersive" size={14} /><span class="btn-label">Inmersivo</span>
    </button>
    <button id="btn-mini" class="btn ghost icon-btn" title="Mini ventana siempre visible (M)"
            onclick={cmd.openMini} aria-label="Abrir mini ventana">
      <Icon name="mini" size={14} /><span class="btn-label">Mini</span>
    </button>
    <button id="btn-pause" class="btn ghost icon-btn" class:on={app.paused}
            title="Congela gráficas e historial; los sensores siguen midiendo (P)"
            onclick={togglePause} aria-label={app.paused ? "Reanudar" : "Pausar"}>
      <Icon name={app.paused ? "play" : "pause"} size={14} /><span class="btn-label">{app.paused ? "Reanudar" : "Pausar"}</span>
    </button>
    <button id="btn-snapshot" class="btn ghost icon-btn" title="Pedir una lectura ahora (R)"
            onclick={cmd.getSnapshot} aria-label="Actualizar lectura">
      <Icon name="refresh" size={14} /><span class="btn-label">Actualizar</span>
    </button>
  </div>
</header>
