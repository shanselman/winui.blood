# Related Blood issues

These open issues in the [Blood project](https://github.com/anomalyco/blood) affect COM, WinRT and WinUI code. Here is what our testing on Blood 0.0.30 (`#29ac5249`), Windows 11 x64, adds to each.

| Issue | What we found |
|---|---|
| [#3764, "Let the root approve `std.Unsafe` for a fetched package, and let a package keep it out of its public API"](https://github.com/anomalyco/blood/issues/3764) | COM, WinRT and WinUI libraries can't be fetched as packages. Splitting one doesn't help, because `@indirect` calls are refused too. [fetched-packages.ps1](fetched-packages.ps1) reproduces this |
| [#347, "Support zero-C runtime-loaded C-plugin / GDExtension bindings"](https://github.com/anomalyco/blood/issues/347) | In an ordinary Windows program, tables of functions filled with `@c_symbol` addresses work. We haven't tried a DLL |
| [#4157, "Atomic loads and stores through `std.ffi.Ptr`, for memory mapped with `mmap`"](https://github.com/anomalyco/blood/issues/4157) | COM reference counts need an atomic add on memory that Blood didn't allocate. We use a Windows lock instead |
| [#2383, "Windows: a layer that calls `std.os.lstat_bytes` can't be provided anywhere, though it passes for Linux"](https://github.com/anomalyco/blood/issues/2383) | The layer can be provided in `main` with `std.Unsafe` in the same `provide` block, or in a helper that `needs { std.Unsafe, std.os.Libc }`. A layer that uses our own `@indirect` service is still refused in a helper, even one that holds everything the layer needs |

[Known problems](../docs/problems.md) lists everything we ran into, with workarounds.
