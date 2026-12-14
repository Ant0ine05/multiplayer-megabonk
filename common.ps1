# Fonctions communes aux scripts (sans accents : PowerShell 5.1 lit mal l'UTF-8 sans BOM).
# Dossier du jeu : parametre -GameDir, sinon variable MEGABONK_DIR, sinon valeur par defaut.
function Resolve-GameDir([string]$GameDir) {
    if ($GameDir) { return $GameDir }
    if ($env:MEGABONK_DIR) { return $env:MEGABONK_DIR }
    return "D:\SteamLibrary\steamapps\common\Megabonk"
}

# SDK .NET : DOTNET_ROOT, puis ~\.dotnet, puis le PATH.
function Resolve-Dotnet {
    $candidates = @()
    if ($env:DOTNET_ROOT) { $candidates += (Join-Path $env:DOTNET_ROOT "dotnet.exe") }
    $candidates += (Join-Path $env:USERPROFILE ".dotnet\dotnet.exe")
    foreach ($c in $candidates) { if (Test-Path $c) { $env:DOTNET_ROOT = Split-Path $c; return $c } }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw "SDK .NET 8 introuvable : lance .\install.ps1 (ou installe-le : https://dotnet.microsoft.com/download)."
}
