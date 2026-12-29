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

## For #4157: "[std] Atomic loads and stores through `std.ffi.Ptr`, for memory mapped with `mmap`"

https://github.com/anomalyco/blood/issues/4157

> COM on Windows is another case, and it needs only fetch-add. Every COM object carries its own reference count, and any thread may change it. When Blood implements an object for Windows to call, such as an event handler, that count sits in memory from `CoTaskMemAlloc`, so `SharedRwPin` doesn't fit.
>
> On 0.0.26, `std.rt.atomic_fetch_add_at` is still refused in a local `ffi` package (`unbound_name`). We take a Windows lock around each change instead. That costs two extra calls each time, and it's easy to get wrong: a lock kept inside the object can be freed while another thread is still leaving it.

## For #2383: "[compiler] Windows: a layer that calls `std.os.lstat_bytes` can't be provided anywhere, though it passes for Linux"

https://github.com/anomalyco/blood/issues/2383

> Two things that may help, both on 0.0.26 (`#2be6ca2d`), Windows 11 x64.
>
> **It can be provided in `main` now, inside `std.Unsafe`.** The original program is still refused, but this version passes `blood check` and runs:
>
> ```blood
> pub fn main() -> u8 {
>     provide { std.Unsafe } { provide { std.sys.Host, std.os.Libc } { provide { Raw } { Tick.tick() } } }
>     0
> }
> ```
>
> **`@indirect` alone causes the refusal in a helper.** This reproduces it without `std` file calls:
>
> ```blood
> // package.blood: Package { name: "repro", entry: "repro.main", ffi: Ffi { symbols: ["@indirect", "GetTickCount64"] } }
> namespace repro
> extern service V {
>     @indirect fn call(fp: u64) -> u64
>     @c_symbol("GetTickCount64") fn address() -> std.ffi.CFn<fn() -> u64>
> }
> service S { fn v() -> u64 }
> layer Real(): S needs { V } { fn v() -> u64 { V.call(V.address().raw()) } }
> fn h() -> u64 needs { std.Unsafe, V } { provide { Real } { S.v() } }
> pub fn main() needs { std.sys.Stdio } {
>     provide { std.Unsafe } { provide { V } { std.sys.Stdio.eprintln("${h()}") } }
> }
> ```
>
> `h` holds everything `Real` needs, and gets the same "non-entry function" message. It passes if `call` is an ordinary C function, or if `Real` needs only `std.Unsafe`. It also passes if `main` provides `Real` itself. So if the refusal is intended, naming the `@indirect` service in the message would explain it.

## Not needed for #1470: "Windows: programs need VCRUNTIME140.dll, which Windows does not come with"

https://github.com/anomalyco/blood/issues/1470

The Credential Explorer port has its own results for this issue, from linking a WinUI app with the proposed flags. Use those instead of a second comment from here.
