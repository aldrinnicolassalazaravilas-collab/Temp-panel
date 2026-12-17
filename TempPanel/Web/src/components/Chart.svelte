<script>
  // Gráfica interactiva: se dibuja sola, se anima al abrirse, muestra una guía con
  // hora y valor exacto al pasar el ratón y se puede FIJAR un punto con un clic.
  import { onMount } from "svelte";
  import { hexA } from "../lib/format.js";
  import { traceSmooth, segments, timeLabel } from "../lib/chart.js";

  let {
    values = [], times = [], unit = "", color = "#0AA995", warn = null, crit = null,
    height = 180, animate = true
  } = $props();

  const PAD_X = 44, PAD_TOP = 12, PAD_BOTTOM = 27;

  let wrap = $state(null), canvas = $state(null);
  let w = $state(0), h = $state(0);
  let hover = $state(-1), pin = $state(-1);
  let keyboardActive = $state(false);
  let shown = $state(1);

  function scaleOf(vals, width, hgt) {
    const pts = (vals || []).filter((v) => v !== null && v !== undefined);
    if (pts.length < 2 || width <= 0) return null;
    let min = Math.min(...pts), max = Math.max(...pts);
    if (max - min < 1e-6) { max += 1; min -= 1; }
    const pad = (max - min) * 0.16; min -= pad; max += pad;
    const n = vals.length;
    const X = (i) => PAD_X + ((width - 2 * PAD_X) * i) / Math.max(1, n - 1);
    const Y = (v) => hgt - PAD_BOTTOM - (hgt - PAD_TOP - PAD_BOTTOM) * ((v - min) / (max - min));
    return { min, max, X, Y };
  }

  let geo = $derived.by(() => scaleOf(values, w, h));

  let tipInfo = $derived.by(() => {
    if (hover < 0 || !geo || !values || !values.length) return null;
    const v = values[hover];
    if (v === null || v === undefined) return null;
    return { x: geo.X(hover), y: geo.Y(v), text: `${timeLabel(times[hover])} · ${Number(v).toFixed(1)} ${unit}` };
  });

  let pinInfo = $derived.by(() => {
    if (pin < 0 || !geo || !values || !values.length) return null;
    const v = values[pin];
    if (v === null || v === undefined) return null;
    return { x: geo.X(pin), y: geo.Y(v), text: `Fijado · ${timeLabel(times[pin])} · ${Number(v).toFixed(1)} ${unit}` };
  });

  let latestText = $derived.by(() => {
    for (let i = (values?.length || 0) - 1; i >= 0; i--) {
      const v = values[i];
      if (v !== null && v !== undefined) {
        const time = timeLabel(times[i]);
        return `${Number(v).toFixed(1)} ${unit}${time ? ` a las ${time}` : ""}`;
      }
    }
    return "sin lectura disponible";
  });

  let announcement = $derived.by(() => {
    const i = pin >= 0 ? pin : keyboardActive ? hover : -1;
    if (i < 0 || i >= (values?.length || 0)) return "";
    const time = timeLabel(times[i]);
    const stamp = time ? `${time} · ` : "";
    const v = values[i];
    return v === null || v === undefined
      ? `${stamp}sin lectura disponible`
      : `${stamp}${Number(v).toFixed(1)} ${unit}`;
  });

  function resize() {
    if (!wrap || !canvas) return;
    const dpr = window.devicePixelRatio || 1;
    w = wrap.clientWidth;
    h = wrap.clientHeight;
    canvas.width = Math.max(1, Math.round(w * dpr));
    canvas.height = Math.max(1, Math.round(h * dpr));
  }

  $effect(() => {
    if (!wrap || !canvas) return;
    resize();
    const ro = new ResizeObserver(() => resize());
    ro.observe(wrap);
    return () => ro.disconnect();
  });

  onMount(() => {
    const reduce = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (!animate || reduce) { shown = 1; return; }
    shown = 0;
    const t0 = performance.now();
    let raf = 0;
    const step = (t) => {
      const k = Math.min(1, (t - t0) / 520);
      shown = k * k * (3 - 2 * k);
      if (k < 1) raf = requestAnimationFrame(step); else shown = 1;
    };
    raf = requestAnimationFrame(step);
    return () => cancelAnimationFrame(raf);
  });

  $effect(() => { draw(); });

  function draw() {
    if (!canvas || !w || !h) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;
    const dpr = window.devicePixelRatio || 1;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);

    const g = scaleOf(values, w, h);
    const col = color || "#0AA995";

    // Rejilla sutil (también en el estado vacío: la gráfica nunca parece rota)
    ctx.strokeStyle = "rgba(14,105,104,.14)";
    ctx.lineWidth = 1;
    for (let k = 0; k <= 3; k++) {
      const gy = PAD_TOP + (h - PAD_TOP - PAD_BOTTOM) * k / 3;
      ctx.beginPath(); ctx.moveTo(PAD_X, gy); ctx.lineTo(w - PAD_X, gy); ctx.stroke();
    }

    if (!g) {
      ctx.strokeStyle = "rgba(14,105,104,.24)";
      ctx.setLineDash([4, 7]);
      ctx.beginPath(); ctx.moveTo(PAD_X, h / 2); ctx.lineTo(w - PAD_X, h / 2); ctx.stroke();
      ctx.setLineDash([]);
      ctx.textAlign = "center";
      ctx.fillStyle = "#315E63";
      ctx.font = '12px "Segoe UI", system-ui, sans-serif';
      ctx.fillText("Recopilando lecturas reales…", w / 2, h / 2 - 4);
      ctx.fillStyle = "#527579";
      ctx.font = '10px "Segoe UI", system-ui, sans-serif';
      ctx.fillText("La serie aparecerá cuando el sensor publique dos lecturas", w / 2, h / 2 + 14);
      ctx.textAlign = "start";
      return;
    }

    // Ejes del registro: escala real del rango visible y horas locales observadas.
    ctx.fillStyle = "#527579";
    ctx.font = '9px "Segoe UI", system-ui, sans-serif';
    ctx.textAlign = "right";
    ctx.textBaseline = "middle";
    for (let k = 0; k <= 3; k++) {
      const value = g.max - ((g.max - g.min) * k) / 3;
      const y = PAD_TOP + (h - PAD_TOP - PAD_BOTTOM) * k / 3;
      ctx.fillText(value.toFixed(1), PAD_X - 7, y);
    }
    ctx.textBaseline = "alphabetic";
    const mark = (t) => {
      if (t === null || t === undefined) return "";
      const date = t instanceof Date ? t : new Date(t);
      return isNaN(date.getTime()) ? "" : date.toLocaleTimeString("es", { hour: "2-digit", minute: "2-digit" });
    };
    const middle = Math.floor(Math.max(0, times.length - 1) / 2);
    ctx.fillStyle = "#668587";
    ctx.textAlign = "left";
    ctx.fillText(mark(times[0]), PAD_X, h - 6);
    ctx.textAlign = "center";
    ctx.fillText(mark(times[middle]), w / 2, h - 6);
    ctx.textAlign = "right";
    ctx.fillText(mark(times[times.length - 1]), w - PAD_X, h - 6);
    ctx.textAlign = "start";

    // Umbrales informativos (discontinuos)
    [[warn, "rgba(166,101,18,.55)"], [crit, "rgba(184,61,80,.55)"]].forEach(([t, c2]) => {
      if (t !== null && t !== undefined && t > g.min && t < g.max) {
        ctx.strokeStyle = c2;
        ctx.setLineDash([5, 5]);
        ctx.beginPath(); ctx.moveTo(PAD_X, g.Y(t)); ctx.lineTo(w - PAD_X, g.Y(t)); ctx.stroke();
        ctx.setLineDash([]);
      }
    });

    // Revelado progresivo al abrir la página (respeta "reducir movimiento")
    const total = values.length;
    const n = shown >= 1 ? total : Math.max(2, Math.round(total * shown));
    const series = shown >= 1 ? values : values.slice(0, n);
    const segs = segments(series, g.X, g.Y);

    // Trazos finos: cada hueco permanece visible y no sugiere una lectura.
    segs.forEach((seg) => {
      if (seg.length < 2) return;
      ctx.beginPath(); traceSmooth(ctx, seg);
      ctx.strokeStyle = hexA(col, 0.18); ctx.lineWidth = 3.5;
      ctx.lineJoin = "round"; ctx.lineCap = "round"; ctx.stroke();
    });
    segs.forEach((seg) => {
      if (seg.length < 2) return;
      ctx.beginPath(); traceSmooth(ctx, seg);
      ctx.strokeStyle = col; ctx.lineWidth = 2.2;
      ctx.lineJoin = "round"; ctx.lineCap = "round"; ctx.stroke();
    });

    // Punto actual con halo: "dónde estamos ahora"
    const lastSeg = segs[segs.length - 1];
    if (lastSeg && lastSeg.length && shown >= 1) {
      const [lx, ly] = lastSeg[lastSeg.length - 1];
      ctx.beginPath(); ctx.arc(lx, ly, 6, 0, Math.PI * 2); ctx.fillStyle = hexA(col, 0.22); ctx.fill();
      ctx.beginPath(); ctx.arc(lx, ly, 3.2, 0, Math.PI * 2); ctx.fillStyle = col; ctx.fill();
    }

    // Guía del ratón y punto fijado (interactivo)
    const guide = (i, color2, dash) => {
      const v = values[i];
      if (v === null || v === undefined) return;
      const x = g.X(i), y = g.Y(v);
      ctx.strokeStyle = color2;
      ctx.lineWidth = 1;
      if (dash) ctx.setLineDash([4, 4]);
      ctx.beginPath(); ctx.moveTo(x, PAD_TOP * 0.6); ctx.lineTo(x, h - PAD_BOTTOM); ctx.stroke();
      ctx.setLineDash([]);
      ctx.beginPath(); ctx.arc(x, y, 4.2, 0, Math.PI * 2);
      ctx.fillStyle = color2; ctx.fill();
      ctx.beginPath(); ctx.arc(x, y, 8, 0, Math.PI * 2);
      ctx.strokeStyle = color2; ctx.lineWidth = 1.5; ctx.stroke();
    };
    if (pin >= 0) guide(pin, "rgba(7,143,128,.9)", false);
    if (hover >= 0 && hover !== pin) guide(hover, "rgba(8,91,87,.45)", true);
  }

  function onMove(e) {
    if (!wrap || !values || values.length < 2) return;
    keyboardActive = false;
    const r = wrap.getBoundingClientRect();
    const x = e.clientX - r.left;
    const i = Math.round(((x - PAD_X) / Math.max(1, r.width - 2 * PAD_X)) * (values.length - 1));
    hover = Math.max(0, Math.min(values.length - 1, i));
  }
  function onLeave() { hover = -1; keyboardActive = false; }
  function onClick() { if (hover >= 0) { pin = pin === hover ? -1 : hover; keyboardActive = false; } }
  function onDblClick() { pin = -1; }

  // Accesible con teclado: ← → mueven la guía, Intro fija el punto, Esc lo quita.
  function onKey(e) {
    const n = values?.length || 0;
    if (!n) return;
    const k = e.key;
    if (k === "ArrowLeft" || k === "ArrowRight") {
      e.preventDefault();
      keyboardActive = true;
      const base = hover < 0 ? n - 1 : hover + (k === "ArrowRight" ? 1 : -1);
      hover = Math.max(0, Math.min(n - 1, base));
    } else if (k === "Enter" || k === " ") {
      e.preventDefault();
      if (hover >= 0) { pin = pin === hover ? -1 : hover; keyboardActive = true; }
    } else if (k === "Escape") {
      pin = -1;
      keyboardActive = true;
    }
  }
</script>

<!-- La gráfica es interactiva a propósito (guía, punto fijado y flechas del teclado). -->
<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<div class="chartwrap" bind:this={wrap} style="height:{height}px" role="group" tabindex="0"
     aria-label="Gráfica interactiva de {unit || 'valores'}. Última lectura: {latestText}. Usa las flechas para recorrer puntos; Intro fija uno y Escape lo quita."
     onmousemove={onMove} onmouseleave={onLeave} onclick={onClick} ondblclick={onDblClick}
     onkeydown={onKey}>
  <canvas bind:this={canvas} aria-hidden="true"></canvas>
  <span class="sr-only" role="status" aria-live="polite" aria-atomic="true">{announcement}</span>
  {#if tipInfo}
    <div class="chart-tip" aria-hidden="true" style="left:{tipInfo.x}px;top:{tipInfo.y}px">{tipInfo.text}</div>
  {/if}
  {#if pinInfo}
    <div class="chart-pin" aria-hidden="true" style="left:{pinInfo.x}px;top:{pinInfo.y}px;transform:translate(-50%,10px)">{pinInfo.text}</div>
  {/if}
</div>
