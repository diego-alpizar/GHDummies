# Contexto completo para Álvaro — GHDummies

> **Álvaro:** dale este archivo a tu Claude (Claude Code en VS Code) y dile:
> *"Read PARA_ALVARO.md and CLAUDE.md. I'm Álvaro. Let's start with my Task 1."*
>
> **Claude:** este documento te pone al día. Lo escribió el Claude que trabaja con Diego. Lee también `CLAUDE.md` (reglas comunes, las 5 funciones, carpetas, arquitectura y estilo gráfico). Álvaro es principiante en programación: explícale paso a paso y dile exactamente qué hacer y qué debería ver. **Responde en el idioma en que te escriba Álvaro.**

Actualizado: **martes 8 de diciembre de 2026, 16:10**. Entrega: **miércoles 9 de diciembre de 2026**.

---

## 1. El proyecto en 30 segundos
**GHDummies** es un plugin de Grasshopper para principiantes con **5 funciones** (detalle en `CLAUDE.md` §2):

| # | Función | Dueño | Estado |
|---|---|---|---|
| F1 | Video-tooltips: clip al pasar el cursor | Diego | ✅ |
| F2 | Autocompletado semitransparente con clip | Diego | ✅ |
| F3 | Ayuda de errores con Claude | Diego | ⏳ |
| F4 | Rayos X (qué fluye por cada cable) + widget Proceso | Diego | ⏳ |
| **F5** | **Ventana Secuencia** | **Álvaro** | ⏳ |
| — | **Clips con el estilo gráfico nuevo** | **Álvaro** | ⏳ primero |

## 2. Lo que te toca (en este orden)
1. **Tarea 1: clips con el estilo nuevo.** Rediseñar `scripts/generate_clips.py` y hacer **primero los 15 clips de la demo oficial** (`CLAUDE.md` §12.1). Después, regenerar los demás.
2. **Tarea 2: F5, la ventana Secuencia**, en `Features/F5_Sequence/`.
3. **Tarea 3: editar el video de demo** con las tomas que grabe Diego en su Rhino 8.
4. **Tarea 4** (si da tiempo): visuales para la presentación (cuadrícula de clips en GIF, capturas).

## 3. Tus carpetas (y solo esas)
| Puedes modificar | No toques (son de Diego) |
|---|---|
| `scripts/generate_clips.py` | `Core/` (Loader, HoverTracker, GHDummiesInfo) |
| `clips/` | `Features/F1_…`, `F2_…`, `F3_…`, `F4_…` |
| `Features/F5_Sequence/` | `data/suggestions.json`, `GHDummies.csproj`, `CLAUDE.md`, `actualizar.bat` |
| `subir_clips.bat` | |

Si necesitas algo de una carpeta de Diego (por ejemplo, agregar tu función al `Loader.cs` o un evento nuevo en `HoverTracker`), **no lo edites**: escríbele por WhatsApp qué necesitas. Para F5, Diego agregará la línea `SequenceWindow.Attach(canvas);` en `Core/Loader.cs`.

---

## 4. Preparación (una sola vez)

### Ya lo hizo Diego
- Te agregó como colaborador en GitHub (acepta la invitación en github.com/notifications).

### Lo que haces tú
1. **Git:** en la terminal de VS Code, `git --version`. Si no existe, instala Git for Windows (opciones por defecto) y reinicia VS Code.
2. **Clonar:**
   ```
   cd $HOME\Documents
   git clone https://github.com/diego-alpizar/GHDummies.git
   ```
   Si ya lo clonaste antes, entra a la carpeta y haz `git pull`.
