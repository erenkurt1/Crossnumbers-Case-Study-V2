## 1. Executive summary

When I read the brief, I saw two separate goals hiding inside one sentence: recreate Crossnumbers, and show that AI-assisted development can produce something **reviewable**, not just a prototype that “kind of works.”

The reference game is not a generic math quiz. It is a **constraint puzzle**: numbers live in slots on a grid, crossings must agree, and the marketing promise is that you solve by logic—not by trying random combinations until something sticks. That promise became my north star.

So I did not stop at “five levels that compile.” I built:

1. A playable Unity loop (grid, panels, validation, hints, magic wand, level progression).
2. A **procedural level factory** with hard validation and fairness checks.
3. A submission pack where **every level has exactly one valid solution** under the real rules of the game.
4. A WebGL build for browser delivery.

The hardest part was never the UI. It was **puzzle integrity**: a board can look fine and still be unfair because two different number-to-slot assignments both work. I treat that as a design bug, not a player skill issue.

---

## 2. Methodology — how I actually worked

### 2.1 Why I used a layered order

I deliberately refused to polish graphics before puzzle quality was stable. In puzzle games, polish early creates a trap: the game looks professional while still frustrating players. My order was:

**Understand → Implement core loop → Generate content → Prove fairness → Polish presentation → Ship WebGL.**

Each layer had a gate:

| Layer | Question I asked before moving on |
|-------|-----------------------------------|
| Reverse engineering | What is the minimum rule set that still feels like Crossnumbers? |
| Core runtime | Can I place, conflict-check, reset, and win reliably? |
| Procedural foundation | Can I reproduce boards from seeds? |
| Quality hardening | Would I personally call this level “guess-free”? |
| Delivery polish | Does text stay sharp in browser scaling? |

### 2.2 How AI helped (and where it did not)

I used Cursor and LLM tools to accelerate:

- exploring architecture splits (core vs UI vs generation),
- drafting repetitive UI bootstrap code,
- writing documentation and checklists,
- iterating on heuristic ideas faster than typing every variant by hand.

AI did **not** decide whether a level was fair. That decision stayed in deterministic tooling:

- geometry validators,
- intersection consistency checks,
- a backtracking solver that counts complete solutions,
- a heuristic “no-guess” propagation pass.

Think of AI as a fast junior implementer, while I kept the role of puzzle editor and QA lead.

### 2.3 My definition of “acceptable”

A level fails review if any of these fail:

1. **Geometry** — every white cell belongs to at least one legal slot (length 3–7); blocked cells are truly blocked.
2. **Authored consistency** — if you overlay all number entries, crossing digits never disagree.
3. **Finishability** — the full pool of numbers can be placed into slots while respecting anchors.
4. **Uniqueness** — only one placement assignment works (no “swap two panel tiles” ambiguity).
5. **Human fairness (soft)** — deterministic propagation should not dead-start on Easy/Medium targets.

Formal correctness (1–4) is mandatory. (5) is how I approximate “feels like logic, not lottery.”

---

## 3. Core mechanic analysis

### 3.1 What Crossnumbers is really doing

At a high level, players are not solving written equations like “3 + 5 = 8” on paper. They are solving a **crossing digit consistency** problem:

- The board has playable cells and blocked cells.
- A **slot** is a contiguous run of playable cells in one direction (horizontal or vertical), with length between 3 and 7.
- Each **number** in the pool has a fixed length and must occupy a slot of that same length.
- When two slots cross, the digit in the shared cell must be identical in both numbers.

That crossing rule is the heart of the puzzle. Everything else—panels, hints, wand—is layered on top.

### 3.2 Why slot-based placement matches the reference

The App Store description stresses intersections and “no guessing.” Slot-based placement makes intersections explicit: the moment you place a number, you paint digits into cells, and any crossing immediately becomes a constraint.

Alternative designs (free typing per cell, equation parser entry) can work mathematically, but they drift away from the tactile “number strip” feel and make it easier to accidentally allow multiple internal representations of the same puzzle.

### 3.3 Player loop (step by step)

