# Crossnumbers Case Study V2

Unity implementation of the Crossnumbers puzzle case study: procedural level generation, playable WebGL build, and submission documentation.

## Repository contents

| Path | Description |
|------|-------------|
| `WebGL/` | Pre-built browser player (`index.html` + `Build/` + `TemplateData/`) |
| `Unity/` | Unity 6 project source (open this folder in Unity Hub) |
| `Docs/` | Design notes, architecture, procedural generation, QA checklist |
| `submission_summary.md` | Full submission narrative |
| `ErenKurt_Brief.pdf` | Original case study brief |

## Play the WebGL build

**Do not** open `WebGL/index.html` directly from the file system (`file://`). Browsers block loading `.data` / `.wasm` assets that way.

Use a local web server from the `WebGL` folder:

```powershell
cd WebGL
python -m http.server 8080
```

Then open: [http://localhost:8080](http://localhost:8080)

Alternatively, in Unity: **File → Build Settings → WebGL → Build And Run**.

## Open the Unity project

1. Install **Unity 6000.4.7f1** (or compatible Unity 6).
2. In Unity Hub, **Add project from disk** → select the `Unity` folder.
3. Open scene `Assets/Scenes/Main.unity` and press Play.

Gameplay code lives under `Assets/Scripts/V2/` (generation, grid, UI, level repository).

## Documentation

Start with `submission_summary.md`, then `Docs/01_reverse_engineering_report.md` and `Docs/07_procedural_generation_profiles.md`.
