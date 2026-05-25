# Crossnumbers Reverse-Engineering Report

## Source
- Reference app: [Crossnumbers - Puzzle Games](https://apps.apple.com/us/app/crossnumbers-puzzle-games/id6755718868)
- Public description indicates:
  - equation intersections must satisfy both horizontal and vertical constraints,
  - one unique solution per puzzle,
  - no guessing, only logic and arithmetic validation,
  - progression from addition/subtraction to multiplication/division and compound equations.

## Core mechanic decomposition
1. **Board model**
   - Rectangular grid with a subset of active numeric cells.
   - Each active cell can be part of one across and one down equation.
2. **Interaction loop**
   - Player selects a target cell and inputs a digit.
   - Immediate validation updates all equations touching that cell.
3. **Constraint system**
   - Every equation is balanced (`LHS == RHS`).
   - Intersections propagate constraints between across/down clues.
4. **Win condition**
   - All editable cells are filled.
   - Every equation residual is zero.

## UX behavior target (high fidelity)
- **Feedback timing**: immediate clue-state updates after each entry.
- **Error visibility**: invalid equations clearly highlighted without blocking entry.
- **Progressive help**: hints reveal exactly one cell value (optional extension).
- **Flow**: fast retry/reset, clear level completion state, and next-level transition.

## Fidelity assumptions captured for this implementation
- Digits are single-cell values (`0-9`) to keep interaction quick in WebGL.
- Equation evaluation supports `+ - * /` and parentheses.
- A level can include across/down clues plus additional cross-constraints to enforce uniqueness.
- Locked starter numbers are used to anchor puzzle logic and reduce ambiguity.

## Gap list (what to tune after visual comparison)
- Typography and spacing pass once final UI is laid out in Unity canvas.
- Animation and sound polish pass during QA stage.
- Hint UX and monetization loops are intentionally excluded from this case-scope.
