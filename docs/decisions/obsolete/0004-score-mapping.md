> **Obsolete:** Superseded by [0016: Score mapping and clearing scores reported as "tbd"](../0016-score-mapping-and-tbd-clearing.md). Metacritic reporting "tbd" now clears the corresponding existing Playnite score instead of leaving existing scores unchanged.

# 0004: Score mapping into Playnite fields

## Context
Playnite stores `CriticScore` and `CommunityScore` as `int?` on a 0-100 scale. Metacritic publishes the Metascore on 0-100 and the User Score on 0-10 (one decimal). The requirement is that Playnite's Critic Score comes from Metacritic's Metascore and Playnite's Community Score comes from Metacritic's User Score.

## Options
- **Store Metacritic User Score as-is (0-10) in Community Score**
  - Pros: no conversion.
  - Cons: wrong scale for Playnite's 0-100 field and inconsistent with critic scores.
- **Scale Metacritic User Score from 0-10 to 0-100 for Community Score by multiplying by 10 and rounding**
  - Pros: preserves Playnite's expected scale and compares sensibly with critic scores; 8.4 becomes 84.
  - Cons: loses the decimal precision of the original display, which Playnite's integer field cannot store anyway.
- **Leave missing scores as null instead of zero**
  - Pros: avoids fake "0" scores for unreleased/unscored games.
  - Cons: none significant.

## Decision
Map Metacritic's Metascore directly to `MetadataField.CriticScore` (integer 0-100). Map Metacritic's User Score to `MetadataField.CommunityScore` by clamping to 0-10, multiplying by 10, and rounding half away from zero to the nearest integer (0-100). Only these two metadata fields are provided. Missing or non-numeric ("tbd") values stay `null`; synchronization only overwrites scores that Metacritic actually provides. No other Metacritic metadata is imported.
