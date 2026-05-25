# AI-Assisted Development Workflow

## Tools used
- ChatGPT/Cursor for:
  - architecture decomposition,
  - equation engine design,
  - level-schema and validation strategy,
  - submission documentation structure.

## Human-in-the-loop control
- Every generated subsystem was reviewed before integration.
- Equation set quality was validated with a separate offline script.
- Non-obvious assumptions were documented explicitly in reverse-engineering notes.

## Prompt strategy (high signal)
1. Decompose app mechanics to implementation primitives.
2. Produce deterministic validation logic instead of heuristic checks.
3. Use data-driven content files for level scalability.
4. Add integrity guards to prevent content bugs.
5. Generate submission docs mapped directly to brief requirements.

## Verification steps performed
- JSON structure verification via runtime parser compatibility assumptions.
- Equation residual verification for all 5 levels via `Docs/validate_levels.py`.
- Architecture audit against brief:
  - grid placement support,
  - intersection validation,
  - equation balancing,
  - level progression.

## Why this is strong AI usage
- AI accelerated implementation and documentation.
- Critical correctness was enforced with deterministic checks and local validation.
- The process demonstrates engineering judgement, not blind copy generation.
