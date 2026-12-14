<#
 Usage : .\deploy.ps1 [-Name S2]   (a lancer depuis ModDev\ ou n'importe ou)
 - compile le projet de CE dossier vers ModDev\out\<Name> (sorties separees par session)
 - copie le dll dans BepInEx\plugins du jeu (remplace l'ancienne version)
 Chaque session/worktree a son propre obj\ : pas de collision de build. Une seule instance du jeu teste a la fois.
#>
param([string]$Name = "main")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$game = "D:\SteamLibrary\steamapps\common\Megabonk"
$env:DOTNET_ROOT = "C:\Users\antoi\.dotnet"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$dotnet = "C:\Users\antoi\.dotnet\dotnet.exe"
$out = Join-Path $root "out\$Name"
& $dotnet build "$root\MegabonkCoop\MegabonkCoop.csproj" -c Release -o $out -v q
if ($LASTEXITCODE -ne 0) { throw "build en echec" }
Remove-Item "$game\BepInEx\plugins\MegabonkCoop.dll" -ErrorAction SilentlyContinue
Copy-Item "$out\MultiplayerMegabonk.dll" "$game\BepInEx\plugins\" -Force
Write-Host "OK -> $game\BepInEx\plugins\MultiplayerMegabonk.dll"
