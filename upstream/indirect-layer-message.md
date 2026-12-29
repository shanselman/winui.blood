> **Draft. Not filed.**

# [compiler] A helper that provides a layer with an `@indirect` service is told to hold the wrong service

**Version:** `blood 0.0.26 (#2be6ca2d, store vintage #33f2e756)`, Windows 11 x64

A helper may provide a layer when it holds what the layer needs. If one of those needs is a service with an `@indirect` operation, the layer is refused, and the message doesn't mention `@indirect`.

`package.blood`

```blood
Package { name: "probe", entry: "probe.main", ffi: Ffi { symbols: ["@indirect"] } }
```

`probe.blood`

```blood
namespace probe
service S { fn v() -> u64 }
extern service V { @indirect fn c(fp: u64) -> u64 }
layer Real(): S needs { V } { fn v() -> u64 { V.c(1) } }
fn h() -> u64 needs { std.Unsafe, V } { provide { Real } { S.v() } }
pub fn main() needs { std.sys.Stdio } { std.sys.Stdio.eprintln("ok") }
```

`blood check` prints:

```text
[check] rejected service_wiring: cannot provide layer `probe.Real` in a non-entry function without holding its service: declare `needs { probe.S }` on this function (naming the service, not the layer `probe.Real`), or wire `provide { probe.Real }` at `main` / `test` (probe.h) at probe.blood:5:41 (expr 0)
```

**What makes it confusing:** `h` already holds everything `Real` needs. Following the first suggestion, `needs { probe.S }`, asks the caller for the thing `h` is trying to build.

**Control:** make `c` an ordinary function (`fn c(fp: u64) -> u64 = "abs"`, with `"abs"` in `symbols`). The same helper then passes, even if `Real` also needs `std.Unsafe`.

**Expected:** if the refusal is intended, a message that names the `@indirect` service as the reason. The version of this for `main` and tests already does: "its `@indirect` ops call raw addresses".

**Related, but different:** #4699 (closed) covers `main` and tests. #2735 covers an entry that isn't called `main`. #10017 is about test helpers that hold nothing.
