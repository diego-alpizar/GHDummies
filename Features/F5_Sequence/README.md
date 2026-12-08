# F5 · Sequence

**Dueño:** Álvaro · **Estado:** ✅ Hecha

Ventana pegada a Process con una fila de clips. Al hacer clic en un componente muestra los clips desde el paso 1 hasta ese componente (mismo orden que Process).

- El botón **Sequence** de la barra la prende y la apaga (`GHDSettings`). La barra vertical la abre y la cierra.
- Mide lo mismo de alto que Process, crece en proporción y nunca se sale de Grasshopper.
- Cursor sobre un clip: resalta su componente en el canvas. Clic: va a él.
- Usa los clips `clips/Demo.<Nombre>`; si no hay, el clip genérico `clips/<Nombre>`.

Archivo: `SequenceWindow.cs` (expone `Attach(GH_Canvas)`).

> Solo el dueño modifica esta carpeta (ver CLAUDE.md §3–4).
