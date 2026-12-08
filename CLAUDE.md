# CLAUDE.md — GHDummies

Plugin de Grasshopper "for dummies" para la materia **Computational Design with Grasshopper** del Master in AI for Architecture and Business Innovation (IAAC Barcelona).
Equipo: **Diego y Álvaro**. Entrega final: **miércoles 9 de diciembre de 2026**.

---

## 1. Quiénes somos y cómo trabajar con nosotros

- Somos principiantes en C#: **nunca hemos programado en C#**. Explica cada paso en español, con frases cortas, y dinos exactamente qué comando correr y qué esperar ver.
- Entorno: **Windows**, **Rhino 8**, **VS Code** (no tenemos Visual Studio).
- Trabaja **por fases** (sección 6). No empieces la siguiente fase hasta que la actual compile y la hayamos probado en Grasshopper.
- Después de cada cambio: compila (`dotnet build`), corrige los errores tú mismo y dinos qué probar en Grasshopper.
- Código simple y comentado. Preferimos que funcione el miércoles a que sea elegante.
- GitHub: usar la cuenta **diego-alpizar** (no la cuenta Alpizr).
- **Nunca** subas la API key de Anthropic a git. Va en una variable de entorno o en un archivo local que esté en `.gitignore`.

### Modo de trabajo (decidido el 6 de diciembre)
- Trabajamos con la **extensión de Claude Code en VS Code**, con este `CLAUDE.md` en la raíz de la carpeta del proyecto.
- El chat de Claude del proyecto "COMPUTATIONAL DESIGN" se usa para planear, documentar y preparar la presentación. El código se hace aquí.
- Tenemos activado el modo que **acepta automáticamente los cambios de archivos**. Edita, crea archivos y compila sin pedir permiso en cada paso.
- **Pregunta antes** de: instalar software o paquetes (incluidos NuGet y el .NET SDK), borrar archivos o carpetas, hacer push a GitHub, o cualquier cosa fuera de la carpeta del proyecto (salvo copiar el `.gha` a la carpeta de Grasshopper).
- Pedimos **fases completas**, por ejemplo: "haz la fase 1 completa, compila hasta que no haya errores y dime qué probar". En cada fase:
  1. implementa todo lo de la fase,
  2. corre `dotnet build` y corrige los errores tú solo hasta que compile limpio,
  3. al terminar, danos una lista corta y numerada de **qué probar en Rhino/Grasshopper** y qué deberíamos ver,
  4. espera nuestro resultado antes de pasar a la siguiente fase.
- Haz un commit de git al cerrar cada fase que funcione, con un mensaje claro.
- **En los mensajes de commit NO agregues la línea `Co-Authored-By: Claude ...` ni ninguna otra atribución.** El autor de los commits es solo quien hace el commit (Diego o Álvaro).

### Trabajo en equipo (decidido el 8 de diciembre)
- **Diego** (este Claude): todo el código (`*.cs`, `GhBuddy.csproj`), `data/suggestions.json`, `CLAUDE.md`, `actualizar.bat`, README y presentación.
- **Álvaro** (su propio Claude, que lee `PARA_ALVARO.md`): solo `scripts/generate_clips.py`, `clips/` y `subir_clips.bat`. Tiene Rhino 9 (licencia de estudiante): genera clips allá, pero el plugin se prueba y se graba en el Rhino 8 de Diego.
- **No modifiques** `scripts/generate_clips.py` ni `clips/` sin que Diego lo pida explícitamente: son de Álvaro y causarías conflictos de git. Si ves algo que cambiar ahí, díselo a Diego para que se lo pase a Álvaro.
- Rama única: `master`. Remoto: `https://github.com/diego-alpizar/GHDummies`.
- **Antes de cualquier commit o push, haz `git pull`.** Álvaro sube clips durante el día.
- Cuando Álvaro sube clips, Diego hace doble clic en `actualizar.bat` (cierra Rhino → `git pull` → `dotnet build`). El build copia `clips/` y `data/` junto al `.gha`.
- Si Álvaro propone un param nuevo con su clip, agrégalo a `data/suggestions.json` (con sus sugerencias de `in` y `out`) cuando Diego lo pida.

