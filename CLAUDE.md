# CLAUDE.md — GHDummies

Plugin de Grasshopper "for dummies" para la materia **Computational Design with Grasshopper** del Master in AI for Architecture and Business Innovation (IAAC Barcelona).
Equipo: **Diego y Álvaro**. Entrega final: **miércoles 9 de diciembre de 2026**.
Repo: `https://github.com/diego-alpizar/GHDummies` (rama única `master`).

> Este archivo lo leen **dos** Claude: el de Diego y el de Álvaro (que además lee `PARA_ALVARO.md`). Antes de tocar un archivo, revisa en la sección 3 **de quién es**.

---

## 1. Quiénes somos y cómo trabajar con nosotros

- Somos principiantes en C#: **nunca hemos programado en C#**. Explica cada paso en español, con frases cortas, y dinos exactamente qué comando correr y qué esperar ver.
- Entorno: **Windows**, **VS Code** con la extensión de Claude Code. Diego tiene **Rhino 8**. Álvaro tiene **Rhino 9 (estudiante)**; para compilar y probar el plugin necesita también **Rhino 8** (la evaluación gratuita de 90 días se instala junto a Rhino 9).
- Código simple y comentado. Preferimos que funcione el miércoles a que sea elegante.
- GitHub: cuenta **diego-alpizar** (no la cuenta Alpizr).
- **Nunca** subas la API key de Anthropic a git. Va en la variable de entorno `ANTHROPIC_API_KEY`.

### Modo de trabajo
- Está activado el modo que **acepta automáticamente los cambios de archivos**: edita, crea archivos y compila sin pedir permiso en cada paso.
- **Pregunta antes** de: instalar software o paquetes (NuGet, .NET SDK, etc.), borrar archivos o carpetas, hacer push a GitHub, o tocar algo fuera de la carpeta del proyecto (salvo copiar el `.gha` a la carpeta de Grasshopper).
- Trabajamos por **función completa**: "haz la función F3 completa, compila hasta que no haya errores y dime qué probar". En cada función:
  1. implementa todo,
  2. corre `dotnet build` y corrige los errores tú solo hasta que compile limpio,
  3. danos una lista corta y numerada de **qué probar en Rhino/Grasshopper** y qué deberíamos ver,
  4. espera nuestro resultado antes de seguir.
- **Antes de cualquier commit o push: `git pull`.** Los dos subimos cosas durante el día.
- Commit al cerrar cada parte que funcione, con un mensaje claro.
- **En los mensajes de commit NO agregues la línea `Co-Authored-By: Claude ...` ni ninguna otra atribución.** El autor es solo quien hace el commit.

### Lo que hacemos nosotros (Claude no puede hacerlo solo)
- Instalar el .NET SDK o Rhino si Windows pide permisos de administrador.
- Reiniciar Rhino, probar en Grasshopper y reportarte lo que vemos, con capturas si algo falla.
- Crear la API key en console.anthropic.com y guardarla en `ANTHROPIC_API_KEY`.
- Correr en Rhino el script generador de clips.

---

## 2. Las 5 funciones

| # | Función | Dueño | Estado |
|---|---|---|---|
| F1 | Video-tooltips | Diego | ✅ hecha |
| F2 | Autocompletado semitransparente | Diego | ✅ hecha |
| F3 | Ayuda de errores con Claude | Diego | ⏸ pospuesta: al final, solo si sobra tiempo (puede quedar fuera) |
| F4 | Rayos X + widget "Proceso" | Diego | ✅ F4a hecha (F4b = trabajo futuro) |
| F5 | Ventana "Secuencia" | Álvaro | ⏳ hoy |
| — | Clips (estilo gráfico nuevo, sección 6) | Álvaro | ⏳ hoy, **primero** |

### F1 · Video-tooltips ✅
Pasas el cursor sobre un componente, o sobre un input u output, y tras ~0.5 s aparece una ventanita propia (`Form` sin bordes) que reproduce el clip del componente en loop. Los clips son secuencias de PNG en `clips/<Nombre>/`.

### F2 · Autocompletado semitransparente ✅
Al pasar el cursor sobre un input u output aparecen 2–3 componentes sugeridos, semitransparentes, con cables punteados. Al pasar sobre una sugerencia se ve su clip; con clic se crea el componente y se conecta solo. Las sugerencias salen de `data/suggestions.json` (lista curada, no IA).

