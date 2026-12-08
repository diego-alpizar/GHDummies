# F4 · Rayos X + widget Process

**Dueño:** Diego · **Estado:** ✅ F4a hecha · F4b = trabajo futuro

## F4a (hecha)
- **Cursor sobre un cable**: se resalta con el color de su tipo y aparece una etiqueta en inglés: "312 points", "1 closed curve", "3 branches × 5", "1 domain: from 0.00 to 3.84", "N values: X inside (2) · Y outside (0)".
- **Miniaturas que viajan**: por el cable resaltado viaja un cuadrito con lo que realmente lleva (vista desde arriba), resumido (4×4). Con zoom crece y muestra más detalle y un texto. Velocidad constante, de la salida a la entrada.
- **Widget Process**: ventanita flotante (abajo a la derecha al empezar). Se mueve (también encima de las herramientas), cambia de tamaño, se contrae con "–". Muestra el modelo completo del cable/componente activo; flechas ‹ › recorren el script en orden y resaltan cada paso en el canvas.

| Archivo | Qué hace |
|---|---|
| `WireInspector.cs` | detecta el cable bajo el cursor, lo resalta y dibuja la etiqueta |
| `WireLabel.cs` | tipo, conteo y frase de un cable; colores por tipo (CLAUDE.md §6.3) |
| `WireThumbnail.cs` | miniatura abstracta de los datos (niveles: resumida, media, detallada, completa) |
| `WireParticles.cs` | anima las miniaturas por el cable |
| `ProcessOrder.cs` | orden topológico del script (desempate por X; sin Relays) |
| `ProcessWidget.cs` | qué está activo, pasos ‹ ›, resaltado en el canvas |
| `ProcessPanel.cs` | la ventanita flotante (dibujo, mover, tamaño, contraer) |

## F4b (trabajo futuro)
Modo "todo el flujo", lupa de emparejamiento, aviso de choque. Ver CLAUDE.md §2.

> Solo el dueño modifica esta carpeta (ver CLAUDE.md §3–4).
