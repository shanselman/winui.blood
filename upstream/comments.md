> **Drafts. None of these have been posted.** Each would be a comment on an existing issue.

## For #3764: "Let the root approve `std.Unsafe` for a fetched package, and let a package keep it out of its public API"

https://github.com/anomalyco/blood/issues/3764

> COM, WinRT and WinUI on Windows are another case. We have a small library that opens a real WinUI 3 window from Blood with no C files. A COM method call reads an address from the object's table and calls it with `@indirect`, so nearly every function needs `std.Unsafe`.
>
> On 0.0.26, fetched from Git with `allow_ffi: true`:
>
> | Library | `blood check` |
> |---|---|
> | Calls `GetTickCount64` | ok |
> | Passes `EnumUILanguagesW` a callback listed in `allow_callbacks` | ok, and Windows calls it |
> | Reads through a `Ptr` | refused |
> | Has an `@indirect` call, without naming `std.Unsafe` | refused |
>
> The last one means a COM library can't be split so that only the app uses `std.Unsafe`. Part 1 of the proposal would be enough to publish ours. Part 2 would keep `std.Unsafe` out of every function that touches a button.
>
> For now, people copy the library into their workspace.

## For #347: "Support zero-C runtime-loaded C-plugin / GDExtension bindings"

https://github.com/anomalyco/blood/issues/347

> Some of this works today in an ordinary Windows program, in case it helps. On 0.0.26 we fill COM method tables with `@c_symbol` addresses of `@c_fn` functions, and WinUI calls through them.
>
> For point 1, when the C side passes a value back to each callback, a `std.hot` box works as the shared state: store its number where C keeps the callback's context, and open the box when called. That doesn't help with callbacks that take no context, like `on_init(level)`.
>
> We'd also welcome `@c_symbol` in `blood guide ffi`. Not tested: a DLL.

## For #1470: "Windows: programs need VCRUNTIME140.dll, which Windows does not come with"

https://github.com/anomalyco/blood/issues/1470

The Credential Explorer port has its own results for this issue, from linking a WinUI app with the proposed flags. Use those instead of a second comment from here.