1. **Select** a number from the bottom panel (grouped by digit length).
2. **Preview** where it can legally go given anchors and already placed digits.
3. **Place** on a compatible slot (tap or drag). Invalid placements are rejected or require explicit replacement handling when conflicts exist.
4. **Recover** using Hint (reveals one digit) or Magic Wand (places one full number) if progress stalls.
5. **Win** when every number is placed and the live board matches the authored solution.

### 3.4 Hints and wand are not part of the logic proof

This distinction matters for fairness analysis:

- The puzzle’s logic exists independent of boosters.
- Boosters only change how quickly a human escapes a stuck state.

So when I validate levels, I never say “it’s fine because the wand can fix it.” I require the underlying assignment puzzle to be uniquely solvable without assistance.

---

## 4. Level design logic (detailed)

### 4.1 Why I built procedural generation instead of only hand levels

Five hand-made levels would satisfy the letter of the brief. But the brief also lives in a product context: Crossnumbers as a live puzzle app needs **volume** and **consistency**.

Procedural generation gives me:

- reproducibility (seed → same board),
- measurable difficulty features,
- automated rejection of bad candidates,
- a path to daily puzzles and seasonal packs later.

Hand authoring remains valuable for “hero levels,” but the factory is what makes the project scalable.

### 4.2 Profiles: why 11×11, 12×12, and 13×13 are not just “bigger grids”

Each profile is a contract for what the board should feel like:

- **Dark-cell ratio** controls how “open” the grid feels. Too sparse → long boring stretches; too dense → cramped crossing clutter.
- **Horizontal/vertical balance** prevents boards that are almost entirely vertical runs (which play very differently from mixed crossing boards).
- **Intersection density** measures how often slots overlap. This is the main driver of “logic richness.”
- **Per-length slot counts** shape cognitive load. Short slots create local deductions; long slots create global propagation.
- **Starter anchor counts by tier** control how much information exists before the player’s first real decision.

Board area alone is a weak difficulty knob. Two 12×12 boards can feel totally different depending on intersection structure.

### 4.3 Topology pipeline — what happens before numbers exist

I treat level creation like manufacturing steps:

1. **Choose a template mask** (curated blueprint geometry).
2. **Normalize topology** — remove illegal micro-runs, ensure white cells are coverable by valid slots.
3. **Select slots** within profile budgets (how many 3-slots, 4-slots, …).
4. **Generate a digit map** across the white cells (authored solution skeleton).
5. **Project numbers** — each selected slot becomes a number entry of the correct length.
6. **De-duplicate values per length bucket** — if two 4-digit panel tiles are identical, players waste time on fake choices.
7. **Place starter anchors** — usually near the visual center so the opening feels guided.
8. **Uniqueness enforcement** — add anchors until only one full assignment exists.

Steps 7–8 are where “valid-looking” boards become **fair** boards.

### 4.4 Difficulty model — features, formula, and why each coefficient exists

Difficulty is not one number hidden in a black box. It is a weighted blend of five normalized features, each in \([0,1]\), then scaled to 0–100.

#### The five features (what they mean in player terms)

**1) Branching factor (weight 0.26 — highest)**

*Raw idea:* For each active length bucket, compare how many slots of that length exist on the board versus how many numbers of that length you actually placed.

\[
\text{branchingRaw} = \text{average over lengths}\left(\frac{\text{available slots of length L}}{\text{selected slots of length L}}\right)
\]

*Player feeling:* If the board contains many possible 4-slot locations but only a few 4-digit numbers, the player’s early decisions have more “places this could go.” That is cognitive branching—not always unfair, but it increases search pressure.

*Why 0.26?* In practice this was the strongest predictor of “I need to try options” among structural features. I wanted the formula to prioritize **decision fan-out** over aesthetics.

**2) Crossing density (weight 0.22)**

*Raw idea:* Fraction of white cells that belong to more than one slot (intersection cells / white cells).

*Player feeling:* More crossings mean deductions propagate faster—but also errors cascade faster. Dense crossings raise skill demand without necessarily adding panel ambiguity.

*Why 0.22?* It correlates with logic depth, but it can also make puzzles *easier* when propagation is strong. So it should influence difficulty, but not dominate it.

