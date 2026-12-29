# Drafts for the Blood project

> **Nothing here has been posted.** Scott decides whether to send any of it.

Blood's pull request template says the project takes issues, not outside pull requests. So test results and small reproductions are the way to help.

**We have no new issues to report.** Everything we found already has one. [comments.md](comments.md) has four draft comments, each adding something its thread didn't have when we read it on 29 December 2026:

| Issue | What our comment adds |
|---|---|
| [#3764, "Let the root approve `std.Unsafe` for a fetched package, and let a package keep it out of its public API"](https://github.com/anomalyco/blood/issues/3764) | COM, WinRT and WinUI are affected, and splitting the library doesn't help |
| [#347, "Support zero-C runtime-loaded C-plugin / GDExtension bindings"](https://github.com/anomalyco/blood/issues/347) | Tables filled with `@c_symbol` addresses work in an ordinary program |
| [#4157, "Atomic loads and stores through `std.ffi.Ptr`, for memory mapped with `mmap`"](https://github.com/anomalyco/blood/issues/4157) | COM reference counts need this too |
| [#2383, "Windows: a layer that calls `std.os.lstat_bytes` can't be provided anywhere, though it passes for Linux"](https://github.com/anomalyco/blood/issues/2383) | A way to provide the layer on 0.0.26, and a reproduction that uses only `@indirect` |

Read each thread again before posting, in case someone has said it since.

[fetched-packages.ps1](fetched-packages.ps1) reproduces the package results for #3764. Everything was tested on Blood 0.0.26 (`#2be6ca2d`), on Windows 11 x64.

[Known problems](../docs/problems.md) links to the other issues we ran into, where we have nothing to add.