### F3 · Ayuda de errores con Claude ⏳
- Cuando un componente tiene warning (naranja) o error (rojo), se dibuja un botón **"?"** junto a él.
- Al hacer clic se junta el contexto (nombre del componente, mensajes, qué está conectado a cada input, tipos de dato, estructura del árbol: paths y número de items), se llama a la API de Claude y la respuesta se muestra en un panel pequeño.
- Respuesta **específica y corta**: máximo 2–3 líneas, del tipo "qué pasa" y "cómo arreglarlo". Ejemplo: "Tus curvas vienen en ramas separadas. Pon un Flatten en el input C."
- Solo se llama a la API al hacer clic, nunca sola.
- Extra si sobra tiempo: **"Arreglar con un clic"**. Claude devuelve también un JSON con la acción (por ejemplo `{"add":"Flatten","input":"C"}`); el plugin la muestra como sugerencia semitransparente de F2 y con clic la aplica (reutiliza `GhostPlacer`).

### F4 · Rayos X + widget "Proceso" ⏳
> **Textos en pantalla en inglés** (etiquetas, widget): "312 points", "3 branches × 5", "1 domain: from a to b", "1 closed curve". Los comentarios del código siguen en español.
>
> **Cómo quedó F4a (hecha):** `WireInspector` (cable bajo el cursor + etiqueta) · `WireLabel` (tipo y conteo) · `WireThumbnail` + `WireParticles` (por el cable viaja una **miniatura real** de lo que lleva, resumida en 4×4, con zoom semántico: más zoom = más grande y más detalle + texto; velocidad constante, de la salida a la entrada) · `ProcessOrder` (orden topológico) · `ProcessWidget` + `ProcessPanel`: el widget "Process" es una **ventanita flotante propia** (no un `GH_Widget`, para poder moverla también encima de las barras de herramientas). Se mueve, cambia de tamaño, se contrae a un circulito, muestra el modelo **completo** y las flechas ‹ › resaltan cada paso en el canvas.

Objetivo: **ver qué fluye por cada cable**. Hoy Grasshopper solo dibuja los cables como línea sencilla, doble o punteada.

**F4a — nivel básico (para mañana):**
1. **Al pasar el cursor sobre un cable**, se resalta y aparece una etiqueta con **qué lleva y cuántos**: "312 puntos", "1 curva", "218 números", "1 dominio: de 0.00 a 3.84", "15 ramas × 1". Si es un árbol: "3 ramas × 5". Si el dato es un solo número o dominio, se muestra el valor.
   - El tipo y el conteo salen de `param.VolatileData` (`PathCount`, `DataCount` y el tipo de cada item: `GH_Point`, `GH_Curve`, `GH_Number`, `GH_Integer`, `GH_Interval`, `GH_Box`, `GH_Circle`, `GH_Brep`, `GH_Mesh`, `GH_Boolean`, `GH_String`, etc.). En español: puntos, curvas, números, enteros, dominios, cajas, círculos, sólidos, mallas, booleanos, textos.
   - **Partículas por tipo** que viajan por el cable resaltado: punto = bolita, curva = trazo ondulado, número = etiqueta pequeña con valor, dominio = "[a,b]", caja = cuadrado, círculo = anillo. Un color por tipo (sección 6.3).
2. **Widget "Proceso"**: una mini vista fija en la **esquina inferior derecha del canvas**, como los widgets nativos de Grasshopper (brújula, Markov). Busca la clase base en el SDK (`Grasshopper.GUI.Widgets`, por ejemplo `GH_Widget` / `GH_CanvasWidget_FixedObject`) y verifica las firmas.
   - Muestra, vista desde arriba, la **geometría del cable/componente activo** (el último sobre el que pasaste el cursor o seleccionaste).
   - Abajo a la derecha, **dos flechas minimalistas ‹ ›** para recorrer el script paso a paso en el orden en que Grasshopper lo calcula (orden topológico de izquierda a derecha). Al avanzar se resalta el componente correspondiente en el canvas.
   - Muy minimalista: sin bordes pesados, un número de paso pequeño ("3/16") a la izquierda de las flechas.
   - Se puede **contraer** (queda solo un icono pequeño en la esquina) y volver a expandir con un clic.

