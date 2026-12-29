# Shows which kinds of Windows code Blood accepts in a package fetched from Git. Makes four tiny
# libraries in a temporary folder, then an app that fetches each one. Nothing leaves this PC.
$root = Join-Path ([IO.Path]::GetTempPath()) "blood-fetched-$PID"
function Write-File($path, $text) {
    $full = Join-Path $root $path
    New-Item -ItemType Directory -Force (Split-Path $full) | Out-Null
    [IO.File]::WriteAllText($full, $text)
}

$libraries = [ordered]@{
    'plain function' = @{
        ffi = 'symbols: ["GetTickCount64"]'
        code = 'pub extern service Win { fn uptime() -> u64 = "GetTickCount64" }
pub fn uptime() -> u64 needs { Win } { Win.uptime() }'
        main = 'provide { lib.Win } { std.sys.Stdio.eprintln("up for ${lib.uptime()} ms") }'
    }
    'plain callback' = @{
        ffi = 'symbols: ["EnumUILanguagesW", "lib_each"]'
        code = 'pub extern service Win {
    fn each_language(callback: std.ffi.CFn<fn(u64, u64) -> i32>, flags: u32, state: u64) -> i32 = "EnumUILanguagesW"
    @c_symbol("lib_each") fn callback() -> std.ffi.CFn<fn(u64, u64) -> i32>
}
@c_fn("lib_each")
pub fn each(name: u64, state: u64) -> i32 { std.hot.with_box_mut<u64, ()>(state) { mut n => n += 1 }; 1 }
pub fn languages() -> u64 needs { Win } {
    let count = std.hot.box_new<u64>(0)
    let _ = Win.each_language(Win.callback(), 0, count)
    std.hot.box_into_inner<u64>(count)
}'
        main = 'provide { lib.Win } { std.sys.Stdio.eprintln("Windows called back ${lib.languages()} time(s)") }'
        callback = 'lib_each'
    }
    'reading memory' = @{
        ffi = ''
        code = 'pub fn read(at: u64) -> u64 needs { std.Unsafe } { std.ffi.Ptr.from_raw<u64>(at).read() }'
        main = '()'
    }
    'calling a COM method' = @{
        ffi = 'symbols: ["@indirect"]'
        code = 'pub extern service Vtbl { @indirect fn release(fp: u64, this: u64) -> u32 }
pub fn release(fp: u64, this: u64) -> u32 needs { Vtbl } { Vtbl.release(fp, this) }'
        main = '()'
    }
}

$n = 0
foreach ($name in $libraries.Keys) {
    $l = $libraries[$name]
    $n++
    Write-File "lib$n/package.blood" "Package { name: `"lib`", src: `"src`", ffi: Ffi { $($l.ffi) } }`n"
    Write-File "lib$n/src/lib.blood" "namespace lib`n$($l.code)`n"
    Write-File "app$n/package.blood" "Package { name: `"app`", src: `"src`", entry: `"app.main`", ffi: Ffi {} }`n"
    Write-File "app$n/src/app.blood" "namespace app`npub fn main() needs { std.sys.Stdio } { $($l.main) }`n"

    "`n=== $name"
    Push-Location "$root/lib$n"
    "local:   $(blood check 2>&1 | Select-Object -First 1)"
    git init -q; git add . 2>$null; git -c user.name=test -c user.email=test@example.invalid commit -qm test; git tag v0.1.0
    Pop-Location

    Push-Location "$root/app$n"
    $url = 'file:///' + "$root/lib$n".Replace('\', '/')
    $callback = if ($l.callback) { '--allow-callback', $l.callback } else { @() }
    $null = blood pkg add $url --name lib --tag v0.1.0 --allow-ffi @callback 2>&1
    $check = [string](blood check 2>&1 | Select-Object -First 1)
    'fetched: ' + ($check -replace ' \(lib\..*')
    if ($check -eq 'ok: check') { "runs:    $(blood run app.main 2>&1)" }
    Pop-Location
}
Remove-Item -Recurse -Force $root
