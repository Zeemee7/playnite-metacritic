# 0010: Fall back to edition-stripped title slugs

## Context
Playnite game titles often include edition or version qualifiers that are not part of Metacritic's URL slug. Real examples from a user's library:
- `Hello Neighbor Alpha Version` → `hello-neighbor-alpha-version` returns HTTP 404, while `hello-neighbor` exists.
- `Quake II (Original)` → `quake-ii-original` returns 404, while `quake-ii` exists.
- `The Talos Principle: Gold Edition` → `the-talos-principle-gold-edition` returns 404, while `the-talos-principle` exists.

Deriving only the exact title slug caused these games to be reported as "not found" even though the Metacritic page exists. Metacritic's search endpoint cannot be used because `robots.txt` disallows it.

## Options
- **Require the user to add a Metacritic link per affected game**
  - Pros: precise and already supported.
  - Cons: manual work; users do not know why matching failed; common edition suffix cases appear broken.
- **Use Metacritic search**
  - Pros: best fuzzy matching.
  - Cons: disallowed by `robots.txt` and contrary to the policy decision in 0002/0003.
- **Try edition-stripped title variants as fallback candidates after the exact slug**
  - Pros: fixes common library title mismatches automatically while keeping exact matches first; no extra request when the exact page exists; no new configuration.
  - Cons: a 404 on the exact slug costs one extra rate-limited request; stripping ambiguous qualifiers (e.g. a parenthetical year) could fall back to a base game page, though users can override with an attached Metacritic link.

## Decision
Keep the exact normalized title slug(s) first (followed by the numeral-converted variants from 0015), then try up to a small number of fallback slugs derived by repeatedly removing:
- trailing parenthetical/bracketed qualifiers such as `(Original)` or `(2023)`, and
- known trailing edition/version phrases such as `Alpha Version`, `Beta`, `Enhanced`, `Gold Edition`, `Deluxe Edition`, `Remastered`, `Director's Cut`, etc.

Candidates remain deduplicated and capped. An attached Metacritic link always takes precedence. The parser was also aligned with real unscored pages that use `data-testid="global-score-tbd"` instead of `global-score-value`, so existing pages without scores yet (e.g. *DOOM I Enhanced*) are recognized and treated as found with null scores rather than as parse errors.
