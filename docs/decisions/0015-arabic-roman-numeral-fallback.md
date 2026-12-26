# 0015: Fall back to arabic/roman numeral-converted title slugs

## Context
Metacritic slugs sometimes spell sequel numbers differently from Playnite titles. Real examples:
- `Spellforce 3` → `spellforce-3` is not the Metacritic slug, while `spellforce-iii` exists.
- `Quake II` → `quake-ii` is not the Metacritic slug, while `quake-2` exists.

The requirements now define a clear fallback order: exact title slug, then arabic/roman numeral replacement, then edition/version suffix and trailing-parenthetical stripping. Titles can combine both cases (for example `Spellforce 3 Gold Edition`).

## Options
- **Convert numeral tokens only in the exact title stage**
  - Pros: minimal change; matches the two examples directly.
  - Cons: titles that also carry an edition suffix (`Spellforce 3 Gold Edition`) would fall back to `spellforce-3` and still miss `spellforce-iii`.
- **Generate all numeral and edition variants in one unordered pool**
  - Pros: simple generation.
  - Cons: may request an edition-stripped slug before a cheaper numeral conversion, contrary to the required precedence and wasting rate-limited requests.
- **Apply numbered stages in the required order, including numeral conversion on edition-stripped titles**
  - Pros: preserves the specified priority, resolves combined suffix/numeral cases, and keeps the existing candidate cap and deduplication so at most five rate-limited requests are made per game.
  - Cons: extra fallback candidates cost one request each only when earlier candidates return not found.
- **Use Metacritic search**
  - Pros: fuzzy matching.
  - Cons: disallowed by `robots.txt` and contrary to 0002/0003.

## Decision
Keep an attached Metacritic link first. For title-derived candidates, try in order:
1. exact normalized title slug(s),
2. numeral-converted variants of those slugs,
3. edition-stripped / parenthetical-stripped variants, and
4. numeral-converted variants of the stripped titles.

Numeral conversion operates on normalized hyphen-separated slug tokens. Standalone arabic numbers or canonical roman numerals from 1 to 50 are converted in the opposite notation (`spellforce-3` ↔ `spellforce-iii`, `quake-ii` ↔ `quake-2`); numbers outside this range (such as year-like `2077`), leading-zero tokens, and non-canonical roman forms are left unchanged to avoid nonsensical or wasteful lookups. Candidates remain deduplicated and capped at five, and existing Metacritic links still take precedence over every derived candidate. Unit, service and end-to-end sync tests cover the new ordering.
