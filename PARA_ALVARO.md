# Contexto completo para Álvaro — GHDummies

> **Álvaro:** dale este archivo a tu Claude (en VS Code con Claude Code, o adjúntalo en un chat) y dile:
> *"Lee PARA_ALVARO.md. Soy Álvaro y voy a encargarme de las animaciones. Empecemos con la tarea 1."*
>
> **Claude:** este documento te pone al día. Lo escribió el Claude que ha trabajado con Diego desde el domingo. Álvaro es principiante en programación: explícale en español, paso a paso y con frases cortas, y dile exactamente qué hacer y qué debería ver.

Actualizado: **martes 8 de diciembre de 2026, 11:15**. Entrega: **miércoles 9 de diciembre de 2026**.

---

## 1. El proyecto en 30 segundos

**GHDummies** es un plugin de Grasshopper para principiantes. Lo hacen Diego y Álvaro para la materia *Computational Design with Grasshopper* del máster en IAAC Barcelona. Tiene tres funciones:

1. **Video-tooltips**: pasas el cursor sobre un componente, o sobre uno de sus inputs u outputs, y aparece una ventanita con un clip corto que muestra el resultado. En Grasshopper no existe nada parecido; es lo más original del proyecto.
2. **Autocompletado semitransparente**, al estilo del Node Autocomplete de Dynamo: al pasar el cursor sobre un input o un output aparecen de 2 a 3 componentes sugeridos, semitransparentes. Si pasas el cursor sobre uno, ves **su clip**. Si le das clic, se crea y se conecta solo.
3. **Ayuda de errores con Claude**: cuando un componente se pone naranja o rojo, un botón "?" le pregunta a Claude qué pasa y cómo arreglarlo, y la respuesta llega en 2 o 3 líneas.

Alcance: pestaña **Params → Geometry + Primitive**, empezando por 6 params: Point, Curve, Surface, Mesh, Number e Integer.

Requisitos del profesor:
- **Presentación**: objetivos, arquitectura, límites y video de uso.
- **Entregables**: presentación, link al repo de GitHub, documentación y video.

## 2. Estado actual

| Parte | Estado |
|---|---|
| Fase 0: plugin que carga | ✅ |
| Fase 1: detectar qué hay bajo el cursor | ✅ |
| Fase 2: ventanita con clips | ✅ |
| Fase 3: sugerencias semitransparentes con conexión automática | ✅ |
| Clips | ✅ 22 hechos · ❌ faltan 4 |
| Fase 4: errores con Claude | ⏳ Diego, hoy |
| README, presentación | ⏳ Diego, hoy |
| Video de demo | ⏳ Diego graba las tomas, **Álvaro** edita. Hoy en la noche |
| Videos en la barra de herramientas | ✂️ Recortado. Va a "límites / trabajo futuro" |

- Repo: **https://github.com/diego-alpizar/GHDummies** (cuenta de Diego: diego-alpizar).
- El plugin está escrito en C# con .NET 8 y se probó en **Rhino 8** (Windows), en la computadora de Diego.

## 3. Reparto del trabajo

**Álvaro → animaciones y video**
1. Generar los 4 clips que faltan.
2. Revisar los 22 clips que ya existen y mejorar los que no se entiendan.
3. Editar el video de demo con las tomas que grabe Diego en su Rhino 8 (ver tarea 4).
4. Hacer las imágenes y GIFs para la presentación.

**Diego → código y documentos**: fase 4 (Claude), README, presentación y push final.

**Regla para no pisarse en git:** Álvaro solo modifica `scripts/` y `clips/`. Nada más.

## 3.0 Preparación: GitHub y VS Code (hacer una sola vez, unos 15 minutos)

### Lo que hace Diego antes
1. En GitHub: `diego-alpizar/GHDummies` → **Settings → Collaborators → Add people** → agregar la cuenta de GitHub de Álvaro.
2. Hacer commit y `git push` de todo lo que tenga hasta ahora, **incluidos `PARA_ALVARO.md`, `subir_clips.bat` y `actualizar.bat`**, para que Álvaro clone la versión más reciente.