### Lo que hacemos nosotros (Claude no puede hacerlo solo)
- Instalar el .NET SDK si Windows pide permisos de administrador.
- Reiniciar Rhino, probar en Grasshopper (pasar el cursor, hacer clic) y reportarte lo que vemos, con capturas si algo falla.
- Crear la API key en console.anthropic.com y guardarla en la variable de entorno `ANTHROPIC_API_KEY`. Si nos lo pides, te guiamos para configurarla.
- Correr en Rhino el script generador de clips cuando esté listo.

---

## 2. Qué hace el plugin (las 3 funciones)

### 2.1 Video-tooltips (lo más original: nadie lo tiene en Grasshopper)
- Pasas el cursor sobre un componente del canvas, o sobre uno de sus inputs u outputs. Después de unos 0.5 s aparece una **ventanita propia** junto al cursor que reproduce un clip corto (2–3 s, en loop) del resultado que obtienes.
- Cuando el cursor sale, la ventanita se cierra.
- El tooltip nativo de Grasshopper solo acepta texto o un bitmap fijo, así que la ventanita es un `Form` sin bordes hecho por nosotros.
- **Extra (solo si sobra tiempo):** lo mismo al pasar sobre los íconos de la barra de herramientas (ribbon). Si no llegamos, va a "límites" en la presentación.

### 2.2 Autocompletado con sugerencias semitransparentes (estilo Node Autocomplete de Dynamo)
- Al pasar el cursor sobre un input o un output aparecen de 2 a 3 componentes **sugeridos, dibujados semitransparentes** (con borde punteado y cables punteados) en el canvas.
- Al pasar el cursor sobre una sugerencia, la ventanita de 2.1 muestra **su clip**, para que sepas qué va a pasar antes de elegir.
- Al hacer clic en una sugerencia, el plugin **crea el componente real, lo coloca en esa posición y conecta el cable automáticamente**. Las demás sugerencias desaparecen.
- Las sugerencias salen de una **lista curada por nosotros** (`data/suggestions.json`), no de IA. Es una decisión de diseño: así son rápidas, gratis y predecibles.

### 2.3 Ayuda de errores con Claude
- Cuando un componente tiene un warning (naranja) o un error (rojo), el plugin dibuja un pequeño botón "?" junto a él.
- Al hacer clic, el plugin junta el contexto: el nombre del componente, los mensajes de error, qué está conectado a cada input, los tipos de dato y la estructura del árbol (paths y número de items). Con eso llama a la API de Claude y muestra la respuesta en un panel pequeño.
- La respuesta tiene que ser **específica al caso y muy corta**: máximo 2 o 3 líneas, del tipo "qué pasa" y "cómo arreglarlo". Ejemplo: "Tus curvas vienen en ramas separadas. Pon un Flatten en el input C."
- Solo se llama a la API al hacer clic, nunca de forma automática, para no gastar créditos.

---

## 3. Alcance del MVP

**Componentes cubiertos: pestaña Params → Geometry + Primitive.** Empezamos con 6:

| Param | Clip del componente | Sugerencias de output (destinos, también necesitan clip) |
|---|---|---|
| Point | puntos referenciados en Rhino | Line, Polyline, Voronoi |
| Curve | curvas referenciadas | Loft, Divide Curve, Extrude |
| Surface | superficie referenciada | Divide Surface, Offset Surface, Mesh Surface |
| Mesh | malla referenciada | Weld Mesh / Mesh Edges, Smooth Mesh, Deconstruct Mesh |
| Number | número / slider | Series, Range, Multiplication |
| Integer | entero / slider | Series, Range, Random |

(La lista de destinos es un borrador: se ajusta en `suggestions.json`.)

Los Params guardan datos, no transforman nada. Por eso sus sugerencias de output apuntan a componentes que sí hacen algo. Las sugerencias de input apuntan a lo que normalmente alimenta a ese param, por ejemplo Number ← Number Slider.

