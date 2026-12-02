<script>
  import { app, setPage } from "../lib/state.svelte.js";
  const groups = [
    {
      title: "MONITOR",
      items: [
        { page: "resumen", icon: "▤", label: "Resumen", key: "1" },
        { page: "cpu", icon: "◉", label: "CPU", key: "2" },
        { page: "gpu", icon: "▣", label: "GPU", key: "3" },
        { page: "ram", icon: "▦", label: "Memoria RAM", key: "4" },
        { page: "bateria", icon: "⬢", label: "Batería", key: "5" },
        { page: "refrigeracion", icon: "❄", label: "Refrigeración", key: "6" }
      ]
    },
    {
      title: "DATOS",
      items: [
        { page: "sensores", icon: "☰", label: "Todos los sensores", key: "7" },
        { page: "historial", icon: "◔", label: "Historial", key: "8" }
      ]
    },
    {
      title: "SISTEMA",
      items: [
        { page: "ayuda", icon: "?", label: "Ayuda", key: "9" },
        { page: "config", icon: "⚙", label: "Configuración", key: "0" }
      ]
    }
  ];

  let os = $derived(app.cfg.os || {});
  let osLabel = $derived(os.name ? `${os.name}${os.build ? " · " + os.build : ""}` : "Windows");
</script>

<aside id="sidebar">
  <nav id="nav">
    {#each groups as group (group.title)}
      <div class="nav-group">
        <div class="nav-group-title">{group.title}</div>
        {#each group.items as it (it.page)}
          <button class="nav-btn" class:active={app.page === it.page} data-page={it.page}
                  onclick={() => setPage(it.page)} title="{it.label} ({it.key})"
                  aria-label="{it.label}">
            <i>{it.icon}</i><span class="nav-label">{it.label}</span>
            <span class="nav-key">{it.key}</span>
          </button>
        {/each}
      </div>
    {/each}
  </nav>

  <div class="side-meta">
    <div class="side-meta-row">
      <span class="side-os-dot"></span>
      <span class="side-os" title={osLabel}>{osLabel}</span>
    </div>
    <div class="side-meta-row side-hotkey">
      <span class="kbd">Ctrl</span><span class="kbd">Alt</span><span class="kbd">T</span>
      <span class="side-hint">mostrar u ocultar</span>
    </div>
    <div class="side-version">v{app.cfg.version}<span class="side-dot">·</span>{app.cfg.glass ? "cristal" : "sólido"}</div>
  </div>

  <div class="side-footer">
    <div id="conn-dot" class="conn {app.conn.cls}" title="Estado de conexión"></div>
    <span id="conn-text">{app.conn.text}</span>
  </div>
</aside>