### Lo que hace Álvaro
1. **Aceptar la invitación** que le llega por correo o en github.com/notifications.
2. **Revisar que tiene Git.** En una terminal (en VS Code: Terminal → New Terminal) escribe `git --version`. Si no lo reconoce, instala **Git for Windows** desde git-scm.com con las opciones por defecto y reinicia VS Code.
3. **Clonar el repo.** En la terminal:
   ```
   cd $HOME\Documents
   git clone https://github.com/diego-alpizar/GHDummies.git
   ```
   La primera vez se abre el navegador para iniciar sesión en GitHub. Hay que autorizar.
4. **Configurar su nombre** (una vez):
   ```
   git config --global user.name "Alvaro ..."
   git config --global user.email "su-correo-de-github"
   ```
5. **Abrir el proyecto en VS Code**: File → Open Folder → `Documents\GHDummies` → **"Yes, I trust the authors"**. Si no confías en la carpeta, VS Code entra en Restricted Mode y las extensiones no funcionan.
6. **Claude Code**: en Extensions (Ctrl+Shift+X) instala **"Claude Code"** de Anthropic si no la tiene, inicia sesión y activa el modo que acepta automáticamente los cambios de archivos.
7. Este archivo `PARA_ALVARO.md` **ya viene dentro del repo**, en la raíz junto al `CLAUDE.md`. Al clonar ya lo tienes y tu Claude lo puede leer. No tienes que copiar nada.

Álvaro **no necesita** instalar el .NET SDK ni compilar el plugin. Solo usa Rhino, el Script Editor y git.

### Rutina para no chocar (cada vez que trabajes)
1. **Antes de empezar:** `git pull`. Así bajas lo último de Diego.
2. Trabaja **solo** en `scripts/generate_clips.py` y `clips/`.
3. **Al terminar una tarea** (por ejemplo, los 4 clips): haz **doble clic en `subir_clips.bat`** en la carpeta del repo, o desde la terminal de VS Code escribe `.\subir_clips.bat`. El archivo:
   - baja lo último de Diego (`git pull`),
   - prepara **solo** `scripts/` y `clips/`,
   - te pide una frase de qué cambiaste,
   - lo sube a GitHub.

   Si sale "ALGO SALIO MAL", copia el texto y pásaselo a Claude.
4. **Avísale a Diego por WhatsApp** que subiste algo. Él hace doble clic en `actualizar.bat`, que baja tus cambios y recompila.
5. Si usas git a mano: **nunca** `git add .` ni `git add -A` (podrías subir archivos que no son tuyos), y nunca `git push --force`.

### Si algo sale mal
- **`git push` dice "rejected"**: Diego subió algo antes. Haz `git pull` y luego `git push` otra vez.
- **`git pull` dice "conflict"**: no toques nada y pídele ayuda a Claude con el mensaje completo. Como cada uno trabaja en archivos distintos, no debería pasar.
- **Claude de Álvaro**: pregunta antes de cualquier `push` y nunca modifiques archivos fuera de `scripts/` y `clips/`, aunque parezca que ayudaría. Si ves algo que hay que cambiar en el código, escríbelo como nota para Diego. En los mensajes de commit **no agregues** `Co-Authored-By: Claude ...` ni ninguna otra atribución.

### Quién tiene cada cosa (para no duplicar trabajo)

| Archivo / tarea | Dueño |
|---|---|
| `scripts/generate_clips.py`, `clips/`, `subir_clips.bat` | Álvaro |
| Todo lo `.cs`, `GhBuddy.csproj`, `data/suggestions.json`, `CLAUDE.md`, `actualizar.bat` | Diego |
| `README.md` / documentación | Diego (Álvaro le pasa capturas o GIFs) |
| Presentación | Diego arma la estructura; Álvaro hace los visuales |
| Video de demo | Se graba en la computadora de Diego (Rhino 8). Propuesta: Diego graba las tomas y Álvaro las edita y monta. Ver tarea 4 |
| Push final y entrega | Diego |

## 3.1 Inventario de comandos: qué tiene clip y qué falta

Revisado contra `clips/` y `data/suggestions.json` el martes a las 11:00.

### A. Params cubiertos: tienen clip y sugerencias ✅ (6)
Son los componentes "principales" del MVP. Al pasar el cursor sobre ellos sale su clip, y sobre sus inputs u outputs salen sugerencias.