**3) Unresolved ambiguity (weight 0.22)**

*Raw idea:* For each length bucket, measure how much unused slot capacity remains:

\[
\frac{\text{available} - \text{selected}}{\text{available}}
\]

averaged across active lengths.

*Player feeling:* This captures “empty structural capacity” — places the puzzle *could* have used but didn’t. That unused capacity often becomes mental noise: players sense extra possibilities even if the final puzzle is unique.

*Why tie with crossing density at 0.22?* They measure different things: crossing density is about **interaction richness**, unresolved ambiguity is about **unused structural slack**. I wanted both represented without letting either alone define tier.

**4) Long number pressure (weight 0.20)**

*Raw idea:* Share of selected slots that are length 6–7, with extra weight on 7-digit slots.

*Player feeling:* Long entries are harder to scan, harder to place, and they create stronger global constraints once placed.

*Why 0.20 slightly lower?* Long numbers matter, but a board with moderate branching and many crossings can still be brutal without many 7-digit entries. Long pressure is important but secondary to branching.

**5) Anchor help strength (weight 0.10, inverted)**

*Raw idea:* Anchors per white cell (more anchors → more pinned information).

The formula uses \((1 - \text{anchorHelpStrength})\) so **fewer anchors increase difficulty**.

*Player feeling:* Anchors are “free information.” Easy levels should start generous; Expert should leave more deduction to the player.

*Why only 0.10?* Anchors are a tuning knob I also adjust directly per tier (hint counts, starter anchors). I did not want the score to double-count anchors so aggressively that geometry features became irrelevant.

#### Final formula

```text
difficultyScore = 100 * (
  0.26 * branchingFactor
  + 0.22 * crossingDensity
  + 0.22 * unresolvedAmbiguity
  + 0.20 * longNumberPressure
  + 0.10 * (1 - anchorHelpStrength)
)
```

**Coefficient sum = 1.00** — this keeps the score interpretable as a weighted average of normalized features.

#### Normalization ranges (why clamping matters)

Each raw feature is clamped into \([0,1]\) using expected min/max bands observed during generation tuning, for example:

- branching factor normalized between ~1.10 and ~2.80,
- crossing density feature normalized between ~0.36 and ~0.60,
- unresolved ambiguity between ~0.20 and ~0.72,
- long-number pressure between ~0.08 and ~0.44,
- anchor help between ~0.02 and ~0.10 of white cells.

Without normalization, a single feature with large raw magnitude would hijack tier assignment. Normalization makes the coefficients mean “importance within typical boards,” not arbitrary unit scaling.

#### Tier thresholds (Easy / Medium / Hard / Expert)

| Tier | Score range | Intent |
|------|-------------|--------|
| Easy | below 37 | forgiving openings, fewer parallel choices |
| Medium | 37–55 | more crossings and branching, still fair |
| Hard | 56–74 | tighter structures, longer entries |
| Expert | 75+ | high interaction + pressure, minimal anchor help |

These cut points were chosen empirically while playtesting generated packs: they are not mathematically “true” thresholds, but they stabilized tier labels so generation targets match human expectations.

### 4.5 Heuristic no-guess solver — why formal uniqueness was not enough

There are two different questions:

1. **Is there exactly one full assignment of panel numbers to slots?** (backtracking counter)
2. **Does a human solve it without guessing?** (propagation simulation)

#### Propagation algorithm (intuitive explanation)

Repeat until no more forced moves exist:

- For each unused slot, list panel entries of matching length that fit current fixed digits (anchors + placed cells).
- For each unused entry, list slots where it could fit.
- If any slot or entry has exactly one compatible partner, assign it and write digits into the grid.
- If any slot or entry has zero partners, the state is inconsistent.
- If nothing is forced but slots remain, mark `RequiresGuess = true`.

This mimics how a strong player reasons: “this can only be 487 here” chains.

#### Why I keep both checks

- **Backtracking uniqueness** prevents ambiguous panel swaps (critical for integrity).
- **Heuristic propagation** prevents “technically unique but feels like guessing” boards (critical for engagement).

A submission level should pass both where possible; blueprint packs at least guarantee uniqueness.

