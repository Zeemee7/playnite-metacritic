# 0002: Conservative, opt-in access to Metacritic

## Context
Metacritic is operated by Fandom. Fandom's Terms of Use prohibit unauthorized scraping/data mining and automated means of gathering content, and restrict use to personal, non-commercial purposes. There is no public official Metacritic API exposing game scores. At the same time, the project's goal is to fetch Metacritic's Metascore and User Score for games in a user's Playnite library.

## Options
- **Use an official Metacritic API**
  - Pros: clear legal basis.
  - Cons: no self-serve API exists for games (Fabric Origin's licensed API covers movie/TV Metascores only), so this is not implementable.
- **Use a third-party scraper API or bundled dataset**
  - Pros: simple client code, no direct requests from the user.
  - Cons: still unauthorized scraping/harvesting, adds a paid third-party dependency and hides the legal problem rather than respecting it.
- **Do not fetch anything**
  - Pros: no terms-of-use risk.
  - Cons: fails the project's core goal.
- **User-initiated, low-volume, policy-respecting lookups**
  - Pros: fulfills the goal for personal use; gives the user control and transparency; minimizes load and data handling.
  - Cons: automated access may still be restricted by Metacritic's Terms of Use; users must decide whether their use is permitted or obtain permission.

## Decision
Implement the last option with strict safeguards, and make the limitation explicit to users:
- Online lookups are **disabled by default**. The user must explicitly enable them in the plugin settings after being shown a summary of Metacritic's terms and links to the Terms of Use and `robots.txt`.
- The plugin requests only individual public `/game/<slug>/` HTML pages (with `?platform=<platform>` when a platform is selected, see 0019) plus `robots.txt` once per session. It never uses `/search`, sitemaps, review pages, user profiles or internal APIs.
- It honors the selected group of Metacritic's `robots.txt` (longest-prefix matching, `Allow` wins ties, fail closed if `robots.txt` cannot be retrieved) and skips disallowed paths.
- It sends an identifying `User-Agent` with the project URL, `Accept-Language: en-US`, and enforces a serialized minimum delay between requests (default 2 seconds, minimum 1 second).
- It stops on HTTP 401/402/403/429 or cross-host redirects and does not retry, rotate identities, or bypass any access control.
- It extracts only the two aggregate scores (facts) and stores only successfully found scores and a timestamp in a local cache (default 7 days, minimum 1 day), never review text, full pages or negative lookup results. No Metacritic content is redistributed by the repository or release artifacts.
- Documentation states that the plugin is unaffiliated with Metacritic/Fandom and that users are responsible for personal, non-commercial use in line with the Terms of Use or for obtaining permission.
