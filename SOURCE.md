# THPS5 PC Edition: source code

The complete source of the programs in the matching release.

- The runtime is [wipeout_pc](https://github.com/AbdelmoumenDeghbouche/wipeout_pc) at commit
  `fc68fb7`, with changes for Tony Hawk's Pro Skater 5. `THPS5-changes.patch` shows them against that commit.
  `patches/THPS5.xml` is new.
- `thps5-launcher` is the Windows launcher (C#, WPF, .NET Framework 4.8).

Left out, because the release neither contains nor needs them: the original project's launcher, its tests,
its package unpacker and its patches for other games. They are in the original repository.

## Building

- Runtime: follow the Windows instructions in `README-wipeout_pc.md` (MSYS2, CLANG64). The release was cross-built with
  Clang 20 against the MSYS2 CLANG64 libraries listed in the release's `licenses/LIBRARIES.txt`.
- Launcher: `dotnet build "thps5-launcher/THPS5 Launcher.csproj" -c Release` with the .NET 8 SDK from Microsoft.

## License

GNU GPL version 2 or later (`LICENSE`). Third-party code keeps its own licenses, in its own folders.