### 4.6 Uniqueness enforcement — what I fixed late in the project

Early exports passed “finishability” but some levels still had **2–32** valid assignments. That means a player could place numbers correctly at intersections but still be solving the wrong internal pairing—classic “which tile goes where?” ambiguity.

I added an assignment-level loop:

1. Find two different complete assignments if they exist.
2. Compare which slot received which panel entry.
3. If they differ, pin an anchor digit on a cell where the competing entries disagree (first differing digit within the slot).
4. Repeat until the backtracking counter reports exactly one solution.

**Submission verification outcome (all unique):**

| Level | Tier | Slot count | Solution count |
|-------|------|------------|----------------|
| 1 | Easy | 24 | 1 |
| 2 | Medium | 30 | 1 |
| 3 | Medium | 33 | 1 |
| 4 | Hard | 36 | 1 |
| 5 | Expert | 38 | 1 |

### 4.7 Engagement outcomes — what players should feel per tier

**Easy** — “I understand the rules quickly.” More anchors and hints, moderate branching, enough crossings to teach propagation without overwhelm.

**Medium** — “I chain deductions.” More slots, more intersections, fewer free reveals; mistakes are informative, not mysterious.

**Hard** — “I manage pressure.” Longer entries appear more often; hints are scarcer; boards demand planning ahead.

**Expert** — “I earn the win.” Dense interactions, minimal help, still **no swap ambiguity** thanks to uniqueness enforcement.

Distinct values within each length bucket reduce fake difficulty: confusion from duplicate panel labels is not the same as logic difficulty.

### 4.8 Level generation system — structure, modules, and runtime flow

This case study does **not** ship five hand-written JSON puzzles for the V2 runtime. It ships a **deterministic procedural factory** that builds exactly five levels when the game starts. The same seeds always produce the same five boards in Editor and in WebGL.

#### Code layout (generation stack)

| Module | Path | Responsibility |
|--------|------|----------------|
| `LevelTemplateProfile` | `My project/Assets/Scripts/V2/Generation/LevelTemplateProfile.cs` | Board-size profiles (11×11, 12×12, 13×13): dark-cell ratio, slot counts per length, balance, intersection density, anchor ranges by tier |
| `LevelTopology` | `My project/Assets/Scripts/V2/Generation/LevelTopology.cs` | Extract slots from grid, coverage metrics, geometry helpers |
| `LevelGenerator` | `My project/Assets/Scripts/V2/Generation/LevelGenerator.cs` | Seed search, grid normalization, slot selection, number building, candidate scoring |
| `PuzzleIntegrityChecker` | `My project/Assets/Scripts/V2/Generation/PuzzleIntegrityChecker.cs` | **Hard design contract** (unique solution, one placement per number, full white coverage) |
| `LevelValidator` | `My project/Assets/Scripts/V2/Generation/LevelValidator.cs` | Geometry + reachability + hint/wand safety + calls integrity checker |
| `HeuristicSolver` | `My project/Assets/Scripts/V2/Generation/HeuristicSolver.cs` | Propagation simulation (“no-guess” human fairness signal) |
| `DifficultyRater` | `My project/Assets/Scripts/V2/Generation/DifficultyRater.cs` | Weighted difficulty score → Easy/Medium/Hard/Expert |
| `CandidateScorer` | `My project/Assets/Scripts/V2/Generation/CandidateScorer.cs` | Soft quality: progression, pacing, recoverability |
| `LevelRepository` | `My project/Assets/Scripts/V2/Core/LevelRepository.cs` | Entry point: `BuildLevels()` → five `LevelData` objects for gameplay |
| `GameManager` | `My project/Assets/Scripts/V2/Core/GameManager.cs` | Loads levels, enforces win rule: all numbers placed + board full + matches solution |

Extended reference: `Docs/07_procedural_generation_profiles.md`.

#### End-to-end pipeline (what happens per candidate level)

