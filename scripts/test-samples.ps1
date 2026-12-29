# Builds every sample, runs it and checks what it does. The two windows open for a few seconds.
# Pass a folder with -Screenshots to keep a picture of each window.
param([string]$Screenshots)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
$Element = [Windows.Automation.AutomationElement]
New-Item -ItemType Directory -Force build | Out-Null
$script:failed = 0

function Check($what, $ok, $detail) {
    if ($ok) { "  ok    $what" } else { $script:failed++; "  WRONG $what ($detail)" }
}
# Runs a program and returns everything it prints. Windows PowerShell treats stderr as errors.
function Run {
    $ErrorActionPreference = 'Continue'
    $program, $rest = $args
    & $program @rest 2>&1 | ForEach-Object { "$_" } | Out-String
}
function Build($sample) {
    $exe = "build\$sample.exe"
    $out = Run blood build "$($sample.Replace('-', '_')).main" --release -o $exe
    if ($LASTEXITCODE) { throw "$sample didn't build:`n$out" }
    (Resolve-Path $exe).Path
}
function RunConsole($sample) {
    $exe = Build $sample
    Push-Location build
    try { $out = Run $exe } finally { Pop-Location }
    Check "$sample exits with 0" ($LASTEXITCODE -eq 0) "exit $LASTEXITCODE, $out"
    $script:output = $out
}

# ── Windows, through UI Automation: the same route screen readers use ──

function Find($id, $by = 'AutomationId') {
    $property = if ($by -eq 'Name') { $Element::NameProperty } else { $Element::AutomationIdProperty }
    $found = $script:window.FindFirst('Descendants', [Windows.Automation.PropertyCondition]::new($property, $id))
    if (-not $found) { throw "The window has nothing called $id." }
    $found
}
function Do-Pattern($element, $name) { $element.GetCurrentPattern(("Windows.Automation.${name}Pattern" -as [type])::Pattern) }
function WaitFor($what, [scriptblock]$test) {
    $end = (Get-Date).AddSeconds(10)
    # An open list or dialog hides the rest of the window for a moment, so "not found" means wait.
    while (-not $(try { & $test } catch { $false })) {
        if ((Get-Date) -gt $end) { Check $what $false 'waited 10 seconds'; return }
        Start-Sleep -Milliseconds 100
    }
    Check $what $true
}
function Open($sample) {
    $script:app = Start-Process (Build $sample) -PassThru
    $end = (Get-Date).AddSeconds(30)
    do { Start-Sleep -Milliseconds 200; $app.Refresh() } until ($app.MainWindowHandle -ne 0 -or $app.HasExited -or (Get-Date) -gt $end)
    if ($app.HasExited -or $app.MainWindowHandle -eq 0) { throw "$sample didn't open a window." }
    $script:window = $Element::FromHandle($app.MainWindowHandle)
    Start-Sleep 1
}
function Close-App($sample) {
    if ($Screenshots) { Save-Picture (Join-Path $Screenshots "$sample.png") }
    (Do-Pattern $window Window).Close()
    $null = $app.WaitForExit(10000)
    Check "$sample closes with exit code 0" ($app.HasExited -and $app.ExitCode -eq 0) "exit $($app.ExitCode)"
}
function Save-Picture($path) {
    Add-Type -Namespace Native -Name Window -MemberDefinition '[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr target, uint flags);'
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    $r = $window.Current.BoundingRectangle
    $picture = [Drawing.Bitmap]::new([int]$r.Width, [int]$r.Height)
    $graphics = [Drawing.Graphics]::FromImage($picture)
    $target = $graphics.GetHdc()
    $null = [Native.Window]::PrintWindow($app.MainWindowHandle, $target, 2)
    $graphics.ReleaseHdc($target)
    $picture.Save($path)
}

'hello-win32'
RunConsole hello-win32
Check 'finds the system folder' ($output -match 'is a folder: true') $output
Check 'reports a Windows error' ($output -match 'error 3\.') $output

'hello-winrt'
RunConsole hello-winrt
Check 'reads a web address' ($output -match 'Host github.com, path /anomalyco/blood') $output
Check 'reports a WinRT error' ($output -match '0x80070057') $output

'hello-com'
RunConsole hello-com
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $PWD 'build\Notepad.lnk'))
Check 'the shortcut opens Notepad' ($link.TargetPath -like '*\notepad.exe' -and $link.Description -eq 'Made with Blood') $link.TargetPath
Remove-Item build\Notepad.lnk

'hello-winui'
Open hello-winui
(Do-Pattern (Find NameBox) Value).SetValue('Ada')
$greet = Do-Pattern (Find GreetButton) Invoke
$greet.Invoke()
WaitFor 'greets by name' { (Find Greeting).Current.Name -eq 'Hello, Ada!' }
$greet.Invoke()
WaitFor 'remembers the first click' { (Find Greeting).Current.Name -eq "Hello again, Ada! That's 2 clicks." }
Close-App hello-winui

'winui-controls'
Open winui-controls
function Says($text) { [bool](Find Status).FindFirst('Descendants', [Windows.Automation.PropertyCondition]::new($Element::NameProperty, $text)) }
(Do-Pattern (Find Colour) ExpandCollapse).Expand()
Start-Sleep 1
(Do-Pattern (Find Green Name) SelectionItem).Select()
WaitFor 'a list filled from Blood' { Says 'Colour: Green' }
(Do-Pattern (Find Volume) RangeValue).SetValue(40)
WaitFor 'a slider moves a progress bar' { (Do-Pattern (Find Level) RangeValue).Current.Value -eq 40 }
foreach ($answer in 'yes', 'not sure', 'no') {
    (Do-Pattern (Find Agree) Toggle).Toggle()
    WaitFor "a checkbox that's $answer" { Says "You said $answer." }
}
(Do-Pattern (Find Theme) Toggle).Toggle()
(Do-Pattern (Find Ask) Invoke).Invoke()
Start-Sleep 1
(Do-Pattern (Find Yes Name) Invoke).Invoke()
WaitFor 'a dialog returns its answer' { Says 'Glad to hear it.' }
(Do-Pattern (Find Count) Invoke).Invoke()
WaitFor 'the button is off while another thread works' { -not (Find Count).Current.IsEnabled }
WaitFor 'the other thread reports back' { Says 'The other thread counted to 100.' }
Check 'the button is on again' (Find Count).Current.IsEnabled 'still off'
Close-App winui-controls

if ($failed) { "`n$failed checks failed."; exit 1 }
"`nEverything passed."