| Param | Grupo | Clip | Sugerencias de output (al pasar sobre su salida) | Sugerencias de input (al pasar sobre su entrada) |
|---|---|---|---|---|
| Point | Geometry | ✅ | Line ✅, PolyLine ✅, Voronoi ✅ | Construct Point ❌ |
| Curve | Geometry | ✅ | Loft ✅, Divide Curve ✅, Extrude ✅ | Line ✅, Circle ❌ |
| Surface | Geometry | ✅ | Divide Surface ✅, Offset Surface ✅, Mesh Surface ✅ | Loft ✅, Plane Surface ❌ |
| Mesh | Geometry | ✅ | Weld Mesh ✅, Smooth Mesh ✅, Deconstruct Mesh ✅ | Mesh Surface ✅ |
| Number | Primitive | ✅ | Series ✅, Range ✅, Multiplication ✅ | Number Slider ❌ |
| Integer | Primitive | ✅ | Series ✅, Range ✅, Random ✅ | Number Slider ❌ |

### B. Destinos sugeridos que ya tienen clip ✅ (16)
Line, PolyLine, Voronoi, Loft, Divide Curve, Extrude, Divide Surface, Offset Surface, Mesh Surface, Weld Mesh, Smooth Mesh, Deconstruct Mesh, Series, Range, Multiplication, Random.

### C. Faltan, y ya los pide el plugin ❌ (4): Tarea 1
Construct Point, Circle, Number Slider, Plane Surface. Ya están en `suggestions.json`, así que ahora mismo muestran el clip de prueba ("sin clip todavía").

### D. Candidatos para agregar (opcional, solo si sobra tiempo)
El resto de los params de **Params → Geometry** y **Params → Primitive**. Verifica los nombres exactos pasando el cursor sobre cada ícono en Grasshopper, porque pueden variar un poco según la versión.

| Prioridad | Param | Grupo | Por qué |
|---|---|---|---|
| ⭐ Alta | Plane | Geometry | muy básico; un clip claro de un plano con sus ejes |
| ⭐ Alta | Vector | Geometry | básico; una flecha que crece |
| ⭐ Alta | Box | Geometry | muy visual |
| ⭐ Alta | Brep | Geometry | muy usado; un sólido o polisuperficie |
| ⭐ Alta | Boolean | Primitive | interruptor True/False, fácil de animar |
| ⭐ Alta | Text | Primitive | básico |
| Media | Circle, Line, Rectangle, Circular Arc | Geometry | ojo con los nombres repetidos (ver abajo) |
| Media | Domain | Primitive | un intervalo sobre una recta numérica |
| Media | Colour | Primitive | un swatch que cambia de color |
| Baja | Geometry, Group, Mesh Face, Mesh Point, SubD, Twisted Box, Field | Geometry | menos usados por principiantes |
| Baja | Complex, Culture, Data, Data Path, Matrix, Time, Transform, Shader, Domain² | Primitive | menos usados por principiantes |

**Importante antes de agregar un param nuevo:**
1. **El clip solo no basta.** Para que salgan sugerencias, Diego tiene que agregar el param a `data/suggestions.json`. Álvaro propone qué sugerir, por ejemplo "Plane → Rectangle, Circle, Plane Surface", y Diego lo agrega.
2. **Nombres repetidos.** El plugin busca el clip por nombre. Si un param y un componente se llaman igual (por ejemplo, el param **Line** de Params y el componente **Line** de Curve), comparten la misma carpeta `clips/Line`. Ahora `clips/Line` muestra el componente Line (dos puntos → una línea), que también sirve para el param. Si un clip no le queda bien a los dos, avísale a Diego.
3. Mejor terminar bien las tareas 1 a 4 que agregar muchos clips. Con 6 params bien hechos se ve completo en la demo.

---

## 4. Cómo funcionan los clips

### Dónde viven
```
GhBuddy/
├─ scripts/generate_clips.py      ← el generador (lo que vas a editar)
├─ clips/<Nombre>/frame_000.png … frame_023.png
└─ data/suggestions.json          ← qué se sugiere desde cada param (no tocar, es de Diego)
```
- Cada clip es una **carpeta con 24 PNG** de 240×160 px, que se reproducen a 12 fps (2 segundos, en loop).
- El nombre de la carpeta debe ser **exactamente el nombre del componente en Grasshopper**, por ejemplo `Divide Curve`. Así lo encuentra el plugin (`Preview/ClipLibrary.cs`).
- Si falta un clip, el plugin muestra uno de prueba con el texto "sin clip todavía".