**F4b — nivel completo (trabajo futuro; va a la presentación):**
- **Miniaturas**: por el cable viaja un dibujo abstracto de lo que lleva (la mitad de la forma, la figura completa, la rejilla, el patrón...).
- **Modo "todo el flujo"**: todos los cables a la vez, coloreados por tipo y con su miniatura.
- **Lupa de emparejamiento**: en componentes con 2+ entradas, muestra qué dato se junta con cuál (longest list, graft = todos con todos).
- **Aviso de choque**: carriles en naranja donde se juntan estructuras que no encajan.

### F5 · Ventana "Secuencia" ⏳ (Álvaro)
- Una **ventana flotante** (movible, se puede cerrar y reabrir con un botón) con una **fila de mini-ventanas**, una por cada componente del script, **en el orden del script** (orden topológico de izquierda a derecha).
- Cada mini-ventana reproduce el **clip** de su componente (usa `ClipLibrary.Find(nombre)` de F1, sin modificarlo) y muestra el nombre del componente debajo.
- **Al seleccionar un componente en el canvas, su mini-ventana se resalta** (borde azul) y la fila hace scroll hasta ella.
- Clic en una mini-ventana: selecciona ese componente en el canvas y centra la vista en él.
- Componentes sin clip: se muestran con el placeholder de `ClipLibrary` (o se omiten con una opción).
- Si hay muchos componentes, la fila hace scroll horizontal. Tamaño de cada mini-ventana: unos 120×80 px.
- Posición por defecto: **abajo a la izquierda**, para no chocar con el widget Proceso de F4 (abajo a la derecha).

---

## 3. Estructura de carpetas y dueños

```
GHDummies/
├─ CLAUDE.md                 ← este archivo (Diego)
├─ PARA_ALVARO.md            ← guía de Álvaro (Diego la escribe, Álvaro la lee)
├─ GHDummies.csproj            ← Diego
├─ actualizar.bat            ← Diego: git pull + dotnet build
├─ subir_clips.bat           ← Álvaro: sube solo sus carpetas
│
├─ Core/                     ← Diego. Compartido: los demás lo USAN, no lo modifican
│  ├─ GHDSettings.cs         // interruptores on/off de las 4 funciones (§13)
│  ├─ Loader.cs              // engancha todas las funciones al canvas
│  ├─ GHDummiesInfo.cs         // nombre, autores, versión
│  └─ HoverTracker.cs        // qué hay bajo el cursor (evento HoverChanged)
│
├─ Resources/Icons/         ← Diego: PNG finales de logo y botones
├─ Features/
│  ├─ F1_VideoTooltips/      ← Diego ✅  (ClipLibrary, ClipPopup, PreviewController)
│  ├─ F2_Autocomplete/       ← Diego ✅  (SuggestionData, SuggestionController, GhostPlacer)
│  ├─ F3_ErrorHelp/          ← Diego ⏳  (ErrorContext, ClaudeClient, ErrorPanel)
│  ├─ F4_XRay/               ← Diego ⏳  (WireInspector, WireLabel, ProcessWidget)
│  ├─ Toolbar/               ← Diego ✅ (botones on/off + menú GHDummies)
│  └─ F5_Sequence/           ← Álvaro ⏳ (SequenceWindow, SequenceOrder)
│
├─ data/suggestions.json     ← Diego (Álvaro propone cambios por WhatsApp)
├─ scripts/generate_clips.py ← Álvaro
├─ clips/<Nombre>/frame_*.png← Álvaro
└─ docs/                     ← README, imágenes y presentación (Diego arma, Álvaro aporta visuales)
```

**Nombre del proyecto: GHDummies** (repo, carpeta, `.csproj`, `.gha` y namespaces). Namespaces actuales: `GHDummies`, `GHDummies.Hover`, `GHDummies.Preview`, `GHDummies.Suggest`. Las funciones nuevas usan `GHDummies.ErrorHelp`, `GHDummies.XRay` y `GHDummies.Sequence`.

## 4. Reglas para no solaparnos

