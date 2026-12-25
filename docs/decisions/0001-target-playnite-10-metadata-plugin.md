# 0001: Target Playnite 10 with a C# metadata plugin

## Context
Playnite extensions can be scripts or plugins. Scripts cannot provide metadata sources, and the plugin must integrate with Playnite's standard metadata download, settings, notifications, logging and menus. At the time of implementation, Playnite 10 (10.68) is the current stable release; Playnite 11 is still in alpha with a rewritten, incompatible SDK.

## Options
- **Playnite 10 `MetadataPlugin` in C# targeting .NET Framework 4.6.2**
  - Pros: supported stable SDK (`PlayniteSDK` 6.20.0), metadata provider integration, settings, menus, notifications and logging APIs, reliable tooling and existing user base.
  - Cons: Windows-only .NET Framework/WPF; the plugin uses Playnite's older SDK and needs a small reflection adapter for status bar progress.
- **Playnite 11 plugin on .NET 10**
  - Pros: modern runtime and SDK.
  - Cons: alpha-only, breaking API (still changing), not usable by stable Playnite users.
- **PowerShell script**
  - Pros: simple distribution.
  - Cons: cannot implement a metadata provider; PowerShell extension support is being removed.

## Decision
Use a C# `MetadataPlugin` targeting `.NET Framework 4.6.2` with `PlayniteSDK` 6.20.0, packaged as a Playnite metadata provider (`Type: MetadataProvider`). Revisit the target once Playnite 11 is stable and the SDK is frozen.
