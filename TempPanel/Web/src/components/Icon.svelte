<script>
  let { name = "overview", size = 16, stroke = 1.7 } = $props();

  const paths = {
    brand: ["M12 2.8 21.2 12 12 21.2 2.8 12 12 2.8Z", "M12 7.1 16.9 12 12 16.9 7.1 12 12 7.1Z"],
    overview: ["M4 4.5h6v6H4z", "M14 4.5h6v6h-6z", "M4 14.5h6v6H4z", "M14 14.5h6v6h-6z"],
    cpu: ["M8 8h8v8H8z", "M9 2.8v3", "M15 2.8v3", "M9 18.2v3", "M15 18.2v3", "M2.8 9h3", "M2.8 15h3", "M18.2 9h3", "M18.2 15h3"],
    gpu: ["M4 5.5h16v13H4z", "M7 8.5h7v7H7z", "M17 9h1", "M17 12h1", "M17 15h1", "M8 2.8v2.7", "M16 2.8v2.7", "M8 18.5v2.7", "M16 18.5v2.7"],
    memory: ["M4 4.5h16v15H4z", "M8 8v8", "M12 8v8", "M16 8v8"],
    battery: ["M5 7h13v10H5z", "M19 10h2v4h-2", "M8 10v4", "M11 10v4", "M14 10v4"],
    cooling: ["M12 3v18", "M4.2 7.5l15.6 9", "M19.8 7.5l-15.6 9", "M9.4 4.5 12 7l2.6-2.5", "M9.4 19.5 12 17l2.6 2.5", "M4.5 10l3.4-.8-.8-3.4", "M19.5 14l-3.4.8.8 3.4", "M19.5 10l-3.4-.8.8-3.4", "M4.5 14l3.4.8-.8 3.4"],
    sensors: ["M4 5h16", "M4 12h16", "M4 19h16", "M8 3v4", "M15 10v4", "M11 17v4"],
    history: ["M4 5v5h5", "M5.2 9a7.5 7.5 0 1 1-.5 6", "M12 7v5l3 2"],
    help: ["M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18Z", "M9.7 9a2.4 2.4 0 1 1 4 1.8c-1.2.8-1.7 1.2-1.7 2.7", "M12 17.2h.01"],
    settings: ["M12 8.8a3.2 3.2 0 1 0 0 6.4 3.2 3.2 0 0 0 0-6.4Z", "M19 13.4a7.5 7.5 0 0 0 0-2.8l1.6-1.2-1.6-2.8-1.9.7a7.8 7.8 0 0 0-2.4-1.4L14.4 4h-4.8L9.3 5.9a7.8 7.8 0 0 0-2.4 1.4L5 6.6 3.4 9.4 5 10.6a7.5 7.5 0 0 0 0 2.8l-1.6 1.2L5 17.4l1.9-.7a7.8 7.8 0 0 0 2.4 1.4l.3 1.9h4.8l.3-1.9a7.8 7.8 0 0 0 2.4-1.4l1.9.7 1.6-2.8z"],
    palette: ["M12 3a9 9 0 1 0 0 18h1.5a2 2 0 0 0 0-4H13a1.5 1.5 0 0 1 0-3h2.5A5.5 5.5 0 0 0 12 3Z", "M7.5 10h.01", "M10 7.5h.01", "M15 8h.01", "M17 11.5h.01"],
    mini: ["M4 4.5h16v15H4z", "M7.5 8h9", "M7.5 11.5h5", "M7.5 15h7"],
    pause: ["M8 5v14", "M16 5v14"],
    play: ["m8 5 11 7-11 7z"],
    refresh: ["M20 11a8 8 0 0 0-14.6-3L4 10", "M4 5v5h5", "M4 13a8 8 0 0 0 14.6 3L20 14", "M20 19v-5h-5"],
    immersive: ["M4 8V4h4", "M16 4h4v4", "M20 16v4h-4", "M8 20H4v-4"],
    copy: ["M8 8h11v12H8z", "M5 16H4V4h11v1"],
    download: ["M12 3v12", "m7 10 5 5 5-5", "M4 18v3h16v-3"],
    folder: ["M3.5 6h6l2 2h9v11h-17z", "M3.5 9h17"],
    save: ["M5 3h12l4 4v14H3V3z", "M7 3v6h10V3", "M7 21v-7h10v7"],
    trash: ["M4 7h16", "M10 11v6", "M14 11v6", "M5 7l1 14h12l1-14", "M9 7V4h6v3", "M3 7h18"],
    sortUp: ["M12 19V5", "m6 11 6-6 6 6"],
    sortDown: ["M12 5v14", "m6 13 6 6 6-6"],
    maximize: ["M4 9V4h5", "M15 4h5v5", "M20 15v5h-5", "M9 20H4v-5"],
    restore: ["M8 8V4h12v12h-4", "M4 8h12v12H4z"],
    close: ["m6 6 12 12", "M18 6 6 18"],
    pin: ["m8 4 8 0", "m9 4 1 6-3 3h10l-3-3 1-6", "M12 13v7"]
  };
</script>

<svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor"
     stroke-width={stroke} stroke-linecap="round" stroke-linejoin="round"
     aria-hidden="true" focusable="false">
  {#each (paths[name] || paths.overview) as d (d)}<path {d} />{/each}
</svg>