1. **Cada quien toca solo sus carpetas** (tabla de arriba). Si necesitas algo de una carpeta ajena, **no la edites**: escribe la nota para que la persona dueña lo pida a su Claude.
2. **`Core/Loader.cs` solo lo edita Diego.** Cada función expone un método estático `Attach(GH_Canvas canvas)`. Cuando F5 esté lista, Álvaro le pide a Diego que agregue la línea `SequenceWindow.Attach(canvas);` (o Diego la agrega después de hacer pull).
3. **F5 usa `ClipLibrary` y `HoverTracker` sin modificarlos.** Si les falta algo (por ejemplo, un evento de "componente seleccionado"), se pide a Diego.
4. Posiciones en pantalla para que no se tapen: **widget Proceso (F4) abajo a la derecha · ventana Secuencia (F5) abajo a la izquierda · ventanita de clips (F1) junto al cursor.**
5. `git pull` antes de empezar y antes de cada commit. Álvaro sube con `subir_clips.bat`; Diego actualiza con `actualizar.bat`.
6. Nunca `git add .`, `git add -A` ni `git push --force`.

---

## 5. Arquitectura técnica (verifica las firmas en el SDK)

- **Cargar:** `Core/Loader.cs` hereda de `GH_AssemblyPriority`, se engancha con `Instances.CanvasCreated` / `Instances.ActiveCanvas` y llama al `Attach(canvas)` de cada función.
- **Cursor:** `GH_Canvas.MouseMove` → `canvas.Viewport.UnprojectPoint(e.Location)` → `document.FindObject(...)` / atributos. Inputs y outputs con `IGH_Param.Attributes.Bounds` / `InputGrip` / `OutputGrip`.
- **Cables (F4):** un cable va de `source` (un `IGH_Param` de salida) a `target` (un `IGH_Param` de entrada, en `target.Sources`). Para saber si el cursor está sobre un cable, se muestrea la curva Bézier entre `source.Attributes.OutputGrip` y `target.Attributes.InputGrip` y se mide la distancia (umbral ~6 px en pantalla).
- **Dibujar encima del canvas:** `GH_Canvas.CanvasPostPaintObjects` (o `CanvasPostPaintWires` para dibujar sobre los cables), con `Graphics` y alpha.
- **Clic:** `GH_Canvas.MouseDown`; consumir el evento cuando sea nuestro.
- **Crear y conectar (F2, F3 extra):** `Instances.ComponentServer.EmitObject(guid)` → `doc.AddObject(obj, false)` → `obj.Attributes.Pivot` → `target.AddSource(source)` → `doc.NewSolution(false)`, con undo.
- **Errores (F3):** `IGH_ActiveObject.RuntimeMessageLevel` y `RuntimeMessages(GH_RuntimeMessageLevel.Error/Warning)`; datos con `param.VolatileData`.
- **Orden del script (F4 flechas y F5):** orden topológico de los objetos del documento según sus conexiones (`Sources` / `Recipients`), desempatando por posición X en el canvas.
- **Selección (F5):** `GH_Document.ObjectsSelected` / revisar `obj.Attributes.Selected`; centrar la vista con `canvas.Viewport` (por ejemplo `Viewport.Focus` / `ZoomToBounds`, verificar).
- **Ventanas propias (F1, F5):** WinForms `Form` sin bordes (`FormBorderStyle.None`, `ShowInTaskbar = false`, `ShowWithoutActivation`), clips reproducidos con un `Timer` a 12 fps.
- **Claude (F3):** `POST https://api.anthropic.com/v1/messages`, headers `x-api-key`, `anthropic-version: 2023-06-01`, `content-type: application/json`. Modelo rápido y barato (familia Haiku): verifica el string actual en https://docs.claude.com. `max_tokens` ≈ 200. System prompt: "Eres un tutor de Grasshopper para principiantes. Responde en el idioma del usuario, en máximo 3 líneas: qué está mal y la acción concreta para arreglarlo (componente a agregar o conexión a cambiar). Nada de teoría." Llamada async; si no hay `ANTHROPIC_API_KEY`, mensaje claro en vez de fallar.

---

## 6. Estilo gráfico de los clips (TODOS los clips llevan este diseño)

Imagen de referencia: `docs/estilo_clips_referencia.png`. Estilo **isométrico limpio, claro y "de cristal"**: fondo blanco, cuadrícula fina en el piso y el objeto principal como un **cubo azul translúcido**.

### 6.1 Escena
- **Fondo:** blanco con un leve tinte azul, `RGB(246, 248, 252)`.
- **Cuadrícula en el piso (z = 0):** líneas finas `RGB(214, 222, 236)` cada 1 unidad y líneas mayores un poco más marcadas `RGB(190, 202, 224)` cada 5. Opcional: puntitos o pequeños nodos en algunas intersecciones.
- **Cámara:** vista **axonométrica / isométrica** (~35° de elevación, ~45° de giro), igual en todos los clips. Para clips de números se permite una vista frontal, con el mismo fondo y cuadrícula.
- **Luz suave**, sin sombras duras ni reflejos fuertes.

