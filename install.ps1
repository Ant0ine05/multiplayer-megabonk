<#
 Installation du mod sur une machine : BepInEx + fichiers utiles (+ SDK .NET en option).
   .\install.ps1 [-GameDir D:\chemin\Megabonk] [-InstallDotnet]
 Ne modifie aucun fichier d'origine du jeu. Pour desinstaller : supprimer BepInEx\, dotnet\, winhttp.dll, doorstop_config.ini, changelog.txt.
 Script volontairement sans accents (PowerShell 5.1 lit mal l'UTF-8 sans BOM).
#>
param([string]$GameDir = "", [switch]$InstallDotnet)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\common.ps1"
$game = Resolve-GameDir $GameDir
if (-not (Test-Path "$game\Megabonk.exe")) { throw "Megabonk.exe introuvable dans $game (utilise -GameDir ou la variable MEGABONK_DIR)." }
Write-Host "Jeu : $game"

# 1) BepInEx 6 (IL2CPP, win-x64), version epinglee : celle avec laquelle le mod a ete developpe
if (Test-Path "$game\BepInEx\core\BepInEx.Unity.IL2CPP.dll") { Write-Host "BepInEx deja installe." }
else {
    $url = "https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip"
    $zip = Join-Path $env:TEMP "bepinex-be793.zip"
    Write-Host "Telechargement de BepInEx 6.0.0-be.793 ..."
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
    Expand-Archive $zip -DestinationPath $game -Force
    Remove-Item $zip -ErrorAction SilentlyContinue
    Write-Host "BepInEx installe."
}

# 2) console BepInEx (si pas de config)
New-Item -ItemType Directory -Force "$game\BepInEx\config" | Out-Null
$cfg = "$game\BepInEx\config\BepInEx.cfg"
if (-not (Test-Path $cfg)) {
    "[Logging.Console]`r`nEnabled = true`r`n`r`n[Logging.Disk]`r`nWriteUnityLog = true`r`n" | Set-Content $cfg -Encoding ASCII
    Write-Host "Console BepInEx activee."
}

# 3) steam_appid.txt : permet de lancer Megabonk.exe directement (2 instances)
$appid = "$game\steam_appid.txt"
if (-not (Test-Path $appid)) { Set-Content $appid "3405340" -Encoding ascii -NoNewline; Write-Host "steam_appid.txt cree." }

# 4) SDK .NET 8 (pour compiler)
$haveSdk = $false
try { $d = Resolve-Dotnet; $haveSdk = [bool]((& $d --list-sdks) -match '^8\.') } catch { }
if ($haveSdk) { Write-Host "SDK .NET 8 present." }
elseif ($InstallDotnet) {
    $s = Join-Path $env:TEMP "dotnet-install.ps1"
    Invoke-WebRequest https://dot.net/v1/dotnet-install.ps1 -OutFile $s -UseBasicParsing
    & $s -Channel 8.0 -InstallDir (Join-Path $env:USERPROFILE ".dotnet") -NoPath
    Write-Host "SDK .NET 8 installe dans $env:USERPROFILE\.dotnet"
}
else { Write-Host "SDK .NET 8 absent : relance avec -InstallDotnet (installation locale, sans droits admin) ou installe-le toi-meme." -ForegroundColor Yellow }

Write-Host ""
Write-Host "Etapes suivantes :" -ForegroundColor Cyan
Write-Host "  1. Lance le jeu UNE fois puis ferme-le : BepInEx genere ses assemblies (1 a 3 min)."
Write-Host "  2. .\deploy.ps1       compile et installe le mod."
Write-Host "  3. Lance le jeu : BepInEx\LogOutput.log doit contenir '[PATCH] N classes patchees, 0 en echec'."