3. **Tu nombre en git** (una vez): `git config --global user.name "Alvaro ..."` y `git config --global user.email "tu-correo-de-github"`.
4. **VS Code:** File → Open Folder → `Documents\GHDummies` → "Yes, I trust the authors". Claude Code con auto-aceptar cambios activado.
5. **Para F5 (programar y probar el plugin) necesitas:**
   - **Rhino 8**: instala la **evaluación gratuita de 90 días** de rhino3d.com. Se instala junto a tu Rhino 9 sin problema. El plugin está hecho para Rhino 8 y en Rhino 9 puede no cargar.
   - **.NET SDK** (versión LTS) de dotnet.microsoft.com.
   - Probar: cierra Rhino → `dotnet build` → abre Rhino 8 → comando `GrasshopperDeveloperSettings` → agrega la carpeta `bin\Debug\net8.0-windows` → abre Grasshopper.
   - Para los **clips** te basta tu Rhino 9 o el 8, el que prefieras.

### Rutina para no chocar con Diego
1. **Antes de empezar:** `git pull`.
2. Trabaja solo en tus carpetas (§3).
3. **Para subir:** doble clic en **`subir_clips.bat`**. Baja lo último de Diego, prepara **solo** `scripts/`, `clips/` y `Features/F5_Sequence/`, te pide una frase y sube. Si sale "ALGO SALIO MAL", copia el texto y pásaselo a Claude.
4. **Avísale a Diego por WhatsApp.** Él hace doble clic en `actualizar.bat`, que baja tus cambios y recompila.
5. Nunca `git add .`, `git add -A` ni `git push --force`. En los mensajes de commit **no agregues** `Co-Authored-By: Claude ...` ni otra atribución.

**Claude de Álvaro:** pregunta antes de cualquier push, no modifiques archivos fuera de las carpetas de Álvaro y, si ves algo que cambiar en el código de Diego, escríbelo como nota para Diego.

---

## 5. Tarea 1: clips con el estilo nuevo

### El estilo (resumen de `CLAUDE.md` §6; ahí están todos los valores)
Referencia visual (`docs/estilo_clips_referencia.png`): escena isométrica limpia, fondo blanco, **cuadrícula fina en el piso** y el objeto principal como un **cubo azul translúcido**, con plataformas y cajas blancas como contexto.
- **Fondo** `RGB(246,248,252)` · **cuadrícula** `RGB(214,222,236)` cada 1 y `RGB(190,202,224)` cada 5.
- **Cámara isométrica** (~35° de elevación, ~45° de giro), igual en todos. Los clips de números pueden ser frontales, con el mismo fondo.
- **Resultado del componente = azul translúcido** `RGB(47,107,255)` al ~55–65 %, aristas `RGB(30,80,220)`.
- **Entradas o contexto = blanco/gris muy claro mate** `RGB(235,238,244)`, aristas `RGB(200,208,222)`.
- Curvas: tubos finos azules (las de contexto en gris claro). Puntos: esferas azules pequeñas.
- Luz suave, sin sombras duras. 240×160 px, 24 cuadros, 12 fps, la animación termina al 75 %.

### Cómo funciona `generate_clips.py` hoy
- Corre dentro de Rhino (Python 3): ScriptEditor → abrir el archivo → Run. Necesita un archivo nuevo y vacío.
- Ajustes arriba: `W, H`, `FRAMES`, `HOLD`, `MARGIN`, colores y **`ONLY = []`** (pon nombres para generar solo esos; úsalo para probar).
- Cada clip es una función `clip_xxx(t)` (t de 0 a 1) que devuelve `[(geometría, color), …]`. Se registra en la lista `CLIPS` con su cámara (`"3d"`, `"front"` o `"top"`).
- `capture()` usa `ViewCapture` y pone el fondo; `make_clip()` agrega la cuadrícula y guarda `clips/<Nombre>/frame_000.png…`.

### Qué hay que cambiar (pídeselo a tu Claude)
1. Colores nuevos: reemplazar GRAY/BLUE/ORANGE por la paleta nueva (entrada blanca, resultado azul translúcido).
2. **Transparencia real:** asignar a cada objeto un material con transparencia y capturar con un modo de vista que la respete (por ejemplo Rendered o un modo propio). Verificar que `ViewCapture` la conserve. Si no, alternativa: dibujar el resultado como malla con alpha.
3. Cuadrícula nueva (menores y mayores) y fondo nuevo.
4. Cámara isométrica uniforme.
5. Probar con `ONLY = ["Loft"]`, revisar el PNG, ajustar y luego generar todos.
6. Agregar los **4 que faltan**:

