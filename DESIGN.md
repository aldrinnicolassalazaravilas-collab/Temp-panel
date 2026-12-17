---
version: 1
slug: "temppanel"
product: "TempPanel"
updated: "2026-12-05"
---

## Overview

**Dirección: Cristal menta de monitoreo.** TempPanel usa un fondo aqua con degradado menta, superficies claras y translúcidas, bordes blancos suaves y acentos turquesa. La referencia visual inspira el acabado; el producto conserva su nombre, páginas, navegación, fuentes de hardware, controles nativos y lecturas reales.

La interfaz debe sentirse luminosa, técnica y fácil de leer. El vidrio enmarca la información sin competir con temperaturas, FPS, carga, batería ni procedencia.

## Colors

- Fondo: `#E0FAF5` con gradiente hacia `#52D2BD`.
- Vidrio y superficies: blanco translucido y menta `#E8FBF6`, `#D7F5EE`.
- Texto principal: teal profundo `#103D43`; secundario `#315E63` y `#527579`.
- Acción y selección: turquesa profundo `#076D65` a `#0B8174`, con texto blanco legible.
- Tendencia CPU: turquesa `#0AA995`; GPU: magenta `#D35294`.
- Estados: éxito `#168B70`, advertencia `#A66512`, crítico `#B83D50`.

## Typography

Exo variable se incluye localmente para marca y encabezados. Segoe UI mantiene legibles etiquetas, formularios y explicaciones. Las lecturas usan cifras tabulares, unidades cercanas al valor y notas de fuente cuando están disponibles.

## Layout

La barra sin marco conserva 44 px de alto y deja 150 px libres a la derecha para botones nativos. La barra lateral flotante mantiene todas las rutas. Resumen presenta CPU, GPU, FPS, RAM y batería primero; tendencias y disponibilidad después; origen y detalles al final. La mini ventana WPF permanece separada y configurable.

## Components

- Navegación: panel translúcido, iconos teal y selección en gradiente turquesa.
- Tarjetas: vidrio claro con borde blanco y radios entre 15 y 24 px.
- Métricas: valor destacado, unidad y procedencia real; ausencias como «—» o «No disponible».
- Gráficas: CPU turquesa, GPU magenta, ejes y etiquetas con contraste sobre el fondo claro.
- Formularios, chips, avisos y estados conservan foco visible y significado de color.
- Mini ventana: misma paleta, nombre TempPanel, selector de métrica y series configurables.

## Elevation

Usa desenfoque moderado, borde claro y sombra verde muy tenue para separar capas. Mantén la superficie principal despejada; no agregues paneles decorativos que parezcan lecturas.

## Motion

La composición de fondo es estática. Las transiciones de controles son breves y las lecturas no provocan animaciones repetidas. Respeta `prefers-reduced-motion` y el gobernador de rendimiento de Windows.

## Accessibility & constraints

Mantén contraste de texto y estados, navegación por teclado y contornos de foco visibles. Conserva todas las páginas y ajustes existentes, el título WPF `TempPanel — Monitor de hardware en tiempo real`, los IDs `win-min`, `win-max`, `win-close`, el título de 44 px y la reserva de 150 px. Las fuentes, iconos y bundle se sirven localmente, sin CDN. Un sensor ausente nunca se reemplaza por cero o una estimación.