### El script `generate_clips.py`
Corre **dentro de Rhino** (Python 3). Para cada clip, dibuja la geometría cuadro por cuadro, captura la vista Perspective y guarda los PNG.

Ajustes al inicio del archivo:
- `W, H = 240, 160` · `FRAMES = 24` · `HOLD = 0.75` (la animación termina al 75 % y se queda quieta el resto) · `MARGIN = 0.12`
- `ONLY = []`: si pones nombres, por ejemplo `ONLY = ["Circle", "Construct Point"]`, solo genera esos. **Úsalo siempre** para no regenerar los 22 clips cada vez.
- Colores fijos, iguales en todos los clips: `GRAY` = lo que entra, `BLUE` = el objeto principal, `ORANGE` = el resultado. Fondo blanco y cuadrícula clara.

Cada clip es **una función que recibe `t` (de 0 a 1) y devuelve una lista `[(geometría, color), ...]`**. Ejemplo real:

```python
def clip_loft(t):
    curves = [wave_curve(y, 0.9, i * 0.9, z=1.0) for i, y in enumerate([-3, -1, 1, 3])]
    items = [(pipe(c, 0.06), GRAY) for c in curves]
    k = 1 + int(t * 3.99)           # la superficie crece: 2, luego 3, luego 4 curvas
    if k >= 2:
        breps = rg.Brep.CreateFromLoft(crv_list(curves[:k]), rg.Point3d.Unset, rg.Point3d.Unset,
                                       rg.LoftType.Normal, False)
        if breps:
            items.append((breps[0], ORANGE))
    return items
```

Ayudas que ya existen en el script: `ease(t)`, `ball(pt, r)` (punto visible como esferita), `pipe(curve, r)` (curva visible como tubo), `partial(curve, t)` (una curva que se va dibujando), `wave_curve(...)`, `wave_surface(...)`, `grid_mesh(...)`, `faceted(mesh)`, `box_mesh(size)`, `bar(x, h, color)` (barra para números) y `voronoi_cells(...)`.

Después de escribir la función, se registra en la lista `CLIPS` con el nombre, la función y el tipo de cámara (`"3d"`, `"front"` o `"top"`):
```python
("Circle", clip_circle, "3d"),
```

### Cómo correrlo
1. Abre Rhino con un **archivo nuevo y vacío** (File → New). El script se niega a correr si hay geometría.
2. Escribe el comando `ScriptEditor`.
3. File → Open → `scripts/generate_clips.py`.
4. Pon en `ONLY` los clips que quieras generar.
5. Run (el triángulo verde) o F5. Verás pasar los cuadros. Al final aparece "GHDummies: Listo".

### Ojo: Álvaro tiene Rhino 9 (licencia de estudiante)
- El script se escribió en Rhino 8. Rhino 9 trae Python 3.13 y .NET 10, así que debería funcionar, pero puede salir algún error menor. Si aparece, Claude lo corrige.
- Los PNG que salen son iguales en cualquier versión, así que generar clips en Rhino 9 está bien.
- El **plugin** (`.gha`) se compiló para Rhino 8 y puede no cargar en Rhino 9. **Todo lo del plugin se prueba y se graba en el Rhino 8 de Diego.** Si sobra tiempo, Álvaro puede probar si carga en Rhino 9; el resultado sirve para la sección de límites.

---

## 5. Tareas de Álvaro

### Tarea 1: los 4 clips que faltan (prioridad alta, hoy en la mañana)
Son los componentes que aparecen al pasar el cursor sobre un **input**:

| Clip | Qué debería mostrar (idea) | Cámara |
|---|---|---|
| `Construct Point` | 3 números (barritas X, Y, Z) en gris → aparece un punto azul en esa posición | `3d` |
| `Circle` | aparece un plano o centro y crece un círculo naranja | `3d` |
| `Number Slider` | un slider: la bolita se mueve sobre el riel y el número o barra cambia (parecido a `clip_number`, pero distinto) | `front` |
| `Plane Surface` | aparece un plano y se extiende como un rectángulo de superficie naranja | `3d` |