| Clip | Idea |
|---|---|
| `Construct Point` | 3 barritas blancas (X, Y, Z) y aparece una esfera azul en esa posición |
| `Circle` | un plano o centro blanco y crece un anillo azul |
| `Number Slider` | riel blanco y una bolita azul que se mueve; la barra sube y baja |
| `Plane Surface` | un plano blanco y se extiende un rectángulo azul translúcido |

### ⭐ Primero: los 15 clips de la demo oficial (definición "Mirror + círculos")
La presentación, la demo y el video se hacen con **una sola definición**: `docs/demo/demo_circulos.gh` (ver `CLAUDE.md` §12). Sus componentes necesitan clip, **en este orden de prioridad**:

| # | Componente | Idea del clip (entrada blanca → resultado azul translúcido) |
|---|---|---|
| 1 | Point | aparecen 5 esferas azules |
| 2 | Nurbs Curve | puntos blancos → curva azul suave que pasa cerca de ellos |
| 3 | Mirror | media forma blanca + eje punteado → aparece la mitad espejada en azul |
| 4 | Join Curves | dos mitades blancas → se unen en una curva cerrada azul |
| 5 | Bounding Box | forma blanca → crece una caja azul translúcida que la envuelve |
| 6 | Box Corners | caja blanca → se encienden sus esquinas como esferas azules |
| 7 | Distance | dos puntos blancos → línea azul entre ellos con su longitud |
| 8 | Hexagonal | se llena un área de celdas hexagonales y puntos azules |
| 9 | Point In Curve | rejilla de puntos + forma → los de adentro azules, los de afuera blancos |
| 10 | Cull Pattern | los puntos de afuera desaparecen y quedan solo los de adentro |
| 11 | Curve Closest Point | puntos de adentro → líneas azules cortas hacia el borde |
| 12 | Bounds | muchas barras de distintas alturas → un intervalo azul de la mínima a la máxima |
| 13 | Remap Numbers | barras de distintas escalas → se ajustan a una misma altura de 0 a 1 |
| 14 | Graph Mapper | una recta se curva en S; puntos que suben siguiendo la curva |
| 15 | Circle | puntos → crecen anillos azules de distintos tamaños |

**Verifica el nombre exacto** de cada componente pasando el cursor en Grasshopper: la carpeta `clips/<Nombre>` debe coincidir. Cuando estén los 15, avísale a Diego.

### Inventario de clips (los 26 genéricos, después de la demo)
- **Params cubiertos:** Point, Curve, Surface, Mesh, Number, Integer.
- **Destinos sugeridos:** Line, PolyLine, Voronoi, Loft, Divide Curve, Extrude, Divide Surface, Offset Surface, Mesh Surface, Weld Mesh, Smooth Mesh, Deconstruct Mesh, Series, Range, Multiplication, Random.
- **Faltan:** Construct Point, Circle, Number Slider, Plane Surface.
- El nombre de la carpeta debe ser **exactamente** el del componente en Grasshopper. Si un param y un componente se llaman igual (Line), comparten clip.
- Para agregar un param nuevo: haz su clip y propón a Diego qué sugerir desde él, porque `suggestions.json` es de Diego.

---

## 6. Tarea 2: F5, la ventana Secuencia (en `Features/F5_Sequence/`)

### Qué hace
- **Ventana flotante** (movible, con botón ×; se reabre desde un botón pequeño) con una **fila de mini-ventanas**: una por cada componente del script, **en el orden del script**.
- Cada mini-ventana (~120×80 px) **reproduce el clip** de su componente y muestra el nombre debajo.
- **Seleccionas un componente en el canvas → su mini-ventana se resalta** (borde azul) y la fila hace scroll hasta ella.
- **Clic en una mini-ventana →** se selecciona ese componente en el canvas y la vista se centra en él.
- Posición por defecto: **abajo a la izquierda** (abajo a la derecha va el widget Proceso de Diego).
- Componentes sin clip: placeholder de `ClipLibrary` (o una opción para ocultarlos).

