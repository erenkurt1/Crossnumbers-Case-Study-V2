# Procedural Generation Profiles (V2)

## 1) Concrete Profiles

### 11x11 (`profile_11x11`)
- Dark-cell ratio target: `0.30 - 0.34`
- Slot count ranges by length:
  - `3`: `6 - 10`
  - `4`: `5 - 8`
  - `5`: `3 - 5`
  - `6`: `2 - 4`
  - `7`: `1 - 3`
- Horizontal balance target (`horizontalSlots / totalSlots`): `0.45 - 0.58`
- Intersection density target (`intersectionCells / whiteCells`): `0.40 - 0.54`
- Starter anchors by tier:
  - Easy: `7 - 9`
  - Medium: `5 - 7`
  - Hard: `3 - 5`
  - Expert: `2 - 4`

### 12x12 (`profile_12x12`)
- Dark-cell ratio target: `0.31 - 0.35`
- Slot count ranges by length:
  - `3`: `8 - 12`
  - `4`: `7 - 10`
  - `5`: `3 - 6`
  - `6`: `2 - 5`
  - `7`: `2 - 4`
- Horizontal balance target: `0.44 - 0.57`
- Intersection density target: `0.43 - 0.57`
- Starter anchors by tier:
  - Easy: `8 - 10`
  - Medium: `6 - 8`
  - Hard: `4 - 6`
  - Expert: `3 - 5`

### 13x13 (`profile_13x13`)
- Dark-cell ratio target: `0.32 - 0.36`
- Slot count ranges by length:
  - `3`: `9 - 13`
  - `4`: `8 - 12`
  - `5`: `4 - 7`
  - `6`: `3 - 6`
  - `7`: `2 - 5`
- Horizontal balance target: `0.43 - 0.56`
- Intersection density target: `0.45 - 0.60`
- Starter anchors by tier:
  - Easy: `9 - 11`
  - Medium: `7 - 9`
  - Hard: `5 - 7`
  - Expert: `4 - 6`

## 2) Difficulty Formula + Tier Thresholds

Normalized feature range: each feature is clamped to `[0, 1]`.

- `branchingFactor`: normalized average of `(availableSlotsByLength / selectedSlotsByLength)`
- `crossingDensity`: normalized intersection density
- `unresolvedAmbiguity`: normalized average of `max(0, available-selected)/available` by active length
- `longNumberPressure`: normalized weighted share of 6-7 digit slots
- `anchorHelpStrength`: normalized `anchorCount / whiteCells`

Score:

`difficultyScore = 100 * (`
`  0.26 * branchingFactor`
`+ 0.22 * crossingDensity`
`+ 0.22 * unresolvedAmbiguity`
`+ 0.20 * longNumberPressure`
`+ 0.10 * (1 - anchorHelpStrength)`
`)`

Tier thresholds:
- Easy: `< 37`
- Medium: `37 - <56`
- Hard: `56 - <75`
- Expert: `>= 75`

## 3) Validation Pipeline

Hard checks (`reject candidate`):
- Geometry validity:
  - exact profile dimensions
  - only `.` / `#` chars
  - dark ratio inside profile range
  - horizontal balance inside range
  - intersection density inside range
  - every selected slot passes strict geometry check (start/end boundaries + length 3-7)
- Required-slot reachability:
  - selected count for each length in profile range
  - selected count cannot exceed extracted available slot count
- No fallback invalid placements:
  - every `NumberEntry` maps to a strict valid slot
  - every `NumberEntry` slot must exist in selected slot set
- Hint-safe + wand-safe compatibility:
  - no digit conflict at intersections
  - every anchor points to a white cell and matches solution digit
  - at least one unresolved slot remains for wand usage (`numbers.Count > anchors.Count`)
- Design integrity (`PuzzleIntegrityChecker`, reject if any fail):
  - exactly one complete solution for the panel number set (under starter anchors)
  - every panel number has exactly one geometrically valid placement on the board
  - panel numbers map 1:1 to selected covering slots (no extras, no missing)
  - placing all authored numbers fills every white cell (no empty white area remains)
  - distinct values per length (prevents ambiguous swaps in the number pool)

Soft ranking (`pick best among valid candidates`):
- Progression quality (`40%`)
- Pacing quality (`35%`)
- Recoverability/fairness (`25%`)

## 4) Generation Process

1. Pick profile + deterministic seed.
2. Pick one profile grid template.
3. Extract all legal slots (length 3-7).
4. Sample target counts by length from profile ranges.
5. Greedy weighted slot selection tuned for:
   - horizontal/vertical target balance
   - intersection density target
   - mild centrality preference for foothold quality
6. Generate a consistent digit map for white cells (enforce non-zero starts).
7. Build `NumberEntry` list from selected slots (must pass unique-solution digit assignment search).
8. Choose anchors from overlap-heavy / central cells according to tier anchor range.
9. Run `PuzzleIntegrityChecker` + `LevelValidator` hard checks.
10. Compute metrics, rate difficulty, heuristic no-guess analysis, soft score.
11. Keep only candidates that pass integrity + validation; search more seed variants if needed.

## 5) Sample Pack (5 generated levels)

`LevelRepository` now generates this deterministic pack:

1. `11x11`, seed `11107`, target tier `Easy`
2. `12x12`, seed `12029`, target tier `Medium`
3. `12x12`, seed `12173`, target tier `Hard`
4. `13x13`, seed `13091`, target tier `Hard`
5. `13x13`, seed `13211`, target tier `Expert`

Each generated `LevelData` includes computed fields:
- `generatedProfileId`
- `generatedDifficultyTier`
- `generatedDifficultyScore`
- `generatedCompositeScore`
- `generatedDarkCellRatio`
- `generatedHorizontalBalance`
- `generatedIntersectionDensity`

This keeps sample metrics attached to each level payload while preserving existing gameplay scripts and booster behavior.

## 6) Tuning Knobs

- Profile ranges (`dark ratio`, `slot counts`, `balance`, `intersection`, `anchor counts`)
- Difficulty feature normalization bounds in `LevelTopology`
- Difficulty weights + thresholds in `DifficultyRater`
- Soft scoring weights in `CandidateScorer`
- Candidate search attempts and selection weights in `LevelGenerator`
- Seed list for repeatable sample-pack snapshots