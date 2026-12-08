# Pendientes — GHDummies (entrega: miércoles 9 de diciembre de 2026)

Actualizado: martes 8 de diciembre, 16:10.

## Diego — ahora
- [ ] Guardar la definición de la demo en `docs\demo\demo_circulos.gh`. Antes: en el componente **Point**, clic derecho → **Internalise data**.
- [ ] Subir todo desde la terminal de VS Code:
  ```
  cd C:\Users\diego\Documents\GHDummies
  git add docs/demo/demo_circulos.gh
  git commit -m "Demo: archivo de la definicion"
  git push
  ```
  (Si todavía no tienes el `.gh`, haz solo `git push`. Sube la reorganización y la demo oficial.)
- [ ] Avisar a Álvaro: `git pull` (o clonar) y decirle a su Claude: *"Read PARA_ALVARO.md and CLAUDE.md. I'm Álvaro. Let's start with my Task 1."*
- [ ] Abrir Rhino 8 y comprobar que el plugin sigue funcionando igual después de la reorganización. Ya se verificó que compila: 0 errores.

## Diego — hoy (en Claude Code)
- [x] F4a completa: Rayos X de cables (etiqueta + miniaturas que viajan) y widget Process flotante.
- [ ] Agregar las sugerencias de la demo a `data/suggestions.json` (CLAUDE.md §12.2).
- [ ] Cuando Álvaro termine F5: agregar `SequenceWindow.Attach(canvas);` en `Core/Loader.cs`.
- [ ] README en `docs/` (modelo: README de Termite).
- [ ] Grabar las tomas del video con la demo (guion en CLAUDE.md §12.6) y pasárselas a Álvaro.
- [ ] **Al final, solo si sobra tiempo:** F3 (errores con Claude). Necesita la API key en console.anthropic.com → variable `ANTHROPIC_API_KEY`. Si no entra, queda como trabajo futuro.

## Álvaro — hoy
- [ ] Clips con el estilo nuevo: **primero los 15 de la demo** (PARA_ALVARO.md §5).
- [ ] F5: ventana Secuencia en `Features/F5_Sequence/` (necesita Rhino 8 de evaluación y el .NET SDK).
- [ ] Editar el video y preparar los visuales de la presentación.
- [ ] Subir siempre con `subir_clips.bat` y avisar a Diego por WhatsApp.

## Miércoles en la mañana
- [ ] Integración: Diego hace `actualizar.bat`, prueba todo con la demo.
- [ ] Ensayo de la presentación (objetivos, arquitectura, límites, video).
- [ ] Push final y entrega: presentación, link al repo, documentación, video.

## Comandos útiles
- Actualizar y compilar (Diego): cerrar Rhino → doble clic en `actualizar.bat`.
- Subir cambios (Álvaro): doble clic en `subir_clips.bat`.
- Si `git push` dice "rejected": `git pull` y luego `git push`.
- Nunca: `git add .`, `git add -A`, `git push --force`, ni subir la API key.
