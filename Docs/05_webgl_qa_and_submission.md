# WebGL QA and Submission Checklist

## Functional QA
- [ ] All 5 levels load from `levels.json` in correct order.
- [ ] Locked cells cannot be modified.
- [ ] Cell edits trigger immediate equation-state refresh.
- [ ] Invalid equations are visibly distinguishable in UI.
- [ ] Solved state only appears when board is complete and all residuals are zero.
- [ ] Next/Previous level navigation preserves expected behavior.

## Edge-case QA
- [ ] Clearing a cell reverts dependent equation statuses to incomplete/invalid appropriately.
- [ ] Division-by-zero inputs are handled safely (no crashes).
- [ ] Out-of-range inputs (`<0`, `>9`) are rejected.
- [ ] Reset/retry flow restores initial locked and empty states.

## WebGL QA
- [ ] Build succeeds with no blocking console errors.
- [ ] Canvas scales correctly on common desktop resolutions.
- [ ] Keyboard/mouse inputs both function for entry flow.
- [ ] Gameplay remains responsive after repeated level changes.

## Packaging for submission
- [ ] Include `Build/WebGL` output folder or a hosted link.
- [ ] Include `Docs/01..05` documentation files.
- [ ] Include a brief top-level summary (`submission_summary.md`).
- [ ] Mention AI tooling and validation methods explicitly.
