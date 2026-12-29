> **Draft. Not filed.**

# [std] Atomic add and compare-exchange through a `MutPtr`, behind `std.Unsafe`

**Version:** `blood 0.0.26 (#2be6ca2d, store vintage #33f2e756)`, Windows 11 x64

**Problem**

Some C interfaces need an atomic counter inside memory that both sides can see. COM is the common one on Windows: every object carries its own reference count, and any thread may change it.

`std.sync.Atomic<T>` can't be placed at an address. Blood has the operation, but keeps it private:

```blood
namespace probe
pub fn main() { provide { std.Unsafe } { let _ = std.rt.atomic_fetch_add_at<u64>(4096, 1, std.sync.Ordering.AcqRel) } }
```

```text
[load] rejected unbound_name: std.rt.atomic_fetch_add_at (probe.blood) at probe.blood:2:50
```

**Workaround**

Take an operating system lock around each change. It works but costs two extra calls each time. It's also easy to get wrong: a lock stored inside the object can be freed while another thread is still leaving it.

**Proposed behavior**

Something like this, for the integer types `Atomic` already supports:

```blood
pub fn MutPtr.fetch_add<T>(p: MutPtr<T>, v: T, order: std.sync.Ordering) -> T needs { std.Unsafe }
pub fn MutPtr.compare_exchange<T>(p: MutPtr<T>, expected: T, desired: T, ok: std.sync.Ordering, fail: std.sync.Ordering) -> (T, bool) needs { std.Unsafe }
```

**Related:** #8832 asks for atomics as one part of a much larger systems-programming proposal.