Pasos: escribe las 4 funciones `clip_...`, regístralas en `CLIPS`, pon `ONLY = ["Construct Point", "Circle", "Number Slider", "Plane Surface"]` y corre el script. Revisa las carpetas en `clips/`.

### Tarea 2: revisar los 22 clips (hoy en la mañana o en la tarde)
Clips actuales: Point, Curve, Surface, Mesh, Number, Integer, Line, PolyLine, Voronoi, Loft, Divide Curve, Extrude, Divide Surface, Offset Surface, Mesh Surface, Weld Mesh, Smooth Mesh, Deconstruct Mesh, Series, Range, Multiplication y Random.

Para cada uno, revisa:
- que a 240×160 se entienda qué hace el componente;
- que use los colores de la convención (gris = entra, azul = principal, naranja = resultado);
- que el loop no dé un salto feo.

Si alguno no se entiende, corrige su función y regenéralo con `ONLY`. Haz una lista corta de lo que cambiaste para Diego.

### Tarea 3: pasarle los clips a Diego
- **Con git**: doble clic en `subir_clips.bat` (ver la sección 3.0).
- **Sin git**: comprime la carpeta `clips/` y el `generate_clips.py` y mándaselos a Diego.
- Detalle técnico: el plugin lee los clips de la carpeta `clips` que está junto al `.gha` (`bin\Debug\net8.0-windows\clips`). Al compilar se copian, así que Diego tiene que volver a compilar o copiar la carpeta.

### Tarea 4: video de demo (hoy en la noche, en el Rhino 8 de Diego)
**Propuesta para que no tengan que estar juntos:** Diego graba las tomas siguiendo este guion (el plugin corre en su computadora) y se las pasa a Álvaro, que las edita: corta, une, agrega títulos y, si quieren, música sin derechos. Si pueden estar juntos, mejor grábenlo en una sola sesión.

Unos 60 a 90 segundos, grabado con OBS o con la grabadora de Windows (Win+Alt+R). Guion:
1. Canvas vacío → colocar un **Curve** → pasar el cursor encima y que salga su clip.
2. Pasar el cursor sobre su **output** → aparecen 3 sugerencias semitransparentes → pasar sobre cada una y que salga su clip → clic en **Loft** → se vuelve sólida y se conecta.
3. Pasar el cursor sobre un **input** y que salgan sugerencias de entrada, por ejemplo Number ← Number Slider.
4. Provocar un error, por ejemplo conectar datos que no corresponden o curvas en ramas separadas → picar el **"?"** → Claude responde en 2 o 3 líneas → aplicar la solución, por ejemplo un Flatten → el error desaparece.
5. Cierre con el nombre del plugin y el link al repo.

Consejos: zoom del canvas al 125–150 %, cursor visible y sin notificaciones. Graba cada parte por separado y luego las unes.

### Tarea 5: visuales para la presentación (si da tiempo)
- Una lámina con una cuadrícula de 6 a 9 clips convertidos a GIF.
- Capturas de las 3 funciones en acción.

---

## 6. Si el script da error
Copia el mensaje completo de la consola del Script Editor y pásaselo a Claude junto con la función que fallaba. Errores probables en Rhino 9: algo de `System.Drawing` o de `ViewCapture`. Suelen ser de una línea.

## 7. Lo que no hay que hacer
- No tocar los archivos `.cs`, `data/suggestions.json` ni `GhBuddy.csproj`: son de Diego.
- No subir nunca una API key a git.
- No usar videos ni reels de internet para los clips: tienen derechos de autor y el repo es público. Todo se genera con el script.

## 8. Referentes (por si preguntan en la presentación)
- **Dynamo – Node Autocomplete**: sugerencias desde un puerto que se conectan con un clic. De ahí viene la función 2.
- **SmartHopper, Ant AI, gh-pilot**: asistentes de IA para Grasshopper en formato chat o copiloto. La función 3 se distingue porque se activa sobre el error concreto y responde corto.
- **Autodesk / Adobe**: tooltips con video. En Grasshopper no existían; es la función 1.
- Mensaje clave: *"Juntamos en un solo plugin para principiantes lo que hoy existe por separado."*
