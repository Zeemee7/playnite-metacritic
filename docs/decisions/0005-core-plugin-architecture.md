# 0005: Separate testable core from Playnite adapters

## Context
The plugin must compile for `.NET Framework 4.6.2` with WPF, but development and CI run on Linux. Network policy, parsing, caching and synchronization logic need fast automated tests without a Playnite installation or real Metacritic requests. Playnite also warns that plugin projects must not ship conflicting versions of assemblies Playnite already loads.

## Options
- **Single plugin project with logic mixed into plugin classes**
  - Pros: fewest files.
  - Cons: cannot meaningfully test outside Playnite on Linux; slow and brittle; network and settings entangled with UI.
- **Core library + plugin adapter project, with no third-party runtime dependencies**
  - Pros: logic targets `netstandard2.0` and runs under .NET 10 tests; Playnite-specific APIs, WPF, reflection and database access stay in a thin plugin layer; only BCL APIs are used (`HttpClient`, `DataContractJsonSerializer`, regex), avoiding assembly version conflicts in Playnite.
  - Cons: small mapping layer between core interfaces and Playnite APIs.

## Decision
Use two runtime projects: `MetacriticScore.Core` (`netstandard2.0`) containing settings, slug resolution, HTTP/robots/rate limiting, HTML/JSON-LD parsing, cache, lookup service and synchronization runner with small interfaces (`IMetacriticPageClient`, `IScoreCache`, `ISyncProgress`, `INotificationSink`, `IGameScoreWriter`, `IPluginLog`); and `MetacriticScore.Plugin` (`net462`, WPF) containing the `MetadataPlugin`, settings view, and Playnite adapters. Tests target `net10.0`, reference only Core, use fake HTTP handlers and synthetic fixtures, and include end-to-end tests across the real core components. The plugin `.pext` contains only the plugin and core assemblies (plus symbols), manifest and icon, not Playnite SDK or framework facades.
