# 0009: Never cache "not found" lookup results

## Context
The score cache originally persisted both successful lookups and "not found" (HTTP 404/410) results for the configured retention period (default 7 days). A single transient 404—for example from an edge/CDN hiccup, a temporary outage, or a game lookup before its page became available—therefore made the plugin keep reporting a game as "not found" long after its Metacritic page existed (a reported example was "Hello Neighbor", which exists at `https://www.metacritic.com/game/hello-neighbor/`). There is no refresh button in the UI, so users had no obvious way to clear the stale result.

## Options
- **Cache "not found" for the full retention period**
  - Pros: fewest requests for games that genuinely have no Metacritic page.
  - Cons: any transient 404 turns into a multi-day false negative; looks like a matching bug; no obvious recovery.
- **Cache "not found" for a short time (e.g. one hour)**
  - Pros: reduces repeat requests while limiting staleness.
  - Cons: still shows false negatives within the window; adds another hidden timeout and extra complexity.
- **Never cache "not found" results; cache only successful lookups**
  - Pros: every explicit sync or metadata lookup rechecks unresolved games and immediately recovers from transient failures; legacy negative entries can simply be ignored on load; rate limiting still protects Metacritic.
  - Cons: repeatedly synchronizing a large library with many unmatched games makes one not-found request per game per sync.

## Decision
Cache only successful lookups with at least a valid page result. Do not persist HTTP 404/410 or other failures. Ignore and eventually drop legacy cache entries whose `found` flag is `false`. Explicit lookups for games that are not found are retried on the next lookup/sync, while rate limiting and robots.txt enforcement continue to apply to those requests.
