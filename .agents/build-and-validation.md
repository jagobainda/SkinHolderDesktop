# Build and validation

Run commands from the repository root. [global.json](../global.json) pins the SDK
feature band; CI uses the .NET SDK matching it
([ci.yml](../.github/workflows/ci.yml)). The app targets Windows only.

There is no test project. Validation is the CI gates below plus checking the
change manually in the app when behavior changes.

```powershell
dotnet restore SkinHolderDesktop.sln
dotnet format SkinHolderDesktop.sln --verify-no-changes --verbosity diagnostic
dotnet build SkinHolderDesktop.sln --no-restore --configuration Release
dotnet list SkinHolderDesktop.sln package --vulnerable --include-transitive --format json --output-version 1
```

- Formatting is its own gate. To fix it, run `dotnet format SkinHolderDesktop.sln`
  and verify again.
- The vulnerability command only prints a report. CI parses its JSON and fails if
  any top-level or transitive package lists vulnerabilities; inspect the output.
- Release publishing and Velopack packaging are maintainer tasks done with
  [build-release.ps1](../scripts/build-release.ps1) and documented in
  [Comandos.md](../SkinHolderDesktop/Comandos.md). Do not run or change them in
  feature work, and do not edit `Version`, `FileVersion` or `AssemblyVersion`.
