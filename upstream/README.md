# Drafts for the Blood project

> **Nothing here has been filed.** Scott decides whether to send any of it.

Blood's pull request template says the project takes issues, not outside pull requests. So test results and small reproductions are the way to help.

Each draft was reproduced on Blood 0.0.26 (`#2be6ca2d`), on Windows 11 x64. Issues and their comments were searched on 29 December 2026.

| Draft | Kind | What it adds |
|---|---|---|
| [indirect-layer-message.md](indirect-layer-message.md) | New issue | No report mentions this case |
| [atomics-on-c-memory.md](atomics-on-c-memory.md) | New issue | One large request mentions atomics in general. This asks for one small thing |
| [comments.md](comments.md) | Comments on three existing issues | Windows evidence that those threads don't have |

[fetched-packages.ps1](fetched-packages.ps1) reproduces the package results.

**Checked and not worth filing,** because someone already has: the missing `VCRUNTIME140.dll`, application manifests, embedded files, enum numbers, and `std.Unsafe` in packages. [Known problems](../docs/problems.md) links to each.