La ayuda de errores (2.3) funciona con **cualquier** componente, no solo con los Params.

---

## 4. Arquitectura

```
GhBuddy/
├─ GhBuddy.csproj
├─ GhBuddyInfo.cs            // GH_AssemblyInfo (nombre, autor, versión)
├─ Loader.cs                 // GH_AssemblyPriority: se engancha al canvas al cargar Grasshopper
├─ Hover/
│  └─ HoverTracker.cs        // MouseMove del canvas → ¿componente, input, output o sugerencia?
├─ Preview/
│  ├─ ClipPopup.cs           // Form sin bordes que reproduce el clip
│  └─ ClipLibrary.cs         // mapea "Curve", "Curve:out:C", etc. a la carpeta de frames
├─ Suggest/
│  ├─ SuggestionData.cs      // lee data/suggestions.json
│  ├─ SuggestionController.cs // dibuja las sugerencias semitransparentes, hover → clip, clic → GhostPlacer
│  └─ GhostPlacer.cs         // al hacer clic: crea el componente, lo coloca y conecta (AddSource)
├─ Errors/
│  ├─ ErrorContext.cs        // junta mensajes, conexiones, tipos y estructura del árbol
│  ├─ ClaudeClient.cs        // HttpClient → API de Anthropic
│  └─ ErrorPanel.cs          // botón "?" y panel con la respuesta
├─ data/
│  └─ suggestions.json
└─ clips/
   └─ <clave>/frame_000.png … // secuencias de PNG, una carpeta por clip
```

### APIs de Grasshopper clave (verifica las firmas en el SDK)
- Engancharse al cargar: una clase que herede de `GH_AssemblyPriority` y use `Grasshopper.Instances.CanvasCreated` o `Instances.ActiveCanvas`.
- Cursor: el evento `GH_Canvas.MouseMove`. Para convertir coordenadas se usa `canvas.Viewport.UnprojectPoint(e.Location)`, y para encontrar el objeto bajo el cursor, `document.FindObject(...)` / `FindAttribute(...)`. Los inputs y outputs se identifican con `IGH_Param.Attributes.Bounds` (o `InputGrip` / `OutputGrip`).
- Dibujo encima del canvas: el evento `GH_Canvas.CanvasPostPaintObjects`, con `Graphics` y alpha para la semitransparencia.
- Clic sobre una sugerencia: `GH_Canvas.MouseDown`. Hay que consumir el evento para que Grasshopper no lo procese.
- Crear y conectar: `Instances.ComponentServer.EmitObject(guid)` o el constructor del componente, `doc.AddObject(obj, false)`, fijar `obj.Attributes.Pivot`, `targetInput.AddSource(sourceOutput)` y luego `doc.NewSolution(false)`. Registrar un undo si es fácil.
- Errores: `IGH_ActiveObject.RuntimeMessageLevel` y `RuntimeMessages(GH_RuntimeMessageLevel.Error/Warning)`. Para los datos: `param.VolatileData` (`PathCount`, `DataCount`, tipos).

### Ventanita de clips
- Grasshopper 1 en Windows es WinForms, así que se usa un `Form` sin bordes (`FormBorderStyle.None`, `ShowInTaskbar = false`, que no robe el foco: `ShowWithoutActivation`).
- Los clips son **secuencias de PNG** que se reproducen con un `Timer` (~12–15 fps). Así no dependemos de librerías de GIF y la calidad es mejor.
- Tamaño de la ventanita: unos 240×160 px.

### Llamada a Claude
- `POST https://api.anthropic.com/v1/messages` con los headers `x-api-key`, `anthropic-version: 2023-06-01` y `content-type: application/json`.
- Modelo: uno rápido y barato (familia Haiku). Verifica el string actual del modelo en https://docs.claude.com antes de fijarlo.
- `max_tokens` ≈ 200.
- System prompt: "Eres un tutor de Grasshopper para principiantes. Responde en el idioma del usuario, en máximo 3 líneas: qué está mal y la acción concreta para arreglarlo (componente a agregar o conexión a cambiar). Nada de teoría."
- API key: se lee de la variable de entorno `ANTHROPIC_API_KEY`. Si no existe, se muestra un mensaje claro de "configura tu API key" en lugar de fallar.
- La llamada va en un hilo aparte (async) para no congelar Grasshopper.

