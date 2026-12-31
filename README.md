# Management.Planing.Poker

Part of the D9bolic suite, split out from the monorepo (init commit: "monorepo segregation").

## Layout

- `src/` - product projects (nesting preserved)
- `tests/` - unit and integration tests
- `.azure-pipelines/` - CI pipelines (Azure DevOps YAML)
- `docs/` - product documentation (moved from the monorepo wiki)

## Build

```powershell
dotnet restore Management.Planing.Poker.sln
dotnet build Management.Planing.Poker.sln -p:SkipServiceCommands=true
dotnet test Management.Planing.Poker.sln
```

Cross-repository dependencies are declared as git submodules (see `.gitmodules` once populated).
