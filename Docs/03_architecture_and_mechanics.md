# Architecture and Mechanics

## Runtime flow
1. `GameBootstrap` initializes `LevelManager` and `GameState`.
2. `LevelManager` loads `levels.json` from `Resources/Levels`.
3. `PuzzleIntegrityValidator` checks level consistency and intersection connectivity.
4. `GameState` handles input writes to cells.
5. `ValidationEngine` reevaluates all equations and produces board summary.
6. `GameUIController` consumes events and updates visual feedback.

## Core components
- `ExpressionEvaluator`: arithmetic parser (`+ - * /`, parentheses, unary minus).
- `ValidationEngine`: token replacement + balanced equation residual calculation.
- `PuzzleIntegrityValidator`: pre-runtime rule checks:
  - no duplicate cell ids,
  - all referenced cells exist,
  - every cell is connected to at least two clues (intersection safety).
- `GameState`: controlled mutation of board values with lock protection.
- `LevelManager`: level loading/progression.

## Why this design scores well in interviews
- Separation of concerns: parser/validation/state/UI responsibilities are isolated.
- Deterministic validation: easy to test and reason about.
- Data-driven levels: scaling from 5 to 100+ levels without code changes.
- Explicit integrity checks: catches content errors before gameplay.
