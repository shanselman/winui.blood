# Starts a new WinUI app in its own folder: a copy of the hello-winui sample, plus the libraries and
# tools it needs. The new folder doesn't depend on this one.
#
#     .\scripts\new-app.ps1 my-app D:\code\my-app
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9]*(-[a-z0-9]+)*$')][string]$Name,
    [Parameter(Mandatory)][string]$Folder
)
$ErrorActionPreference = 'Stop'
if ($Name -in 'winrt', 'winui', 'tools', 'scripts') { throw "$Name is the name of a folder the app needs. Pick another." }
$repo = Split-Path $PSScriptRoot
$Folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Folder)
if ((Test-Path $Folder) -and (Get-ChildItem $Folder -Force)) { throw "$Folder isn't empty." }
$namespace = $Name.Replace('-', '_')

# Ask Git for the files, to leave out anything built here.
foreach ($file in git -C $repo ls-files winrt winui tools samples/hello-winui scripts/publish.ps1 .gitignore .gitattributes) {
    $to = $file -replace '^samples/hello-winui/', "$Name/"
    $target = Join-Path $Folder $to
    New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
    Copy-Item (Join-Path $repo $file) $target
}
'winrt', 'winui' | ForEach-Object { Copy-Item (Join-Path $repo LICENSE) (Join-Path $Folder $_) }
function Write-Text($path, $text) { [IO.File]::WriteAllText((Join-Path $Folder $path), $text) }
Write-Text 'workspace.blood' "Workspace {`n    members: [`"winrt`", `"winui`", `"$Name`"]`n    toolchain: `"0.0.30`"`n}`n"
foreach ($file in "$Name/package.blood", "$Name/src/main.blood") {
    $text = [IO.File]::ReadAllText((Join-Path $Folder $file))
    # hello_launched and hello_clicked are names in the finished program, not part of the namespace.
    Write-Text $file $text.Replace('hello-winui', $Name).Replace('hello_winui', $namespace).Replace('Hello WinUI', $Name)
}
"Created $Folder. Next:

    cd '$Folder'
    blood run $namespace.main"