### 6.2 Objetos
- **Objeto principal / resultado:** **azul translúcido** `RGB(47, 107, 255)` con ~55–65 % de opacidad y aristas un poco más oscuras `RGB(30, 80, 220)` (como el cubo de la referencia).
- **Entradas / contexto:** blanco o gris muy claro, sólido y mate, `RGB(235, 238, 244)`, con aristas `RGB(200, 208, 222)` (como las plataformas y la caja blanca).
- **Curvas y líneas:** tubos finos azul sólido `RGB(47, 107, 255)`; las de contexto en gris claro.
- **Puntos:** esferas pequeñas azules.
- Regla de enseñanza: **lo que entra = blanco/gris · lo que produce el componente = azul translúcido.**

### 6.3 Colores por tipo de dato (para F4: etiquetas y partículas)
puntos `#7F77DD` · curvas `#D85A30` · números `#1D9E75` · patrón `#BA7517` · dominio `#D4537E` · caja `#888780` · círculos `#EF9F27`.

### 6.4 Formato
- 240×160 px, **24 cuadros a 12 fps** (2 s, loop), la animación termina al 75 % y se queda quieta.
- Carpeta `clips/<Nombre exacto del componente>/frame_000.png … frame_023.png`.
- Se generan con `scripts/generate_clips.py` en Rhino (materiales con transparencia + un modo de vista que la soporte, por ejemplo Rendered o un modo propio; verifica que `ViewCapture` respete la transparencia).
- **Primero los 15 clips de la demo (§12.1).** Después se regeneran los 26 restantes (22 actuales + Construct Point, Number Slider, Plane Surface; Circle ya está en la demo).

---

## 7. Compilar y probar

1. **.NET SDK** (versión LTS actual) desde https://dotnet.microsoft.com.
2. Compilar con `dotnet build` (o doble clic en `actualizar.bat`, que primero hace `git pull`). Genera `bin\Debug\net8.0-windows\GHDummies.gha` y copia `clips/` y `data/` junto a él.
3. Cargar en Grasshopper: comando `GrasshopperDeveloperSettings` en Rhino 8 → agregar la carpeta `bin\Debug\net8.0-windows`. Si Windows bloquea el archivo: clic derecho → Propiedades → Desbloquear.
4. **Cierra Rhino antes de compilar** (el `.gha` queda bloqueado mientras Rhino está abierto) y reinícialo para cargar la versión nueva.
5. El `.csproj` usa las DLLs de `C:\Program Files\Rhino 8`. Si Rhino 8 está en otra ruta: `dotnet build -p:RhinoDir="C:\ruta\Rhino 8"`.

---

## 8. Plan y prioridades (martes 8 → miércoles 9)

| Cuándo | Diego | Álvaro |
|---|---|---|
| Martes tarde | F4a (Rayos X básico + widget Proceso) · sugerencias de la demo (§12.2) | **Clips de la demo (§12.1)** con el estilo nuevo |
| Martes noche | README · F3 (errores con Claude) **solo si sobra tiempo** | F5 (ventana Secuencia) |
| Martes noche | Graba las tomas del video con la demo (§12.6) | Edita el video · visuales · regenera los 26 clips restantes |
| Miércoles mañana | Integración (agrega `SequenceWindow.Attach`), ensayo, push final | Revisión de clips y video |

**Si se acaba el tiempo, se recorta en este orden:** F4b (ya es trabajo futuro) → videos en la barra de herramientas (ya recortado) → F3 (pospuesta; si no entra, queda como trabajo futuro en la presentación y se quita la toma 3 del video) → widget Proceso → F5 (queda como mockup en la presentación) → sugerencias de input de F2.

---

## 9. Límites (para la presentación)
- Solo cubre los componentes curados (Params → Geometry/Primitive + sus sugerencias), no todo Grasshopper.
- F3 necesita internet y una API key de Anthropic; cada consulta tiene un pequeño costo.
- Las sugerencias de F2 son una lista curada; no se aprenden del uso.
- Probado en Windows con Rhino 8 / Grasshopper 1. Rhino 9 (que usa .NET 10) no está probado.
- No hay video-tooltips en la barra de herramientas.
- F4b (miniaturas, todo el flujo, lupa de emparejamiento) es trabajo futuro.

