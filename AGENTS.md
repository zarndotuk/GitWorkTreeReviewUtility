# Project notes

- WinUI 3 (Windows App SDK, unpackaged, self-contained) desktop app targeting `net9.0-windows10.0.19041.0`.
- Build: `dotnet build -c Release` (defaults to Platform x64 / win-x64; use `-p:Platform=ARM64` for ARM).
- Output: `bin\x64\Release\net9.0-windows10.0.19041.0\win-x64\GitWorkTreeUtility.exe`.
- `repos.json` is local config (gitignored); `repos.sample.json` is the committed example. The app reads `repos.json` from the executable folder.
- No test project exists yet; verify by building and launching the exe.
- Publish: `dotnet publish -c Release` writes to `bin\x64\Release\net9.0-windows10.0.19041.0\win-x64\publish\`. That build is framework-dependent and needs the .NET 9 Desktop Runtime; the Windows App SDK runtime is bundled.
- `EnableMsixTooling` must stay `true`: without it, publish leaves out `GitWorkTreeUtility.pri` and the app crashes on startup with 0xC000027B.