```mermaid
flowchart TD
    A[Profile + seed] --> B[Pick grid template]
    B --> C[Normalize topology]
    C --> D[Select covering slots]
    D --> E[Build digit map + NumberEntry list]
    E --> F[Distinct values per length]
    F --> G[Starter anchors by tier]
    G --> H[PuzzleIntegrityChecker]
    H --> I[LevelValidator hard checks]
    I --> J[HeuristicSolver + DifficultyRater + CandidateScorer]
    J --> K{Pass all gates?}
    K -->|yes| L[Add to sample pack]
    K -->|no| M[Try next seed variant]
    M --> A
```

**Topology steps (before numbers):**

1. Pick a curated template mask for the profile size.
2. `NormalizeGridDisallowLengthTwo` — no illegal 2-cell white runs.
3. `ReduceBlackDensity` — dark-cell ratio inside profile range.
4. `EnsureAtLeastOneSevenSlot` — at least one 7-digit lane exists.
5. `SelectCoveringSlots` — greedy cover so **every white cell** belongs to at least one selected slot (length 3–7 budgets per tier).
6. `SealUncoveredWhiteCells` if needed — board is playable and fully coverable.

**Number + fairness steps:**

7. `TryBuildUniqueEntriesFromSlots` — random digit grid projected into slots; reject unless **exactly one** complete assignment exists (backtracking, early stop at 2).
8. `BuildAnchors` — tier-based starter digits (Easy/Medium: anchors only; Hard/Expert: 1–2 full starter sequences, no mixed mode).
9. `PuzzleIntegrityChecker.Validate` — mandatory gates (see table below).
10. `LevelValidator` + `HeuristicSolver` + soft scores — only the best passing candidate is kept per request.

#### `PuzzleIntegrityChecker` — mandatory design contract

These are the rules you asked for; generation **rejects** any candidate that fails:

| Rule | Check |
|------|--------|
| Exactly one solution | `CountCompleteSolutions(...) == 1` under starter anchors |
| One location per panel number | Each number fits **exactly one** geometric slot on the full grid (its authored slot) |
| Every number required | `numbers.Count == selectedSlots.Count`, 1:1 slot binding |
| No empty white cells after full placement | Authored solution digits cover **all** `.` cells |
| No duplicate panel labels | Distinct values globally and per length bucket |

#### Deterministic sample pack (the five submission levels)

`LevelGenerator.GenerateSamplePack()` always requests:

| Level index | Board | Target tier | Seed |
|-------------|-------|-------------|------|
| 1 | 11×11 | Easy | `11107` |
| 2 | 12×12 | Medium | `12029` |
| 3 | 12×12 | Hard | `12173` |
| 4 | 13×13 | Hard | `13091` |
| 5 | 13×13 | Expert | `13211` |

`LevelRepository.BuildLevels()` converts the pack to `LevelData` (re-indexed 1–5). If the factory fails for a slot, it retries more seed variants; last resort is a guaranteed 12×12 fallback generator, then an emergency covering grid.

#### Runtime hook (how gameplay receives the five levels)

1. `GameBootstrap.Awake()` → `GameManager.Initialize()`.
2. `LevelRepository.BuildLevels()` runs the generator once.
3. `GameManager` stores the list and loads level 1.
4. Win: every number in the panel is used, board has no empty white cells, live digits match the authored solution map.
5. “Next level” cycles through all five indices.

No separate level file is required for WebGL: the **WebGL build contains the generator code**, and the same five seeds run in the browser.

---

## 5. Booster randomness management (hints & magic wand)

### 5.1 The problem with pure random boosters

If hints pick a random empty cell, they often reveal low-value information. Players perceive the game as arbitrary: “why that cell?” In a logic puzzle, perceived fairness is part of the product.

So randomness is not removed—it is **bounded** and **weighted**.

### 5.2 Hint weighting — logic behind each term

Base score starts at 1.0 for any empty cell, then:

| Boost | Value | Reason |
|-------|-------|--------|
| Cell belongs to selected number’s viable slots | +4.0 | Hints should reinforce the player’s current intent, not derail it |
| Unresolved numbers crossing this cell | +1.35 each | High-impact cells unlock multiple future deductions |
| Cell appears in active placement preview | +1.2 | Supports the mental model the player is already building |
| Tiny random jitter | +0.0–0.2 | Prevents identical runs from feeling robotic |