---

## 5. Compilar y probar (sin Visual Studio)

1. Instalar el **.NET SDK** (versión LTS actual) desde https://dotnet.microsoft.com.
2. Instalar las plantillas de McNeel: `dotnet new install Rhino.Templates`.
3. Crear el proyecto con la plantilla de Grasshopper (`dotnet new grasshopper ...`). Revisa las opciones con `dotnet new grasshopper --help`.
4. Compilar con `dotnet build`. Se genera un `.gha`.
5. Cargarlo en Grasshopper. Lo más simple: en Rhino, correr el comando `GrasshopperDeveloperSettings` y agregar la carpeta `bin/...` del proyecto. La alternativa es copiar el `.gha` a `%APPDATA%\Grasshopper\Libraries`. Si Windows lo bloquea, clic derecho → Propiedades → Desbloquear.
6. Hay que reiniciar Rhino para cargar una versión nueva del `.gha`.

---

## 6. Plan por fases

| Fase | Entregable | Cuándo |
|---|---|---|
| 0 | Plugin vacío que carga y escribe "GHDummies cargado" en la línea de comandos de Rhino | Domingo en la noche |
| 1 | `HoverTracker`: muestra en pantalla qué hay bajo el cursor (componente, input u output) | Lunes |
| 2 | `ClipPopup` + `ClipLibrary` + script generador de clips (sección 7) | Lunes |
| 3 | Sugerencias semitransparentes, con clip al pasar el cursor y conexión automática al hacer clic | Martes |
| 4 | Botón "?" + llamada a Claude + panel con la respuesta | Martes |
| 5 | README / documentación, video de demo, presentación | Martes en la noche y miércoles en la mañana |

**Si se acaba el tiempo, se recorta en este orden:** videos en la barra de herramientas → sugerencias de input (dejar solo las de output) → número de params cubiertos.

---

## 7. Clips: los generamos nosotros

No se usan videos de internet: tienen derechos de autor y además el repo será público. Los clips se generan con un **script de Python dentro de Rhino 8** que:
1. crea o anima la geometría de cada caso (por ejemplo, 3 curvas que aparecen y luego el loft),
2. captura el viewport cuadro por cuadro con `ViewCapture` de RhinoCommon a PNG de 240×160 px,
3. guarda los frames en `clips/<clave>/frame_000.png ...`.

Fondo y estilo de vista uniformes en todos los clips (vista Perspective, modo Shaded o Arctic, fondo claro).

---

## 8. Límites (para la presentación)

- Solo cubre los componentes curados (Params → Geometry/Primitive en el MVP), no todo Grasshopper.
- La ayuda de errores necesita internet y una API key de Anthropic, y cada consulta tiene un pequeño costo.
- Las sugerencias vienen de una lista curada, no se aprenden del uso.
- Solo funciona en Windows con Rhino 8 / Grasshopper 1.
- (Si no se hace) no hay video-tooltips en la barra de herramientas.

---

## 9. Entregables finales (requisitos del profesor)

- [ ] Presentación: objetivos, arquitectura del sistema, límites, video de uso
- [ ] Link al repo de GitHub
- [ ] Documentación de la herramienta (README con instalación, uso y arquitectura)
- [ ] Video de la herramienta en uso

## 10. Referentes (estado del arte)
- **Dynamo – Node Autocomplete:** sugerencias desde un puerto que se conectan con un clic.
- **SmartHopper, Ant AI, gh-pilot:** asistentes de IA para Grasshopper, en formato chat o copiloto general.
- **Autodesk / Adobe:** tooltips con video.
- Nuestra propuesta: juntar las tres cosas en un solo plugin para principiantes, con video-tooltips (no existen en Grasshopper) y una ayuda de errores que se activa sobre el error concreto y responde en 2 o 3 líneas.
