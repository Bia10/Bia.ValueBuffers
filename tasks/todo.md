# Current Task

- [x] Implement `P6` `AppendEnclosedJoin` max-count symmetry for enumerable sources.
- [x] Implement `P9` handler alignment overloads with parity to existing padding helpers.
- [x] Implement `P10` scoped direct span signatures and compile-proven helper-boundary coverage.
- [x] Update doc-test examples, regenerate synced docs, and write the `0.9.0` changelog entry.
- [x] Run formatting, analyzers, validation, and prepare reviewable commits.

# Planned Scope

- [x] Keep `P8` deferred in this batch; do not add by-value flow APIs unless explicitly reopened.
- [x] Reuse the existing `AppendJoin` and `AppendPadded` behavior rather than introducing a new formatting model.
- [x] Add focused tests for overflow semantics, interpolation alignment, and scoped-span helper usage.
- [x] Preserve the by-value-copy plus copy-back handler explanation in docs and changelog wording.
- [x] Commit the work in sensible reviewable slices after validation passes.

# Result

- [x] Implementation completed.
- [x] Validation completed.
- [x] Commits created for review.

- Validation passed: 261 tests, 0 failures.
- Release docs regenerated: `README.md` and `docs/PublicApi.md`.