## 10. Entregables (requisitos del profesor)
- [ ] Presentación: objetivos, arquitectura del sistema, límites, video de uso
- [ ] Link al repo de GitHub
- [ ] Documentación (README con instalación, uso, arquitectura y límites; modelo: el README de Termite, https://github.com/iaac-maai/Termite — logo + frase centrados, GIF arriba, "cómo funciona en N pasos" con un GIF por paso, la definición .gh, diagramas mermaid de arquitectura, límites, instalación, estructura del repo, tabla de entregables y equipo; todas las imágenes son del plugin real)
- [ ] Video de la herramienta en uso

## 11. Referentes (estado del arte)
- **Dynamo – Node Autocomplete**: sugerencias desde un puerto que se conectan con un clic (→ F2).
- **SmartHopper, Ant AI, gh-pilot**: asistentes de IA para Grasshopper en formato chat o copiloto (→ F3 se distingue porque se activa sobre el error concreto y responde en 2–3 líneas).
- **Autodesk / Adobe**: tooltips con video (→ F1; no existen en Grasshopper).
- **GHPick**: selección inversa desde el viewport (ya existe; no lo hacemos).
- Mensaje clave: *"Juntamos en un solo plugin para principiantes lo que hoy existe por separado, y agregamos formas nuevas de ver los datos (Rayos X) y el proceso (Secuencia)."*

---

## 12. Demo oficial: definición "Mirror + círculos" (para presentación, demo y video)

**Todo lo que se muestre se hace con esta definición.** El archivo va en `docs/demo/demo_circulos.gh`, con los puntos del componente **Point internalizados** (clic derecho → Internalise data) para que abra sin `.3dm`.

Flujo: `Point → Nurbs Curve → Mirror → Join Curves → Bounding Box → Box Corners → Distance (ancho y alto) → Hexagonal (P con Flatten) → Point In Curve → Cull Pattern → Curve Closest Point → Bounds → Remap Numbers → Graph Mapper → Circle` (+ dos Relay).
Resultado: círculos en rejilla hexagonal dentro de la forma, grandes al centro y chicos en el borde.

### 12.1 Clips que necesita la demo (Álvaro, PRIORIDAD sobre los demás)
Point · Nurbs Curve · Mirror · Join Curves · Bounding Box · Box Corners · Distance · Hexagonal · Point In Curve · Cull Pattern · Curve Closest Point · Bounds · Remap Numbers · Graph Mapper · Circle.
(15 clips con el estilo de la sección 6. **Verificar el nombre exacto** de cada componente en Grasshopper; el nombre de la carpeta debe coincidir.) Los 26 clips actuales se regeneran después.

### 12.2 Sugerencias para F2 en `data/suggestions.json` (Diego)
Para que la demo se pueda construir "sugerencia por sugerencia":

| Desde (salida) | Sugerir |
|---|---|
| Point | Nurbs Curve, Line, PolyLine |
| Nurbs Curve | Mirror, Join Curves |
| Mirror | Join Curves |
| Join Curves | Bounding Box, Point In Curve, Curve Closest Point |
| Bounding Box | Box Corners |
| Box Corners | Distance |
| Distance | Hexagonal |
| Hexagonal (P) | Point In Curve, Cull Pattern |
| Point In Curve (R) | Cull Pattern |
| Cull Pattern | Curve Closest Point, Circle |
| Curve Closest Point (D) | Bounds, Remap Numbers |
| Bounds | Remap Numbers |
| Remap Numbers | Graph Mapper |
| Graph Mapper | Circle |

Si un componente tiene varias salidas (Hexagonal, Point In Curve, Curve Closest Point), permite claves por salida, por ejemplo `"Hexagonal:P"`, sin romper las claves actuales.

### 12.3 Escenarios de error para F3 (verificar el mensaje exacto en Grasshopper)
1. **Forma sin cerrar:** conectar la salida de Mirror (sin Join) a Point In Curve o a Curve Closest Point → warning o error → el "?" de Claude debe sugerir **Join Curves** antes.
2. **Remap sin dominio:** desconectar Bounds de Remap Numbers (o conectar las distancias directo a Graph Mapper) → valores fuera de 0–1 → Claude explica que hay que **normalizar con Bounds + Remap**.

### 12.4 Momentos de F4 (Rayos X) en la demo
- Cable Join → Bounding Box: "1 curva cerrada".
- Cable Hexagonal → Point In Curve: "N puntos", y **con y sin el Flatten** (↓): sin Flatten se ve "X ramas × Y" y por qué Bounds/Remap trabajan rama por rama.
- Cable Point In Curve → Cull Pattern: "N valores: 0 = afuera · 2 = adentro".
- Cable Bounds → Remap: "1 dominio: de a a b".
- Widget Proceso con ‹ › recorriendo toda la definición, de los puntos a los círculos.

### 12.5 F5 en la demo
La ventana Secuencia muestra los 15 componentes en orden con sus clips; al seleccionar Cull Pattern se resalta su mini-ventana.

### 12.6 Guion del video (60–90 s)
1. Canvas vacío → Point → pasar el cursor: su clip (F1).
2. Construir la cadena con sugerencias semitransparentes: Nurbs Curve → Mirror → Join Curves… (F2, acelerado).
3. Error 12.3-1 → "?" → Claude: "usa Join Curves" → se arregla (F3).
4. Rayos X en 3–4 cables + Flatten on/off + widget Proceso con flechas (F4).
5. Ventana Secuencia con todos los clips; seleccionar un componente y se resalta (F5).
6. Resultado final en Rhino + nombre del plugin + link al repo.

---

## 13. Botones on/off de GHDummies (decidido el 8 de diciembre)

**F3 (Claude para errores) queda fuera del proyecto.** Quedan 4 funciones, cada una con un botón que se prende y apaga:

| Función | Nombre en inglés | `Feature` | Icono provisional | PNG final |
|---|---|---|---|---|
| F1 | Clip Preview | `Feature.ClipPreview` | burbuja con ▶ | `Resources/Icons/ClipPreview.png` |
| F2 | Smart Connect | `Feature.SmartConnect` | componente → cable punteado → fantasma | `Resources/Icons/SmartConnect.png` |
| F4 | Wire X-Ray | `Feature.WireXRay` | cable con datos y marco de escaneo | `Resources/Icons/WireXRay.png` |
| F5 | Sequence | `Feature.Sequence` | tira de película de 3 cuadros | `Resources/Icons/Sequence.png` |
| Logo | GHDummies | — | búho | `Resources/Icons/Logo.png` |

- **Dónde aparecen:** 4 botones toggle en la **barra de herramientas del canvas** (abrir, guardar, zoom…), con el búho delante, más un **menú "GHDummies"** en la barra de menús (con "Turn all on/off"). La cinta de pestañas de Grasshopper solo acepta componentes, por eso no van ahí.
- **Archivos (Diego):** `Core/GHDSettings.cs` (interruptores compartidos, se recuerdan entre sesiones) y `Features/Toolbar/` (`ToolbarButtons.cs`, `ToolbarIcons.cs`).
- Por defecto: F1, F2 y F4 prendidas; F5 apagada (para no tapar el canvas).
- Todos los textos visibles del plugin van **en inglés**.

### 13.1 Cómo conectar una función a su botón (2 líneas)
```csharp
// 1) Al inicio de cada evento de la función (MouseMove, Paint, Tick...):
if (!GHDSettings.IsOn(Feature.WireXRay)) return;

// 2) En su Attach(canvas): limpiar cuando la apagan (ocultar ventanas, borrar dibujos):
GHDSettings.Changed += (f, on) => { if (f == Feature.WireXRay && !on) { /* ocultar / limpiar */ canvas.Refresh(); } };
```
- **F5 Sequence (Álvaro):** en `SequenceWindow.Attach`, mostrar la ventana solo si `GHDSettings.IsOn(Feature.Sequence)` y mostrar u ocultar en `GHDSettings.Changed`. No hace falta tocar nada fuera de `Features/F5_Sequence/`.
- **F1, F2 y F4 (carpetas de Diego):** misma receta en `PreviewController`, `SuggestionController` y `WireInspector`, `WireParticles` y `ProcessWidget`. Si las conecta Álvaro, avisar antes a Diego para no editar los mismos archivos a la vez.
- `GHDSettings` y los botones **no se modifican** al conectar; solo se usan.
