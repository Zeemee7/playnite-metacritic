# 0003: Resolve games via attached links and derived slugs, not search

## Context
Playnite games need to be matched to a Metacritic game page. Metacritic's `/search` endpoint is disallowed by `robots.txt` and is an additional source of automated queries. Game titles do not always map cleanly to Metacritic's URL slugs.

## Options
- **Use Metacritic's search endpoint**
  - Pros: best fuzzy matching.
  - Cons: explicitly disallowed by `robots.txt`; extra requests and scraping surface.
- **Download Metacritic's game sitemap and build a local index**
  - Pros: offline matching after one download.
  - Cons: bulk harvesting of the catalogue, large and fragile, contrary to the minimal-footprint approach.
- **Require every user to configure a URL per game**
  - Pros: precise.
  - Cons: unusable for large libraries; violates the "configuration only in settings UI" simplicity.
- **Prefer an existing Metacritic link on the Playnite game, fall back to a derived slug**
  - Pros: no search requests; respects existing user data; title normalization matches common Metacritic slugs (lowercase, accents removed, apostrophes dropped, `&` -> `and`, punctuation collapsed to hyphens).
  - Cons: ambiguous or localized titles may not be found; users can attach a Metacritic link to fix a mismatch.

## Decision
Use existing Metacritic game links (supporting current and legacy URL shapes) first, then derive slug candidates from the title (an `&` title also tries the variant without `and`). After the exact title slug fails, first try arabic/roman numeral-converted variants as described in 0015, then edition-stripped fallback variants as described in 0010. Never call the search endpoint. If no candidate resolves, return "not found" and let the user add a Metacritic link to the game.