### Archivos sugeridos
- `SequenceOrder.cs`: calcula el orden topológico de los objetos del documento (`Sources` / `Recipients`, desempatando por X).
- `SequenceWindow.cs`: el `Form` sin bordes con la fila de mini-ventanas, un `Timer` a 12 fps, el resaltado y los clics. Expone **`public static void Attach(GH_Canvas canvas)`**.

### Lo que usa (sin modificarlo)
- `GHDummies.Preview.ClipLibrary.Find(nombre)` para obtener los cuadros del clip.
- Eventos del documento (`ObjectsAdded`, `ObjectsDeleted`, `SolutionEnd`, selección) para reconstruir o resaltar.
- Ventanas: mismo estilo que `ClipPopup` de F1 (WinForms, sin bordes, que no robe el foco).

### Cómo probar
1. Cierra Rhino → `dotnet build`.
2. Para probar sin tocar `Core/Loader.cs`: pídele a Diego que agregue la línea `SequenceWindow.Attach(canvas);`, o agrégala **solo en tu copia local sin subirla**.
3. Rhino 8 → Grasshopper → abre `docs/demo/demo_circulos.gh` → la ventana muestra los clips en orden → selecciona un componente y se resalta su mini-ventana.

---

## 7. Tarea 3: editar el video de demo
Diego graba las tomas en su Rhino 8 **con la definición de la demo** y te las pasa. Tú cortas, unes y agregas títulos y, si quieren, música libre de derechos. Unos 60–90 s. Guion (`CLAUDE.md` §12.6):
1. Canvas vacío → Point → pasar el cursor: su clip (F1).
2. Construir la cadena con sugerencias semitransparentes: Nurbs Curve → Mirror → Join Curves… (F2, acelerado).
3. Forma sin cerrar → "?" → Claude: "usa Join Curves" → se arregla (F3).
4. Rayos X en 3–4 cables + Flatten on/off + widget Proceso con flechas (F4).
5. Ventana Secuencia con todos los clips; seleccionar un componente y se resalta (F5).
6. Resultado final en Rhino + nombre del plugin + link al repo.

## 8. Si algo falla
Copia el mensaje completo (consola del Script Editor, terminal o Grasshopper) y pásaselo a tu Claude. En Rhino 9 los errores probables están en `System.Drawing` o `ViewCapture`.

## 9. Lo que no hay que hacer
- No modificar archivos de Diego (§3).
- No subir nunca una API key.
- No usar videos de internet para los clips: tienen derechos de autor y el repo es público.

## 10. Referentes (por si preguntan)
Dynamo Node Autocomplete (→ F2) · SmartHopper, Ant AI y gh-pilot (→ F3) · tooltips con video de Autodesk/Adobe (→ F1) · **Termite** de iaac-maai como modelo de README y video.

---

## 11. Conectar F5 con su botón "Sequence" (nuevo)
Diego ya hizo los **botones on/off** de GHDummies (ver `CLAUDE.md` §13). Tu ventana Secuencia tiene su botón **Sequence**. Para conectarla, en `Features/F5_Sequence/SequenceWindow.cs`:
```csharp
// En Attach(canvas): mostrar solo si el botón está prendido
if (GHDSettings.IsOn(Feature.Sequence)) Mostrar();
// y reaccionar cuando lo prendan o apaguen:
GHDSettings.Changed += (f, on) => { if (f == Feature.Sequence) { if (on) Mostrar(); else Ocultar(); } };
```
(`Mostrar` y `Ocultar` son tus métodos.) Si el usuario cierra la ventana con su ×, llama `GHDSettings.Set(Feature.Sequence, false)` para que el botón se apague también. **No modifiques** `Core/GHDSettings.cs` ni `Features/Toolbar/`: son de Diego. Todos los textos visibles, **en inglés**.
