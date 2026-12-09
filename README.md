<p align="center"><img src="docs/branding/ghdummies-logo-horizontal.png" alt="GHDummies" width="420"></p>

# GHDummies

A Grasshopper plugin for beginners that explains Grasshopper while you use it. It answers four questions without leaving the canvas, works offline and uses no AI. Made by Diego and Álvaro for *Computational Design with Grasshopper* (IAAC Barcelona, 2026).

| Question | Function | How to use it |
|---|---|---|
| What does this do? | **Clip Preview** | Rest the mouse on a component: a short clip shows what it does |
| What comes next? | **Smart Connect** | Rest the mouse on an input or output and click a suggestion: it connects itself |
| What's in this wire? | **Wire X-Ray** | Rest the mouse on a wire to see what it carries. The Process window shows your geometry step by step |
| How did I get here? | **Sequence** | Click a component to see the clips of every step up to it |

Each function has an on/off button in the Grasshopper toolbar, next to the owl. The arrow beside Wire X-Ray chooses Play One (the wire under the mouse) or Play All (every wire).

## Structure

```
GHDummies/
├── README.md               # this page
├── CLAUDE.md               # technical guide and team rules (Spanish)
├── PARA_ALVARO.md          # Álvaro's guide (Spanish)
├── GHDummies.csproj        # the C# project
├── actualizar.bat          # Diego: download the latest version and build
├── subir_clips.bat         # Álvaro: upload clips, scripts and F5
├── Core/                   # shared code: loader, hover tracker, on/off switches
├── Features/
│   ├── F1_VideoTooltips/   # Clip Preview
│   ├── F2_Autocomplete/    # Smart Connect
│   ├── F4_XRay/            # Wire X-Ray and the Process window
│   ├── F5_Sequence/        # Sequence
│   └── Toolbar/            # buttons and menu
├── Resources/Icons/        # icons built into the plugin
├── clips/                  # one folder of images per component; "Demo.X" are Sequence's demo clips
├── data/suggestions.json   # what Smart Connect suggests
├── scripts/                # generate_clips.py: makes the clips inside Rhino
└── docs/                   # demo definition, logo and team notes
```

(F3, error help, was dropped; the other numbers stayed the same.)

## How to run

You need Windows, **Rhino 8** (updated to its latest version) and the [.NET 8 SDK](https://dotnet.microsoft.com/download).

1. Close Rhino. In a terminal:
   ```
   git clone https://github.com/diego-alpizar/GHDummies.git
   cd GHDummies
   dotnet build
   ```
2. Open Rhino 8 and run `GrasshopperDeveloperSettings`. Add the folder `bin\Debug\net8.0-windows` and untick *Memory load \*.GHA assemblies using COFF byte arrays*.
3. Restart Rhino, run `Grasshopper`, and open `docs/demo/demo_circulos.gh`.

To update later: close Rhino, then `git pull` and `dotnet build`.

To make the clips again: open a new, empty Rhino file, run `ScriptEditor`, open `scripts/generate_clips.py` and press Run.

## Results

- Four working functions with on/off buttons.
- 39 components with a clip, plus 10 demo clips for Sequence.
- One full demo: from six points to a pattern of circles.

## Sources and licences

- Clips, icons and logo: made by us.
- Built on the Rhino 8 and Grasshopper SDKs (Robert McNeel & Associates), which come with Rhino.
- Ideas we learned from: Dynamo's Node Autocomplete, and the video tooltips in Autodesk and Adobe tools.

## Limits and next steps

- Only 39 components have a clip, because each one is made by hand. Next: make them automatically.
- Smart Connect uses a short list we chose.
- Sequence's demo clips show our demo's shapes, not the user's.
- Tested only on Windows with Rhino 8.
