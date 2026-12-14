<#
 Cree dist\MultiplayerMegabonk-<version>.zip : le mod compile + instructions, a donner a un ami.
   .\package.ps1 [-GameDir D:\chemin\Megabonk]
 Script volontairement sans accents.
#>
param([string]$GameDir = "")
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
. "$root\common.ps1"
$game = Resolve-GameDir $GameDir
$dotnet = Resolve-Dotnet
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$out = Join-Path $root "out\package"
& $dotnet build "$root\MegabonkCoop\MegabonkCoop.csproj" -c Release -o $out -v q -p:GameDir=$game
if ($LASTEXITCODE -ne 0) { throw "build en echec" }
$version = ([regex]::Match((Get-Content "$root\MegabonkCoop\Plugin.cs" -Raw), 'Version = "([^"]+)"')).Groups[1].Value
$stage = Join-Path $root "dist\stage"
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\BepInEx\plugins" | Out-Null
Copy-Item "$out\MultiplayerMegabonk.dll" "$stage\BepInEx\plugins\"
@"
MULTIPLAYER MEGABONK $version  (Megabonk 1.0.69)

1. Installe BepInEx 6 (IL2CPP, win-x64) dans le dossier du jeu :
   https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip
   (dezippe le contenu a cote de Megabonk.exe)
2. Lance le jeu une fois puis ferme-le (generation des fichiers, 1 a 3 minutes).
3. Copie le dossier BepInEx de ce zip dans le dossier du jeu (il ajoute plugins\MultiplayerMegabonk.dll).
4. Lance le jeu : BepInEx\LogOutput.log doit contenir "[PATCH] N classes patchees, 0 en echec".
Desinstaller : supprimer BepInEx\plugins\MultiplayerMegabonk.dll (ou tout BepInEx, dotnet, winhttp.dll, doorstop_config.ini).
"@ | Set-Content "$stage\LISEZMOI.txt" -Encoding ASCII
$zip = Join-Path $root "dist\MultiplayerMegabonk-$version.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive "$stage\*" -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host "OK -> $zip"
