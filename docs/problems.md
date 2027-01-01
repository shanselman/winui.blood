# Known problems

What we ran into with Blood on Windows, and what to do about it. Every row still applies to Blood 0.0.30: each issue is still open, and 0.0.30 changed nothing these rows depend on. We retested the `VCRUNTIME140.dll`, package, atomics and `@indirect` layer rows on it. Issues were last read on 1 January 2027.

| Problem | What to do | Blood issue |
|---|---|---|
| Programs don't start on a clean PC: `VCRUNTIME140.dll` is missing | Ship the file beside your exe. See [shipping](shipping.md) | [#1470, "Windows: programs need VCRUNTIME140.dll, which Windows does not come with"](https://github.com/anomalyco/blood/issues/1470). Others have tested a fix that links it in, and the project is deciding |
| COM and WinUI libraries can't be packages | Copy them into your workspace. See [sharing code](sharing-code.md) | [#3764, "Let the root approve `std.Unsafe` for a fetched package…"](https://github.com/anomalyco/blood/issues/3764) |
| `needs { std.Unsafe }` spreads to everything that touches a control | Keep your app's own logic in functions that don't, like `greeting` in hello-winui | Also #3764, above |
| You can't set an application manifest, so no administrator prompt | For sharp text, call `SetProcessDpiAwarenessContext`, as `winui.run` does. We know of no way to get the prompt | A comment on [#1162, "Windows: allow setting app icon and VS_VERSION_INFO…"](https://github.com/anomalyco/blood/issues/1162). The icon and version parts of that issue now work |
| Files can't be included in the program, so XAML sits in a string | Keep XAML in a `const` at the top of the file | [#1547, "No way to put a file of the package into the program at build time"](https://github.com/anomalyco/blood/issues/1547) |
| Enums can't have chosen numbers | The generator makes a one-field struct with named constants. It's still its own type, but `match` doesn't work on it | [#5384, "Support C layout features needed for a win32metadata projection…"](https://github.com/anomalyco/blood/issues/5384) |
| `@indirect` can't take a typed function address | Declare it as `u64` and pass `address.raw()` | [#567, "`@indirect` `extern service` rejects `std.ffi.CFn`…"](https://github.com/anomalyco/blood/issues/567) |
| Builds can fail in very deep folders | Keep your project's path short | [#2108, "Windows: installed blood.exe fails with "I/O errno 2" on projects >= ~93 chars…"](https://github.com/anomalyco/blood/issues/2108). We haven't hit this ourselves |
| `blood lint` can call a private callback dead code when only Windows calls it | Make the callback `pub` | [#10818, "A private `@c_fn` used only through `@c_symbol` is reported as dead…"](https://github.com/anomalyco/blood/issues/10818) |
| No atomic operations on memory Windows gave you | Use a Windows lock, as `change_count` in [delegate.blood](../winrt/src/delegate.blood) does | [#4157, "Atomic loads and stores through `std.ffi.Ptr`…"](https://github.com/anomalyco/blood/issues/4157) |
| A confusing error when a helper provides a layer that uses `@indirect` | Provide the layer in `main`, a test or a `@c_fn`, with `std.Unsafe` in the same `provide` block | [#2383, "Windows: a layer that calls `std.os.lstat_bytes` can't be provided anywhere…"](https://github.com/anomalyco/blood/issues/2383) |

## Things that surprised us

- **`std.Unsafe` can't cross threads.** Look up the addresses first, then use only `shareable` services in the other thread.
- **A service with `@indirect` calls can't be provided without `std.Unsafe`.** List both in one block: `provide { std.Unsafe, X } { … }`. Before Blood 0.0.28 this took two nested blocks, so you may still see that in older code.
- **There's no `println`.** `std.sys.Stdio.eprintln` is the short way to print, and it goes to stderr. For stdout, use `write_out`, which can fail.
- **`IPersistFile.Save` wants a full path.** A bare file name gives "The parameter is incorrect."

## Limits of this repo

- **Tested on one PC,** running Windows 11 x64. ARM64 and Windows 10 are untested. `winui.run` needs Windows 11.
- **You release objects yourself.** The compiler doesn't notice if you forget. Blood's `linear` types could make it notice, but handles kept in app state or passed to other threads would be harder to write. We left that for later.
- **Every call that isn't on a type's main interface asks for the right one first.** That's safe but slower than keeping it, and it hasn't mattered for UI work.
- **A Blood trap in an event handler ends the program,** as it does anywhere else in Blood.
- **No MSIX packaging, signing or Store support.**
