# Setup and Bootstrap Guide

## 1) Required software
- Unity Hub latest stable.
- Unity Editor: `2022.3.38f1` (or newer in 2022 LTS line).
- Modules:
  - WebGL Build Support,
  - Microsoft Visual Studio Community (recommended).

## 2) Open project
1. Unity Hub -> Add -> select `CrossnumbersCaseStudy`.
2. Open project.
3. Wait for package import and script compilation.

## 3) Create bootstrap scene
1. `Assets/Scenes` -> create `Main.unity`.
2. Add empty object `GameBootstrap`.
3. Attach component `Crossnumbers.UI.GameBootstrap`.
4. (Optional) Add separate object with `Crossnumbers.UI.GameUIController` and assign it to bootstrap.
5. Save scene.

## 4) Verify runtime
- Enter Play Mode.
- Console should show: `Crossnumbers initialized with ...`.
- Enter test values through your UI input bindings that call:
  - `GameUIController.SetCellValue(cellId, value)`,
  - `GameUIController.ClearCell(cellId)`,
  - `GameUIController.NextLevel()`.

## 5) WebGL switch
1. `File -> Build Settings`.
2. Select `WebGL` and click `Switch Platform`.
3. Add `Assets/Scenes/Main.unity` to build list.
4. Build to `Build/WebGL`.