Then a weighted roulette selects the cell.

**Design intent:** hints teach *how* to think, not just *what* digit to copy.

### 5.3 Magic wand weighting — logic behind each term

The wand chooses an unplaced number and a target slot, then animates placement.

Scoring favors candidates that:

- fill empty cells in the chosen slot (progress),
- intersect many still-unresolved numbers (unlock crossings),
- can replace conflicting placements when needed (higher weight for more conflicts resolved),
- prefer the authored slot location (+1.25) so the assist matches designer intent,
- add small jitter (+0.0–0.25) for variety.

**Design intent:** wand is a **recovery accelerator**, not a skip button. It should nudge the puzzle forward along a high-value line, not teleport to a random correct state unrelated to player context.

### 5.4 Generation-side randomness (separate from boosters)

During level generation:

- multiple seed variants explore neighboring templates,
- digit perturbation removes duplicate values per length,
- blueprint seeds for submission are fixed so reviewers get stable content.

**Rule of thumb:** randomness is for **variety** in content factory; controlled weights are for **fairness** in player assistance.

---

## 6. Typography and WebGL presentation polish

WebGL runs in browsers with unpredictable DPI scaling. TextMeshPro can look soft when font sizes land on fractional pixels.

Changes were presentation-only (gameplay untouched):

- centralized typography setup for all UI labels,
- explicit SDF font material with sharper face settings (reduced outline/underlay softness, higher sharpness),
- rounding auto-sized font sizes to integers,
- canvas pixel alignment and higher dynamic pixels-per-unit for UI scaling.

**Why this matters for submission:** reviewers often play in a browser tab, not the Unity editor. Sharp UI signals craftsmanship and reduces eye strain during number scanning.

---

## 7. AI-assisted workflow — honest retrospective

| Stage | AI contribution | My verification |
|-------|-----------------|-----------------|
| Architecture | suggested module boundaries | play mode + refactor tests |
| Generator | drafted heuristic loops | seed regression + solver counts |
| UI bootstrap | faster layout iteration | resolution + input testing |
| Documentation | first drafts of reports | edited for accuracy and voice |

The outcome I wanted to demonstrate is not “AI wrote a game.” It is **AI shortened the loop** while I kept puzzle responsibility human-led and machine-verified.

---

## 8. Future work — product direction I would ship next

### 8.1 Daily puzzle

- One global seed per calendar day (deterministic board + number pool).
- Leaderboards on time, hints used, wand used.
- Shareable daily seed for community comparison.

This fits the factory I already built: daily content is “select seed for date → run QA gates → publish.”

### 8.2 League system (retention)

- Skill rating from solve quality (time, boosters, mistakes).
- Weekly seasons with promotion/relegation bands.
- Server-side replay validation using the same backtracking rules (anti-cheat).

Puzzle integrity tooling becomes live-ops infrastructure, not just offline QA.

### 8.3 Adaptive generation

- Telemetry on where players use wand/hint → tune weights and profiles.
- Cohort-specific difficulty (casual vs expert tracks).
- Recommendation for next level based on recent branching metrics.

### 8.4 Authoring improvements

- Visual editor overlay for anchors and slot masks.
- Explainable solver traces (“this slot forced because only 583 fits”).

---

## 9. Limitations (transparent)

- Visual/audio parity with the commercial app was out of scope (animations, haptics, store monetization loops).
- WebGL build time is machine-dependent; first build after script changes can take several minutes.
- Difficulty coefficients and tier thresholds are tuned empirically; they should be recalibrated with real player telemetry at scale.

---

## 10. Closing

I am submitting a **puzzle production system**, not just five levels in a scene. The important technical outcome is the pairing of:

- **structural validation** (geometry, intersections, slot coverage),
- **assignment uniqueness** (no panel-swap ambiguity),
- **human fairness signals** (propagation-based no-guess scoring),
- **weighted boosters** (helpful, not arbitrary),
- **browser-ready delivery** (WebGL).

That combination is what makes the case study faithful to Crossnumbers’ logic-first identity while showing how AI-assisted development can still produce disciplined, testable game content.


