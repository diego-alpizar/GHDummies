# Toolbar · Botones on/off de GHDummies

**Dueño:** Diego · **Estado:** ✅ botones hechos (falta conectar cada función)

- 4 botones toggle en la barra de herramientas del canvas de Grasshopper, con el logo del búho delante.
- Menú **GHDummies** en la barra de menús con las mismas 4 opciones, más "Turn all on" y "Turn all off".
- Los botones solo cambian los interruptores de `Core/GHDSettings.cs`. El estado se recuerda entre sesiones.
- Iconos: `ToolbarIcons.cs` usa los PNG de `Resources/Icons/` si existen; si no, dibuja unos provisionales.

Para conectar una función, ver CLAUDE.md §13.
