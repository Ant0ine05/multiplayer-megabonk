<#
 Initialisation de l'environnement de DEVELOPPEMENT. A lancer une fois apres un clone, ou apres un deplacement du projet.
   .\init-dev.ps1 [-GameDir D:\chemin\Megabonk] [-Sessions S5,S6] [-SaveGameDir] [-SkipGame] [-SkipBuild]

 Ce que le script fait (chaque etape est sautee si deja faite) :
   1. verifie le jeu et git
   2. installe BepInEx 6 be.793, steam_appid.txt et le SDK .NET 8 local (via install.ps1 -InstallDotnet)
   3. lance le jeu UNE fois (puis le ferme) pour que BepInEx genere ses assemblies (BepInEx\interop) - sauf -SkipGame
   4. cree un dossier de travail (git worktree) par session demandee : -Sessions S5,S6  ->  <depot>_S5 (branche s5), <depot>_S6 (branche s6)
   5. compile et installe le mod dans le jeu (deploy.ps1) - sauf -SkipBuild
   6. affiche un bilan et les commandes utiles
 -SaveGameDir : memorise le dossier du jeu dans la variable utilisateur MEGABONK_DIR (tous les scripts et le csproj la lisent).
 Ne modifie aucun fichier d'origine du jeu.
 Script volontairement sans accents (PowerShell 5.1 lit mal l'UTF-8 sans BOM).
#>
param(
    [string]$GameDir = "",
    [string[]]$Sessions = @(),
    [switch]$SaveGameDir,
    [switch]$SkipGame,
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
. "$root\common.ps1"
function Step([string]$n, [string]$t) { Write-Host ""; Write-Host "[$n] $t" -ForegroundColor Cyan }
function Ok([string]$t)   { Write-Host "     OK   $t" -ForegroundColor Green }
function Warn([string]$t) { Write-Host "     !!   $t" -ForegroundColor Yellow }

$report = [ordered]@{}

# ---- 1. jeu et git ----
Step "1/6" "Verification du jeu et de git"
$game = Resolve-GameDir $GameDir
if (-not (Test-Path "$game\Megabonk.exe")) { throw "Megabonk.exe introuvable dans $game (utilise -GameDir, ou la variable MEGABONK_DIR)." }
Ok "jeu : $game"
$report["Jeu"] = $game
$git = Get-Command git -ErrorAction SilentlyContinue
if (-not $git) { Warn "git est absent : installe Git for Windows (https://git-scm.com) pour les worktrees et les commits." }
else { Ok "git : $($git.Source)" }
if ($SaveGameDir) {
    [Environment]::SetEnvironmentVariable("MEGABONK_DIR", $game, "User")
    $env:MEGABONK_DIR = $game
    Ok "MEGABONK_DIR memorise pour l'utilisateur (ouvre un nouveau terminal pour qu'il soit pris en compte ailleurs)"
}

# ---- 2. BepInEx, steam_appid, SDK .NET ----
Step "2/6" "BepInEx, steam_appid.txt, SDK .NET 8 (install.ps1)"
& "$root\install.ps1" -GameDir $game -InstallDotnet
$dotnet = Resolve-Dotnet
$report["SDK .NET"] = (& $dotnet --list-sdks | Select-Object -First 1)

# ---- 3. premier lancement : generation de BepInEx\interop ----
Step "3/6" "Assemblies generes par BepInEx (premier lancement du jeu)"
$interop = "$game\BepInEx\interop\Assembly-CSharp.dll"
if (Test-Path $interop) { Ok "deja generes" }
elseif ($SkipGame) { Warn "absents : lance le jeu une fois a la main (1 a 3 min, l'ecran peut rester noir), puis ferme-le." }
else {
    if (Get-Process -Name "Megabonk" -ErrorAction SilentlyContinue) { throw "Megabonk tourne deja : ferme-le puis relance ce script." }
    Write-Host "     Lancement du jeu (sans sauvegarde). Patiente, il se fermera tout seul..."
    $env:MEGABONK_COOP_NOSAVE = "1"
    $p = Start-Process "$game\Megabonk.exe" -WorkingDirectory $game -PassThru
    Remove-Item Env:MEGABONK_COOP_NOSAVE -ErrorAction SilentlyContinue
    $deadline = (Get-Date).AddMinutes(8)
    while (-not (Test-Path $interop) -and (Get-Date) -lt $deadline -and -not $p.HasExited) { Start-Sleep -Seconds 5 }
    if (Test-Path $interop) {
        Start-Sleep -Seconds 20
        if (-not $p.HasExited) { [void]$p.CloseMainWindow(); Start-Sleep -Seconds 5 }
        if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
        Ok "assemblies generes"
    }
    else { Warn "pas d'assemblies apres 8 min : regarde $game\BepInEx\LogOutput.log" }
}
$report["Interop BepInEx"] = if (Test-Path $interop) { "present" } else { "ABSENT" }

# ---- 4. dossiers de travail par session ----
Step "4/6" "Dossiers de travail (git worktree)"
if ($Sessions.Count -eq 0) { Write-Host "     aucune session demandee (exemple : -Sessions S5,S6)" }
elseif (-not $git) { Warn "git absent : worktrees ignores." }
else {
    $repoName = Split-Path $root -Leaf
    $parent = Split-Path $root -Parent
    $ErrorActionPreference = "Continue"
    foreach ($s in $Sessions) {
        $name = $s.ToUpper()
        $branch = $name.ToLower()
        $dir = Join-Path $parent ($repoName + "_" + $name)
        if (Test-Path $dir) { Ok "$name : $dir existe deja"; continue }
        & git -C $root rev-parse --verify --quiet "refs/heads/$branch" | Out-Null
        if ($LASTEXITCODE -eq 0) { & git -C $root worktree add $dir $branch }
        else { & git -C $root worktree add $dir -b $branch }
        if ($LASTEXITCODE -eq 0) { Ok "$name : $dir (branche $branch)" } else { Warn "$name : echec de git worktree add" }
    }
    $ErrorActionPreference = "Stop"
}

# ---- 5. compilation et installation du mod ----
Step "5/6" "Compilation et installation du mod (deploy.ps1)"
if ($SkipBuild) { Write-Host "     sautee (-SkipBuild)" }
elseif (-not (Test-Path $interop)) { Warn "assemblies BepInEx absents : compilation impossible pour l'instant." }
else {
    & "$root\deploy.ps1" -Name init -Force -GameDir $game
    $report["Mod installe"] = if (Test-Path "$game\BepInEx\plugins\MultiplayerMegabonk.dll") { "BepInEx\plugins\MultiplayerMegabonk.dll" } else { "ABSENT" }
}

# ---- 6. bilan ----
Step "6/6" "Bilan"
foreach ($k in $report.Keys) { Write-Host ("     {0,-18} {1}" -f $k, $report[$k]) }
Write-Host ""
Write-Host "Commandes utiles :" -ForegroundColor Cyan
Write-Host "  .\deploy.ps1 -Name <objectif>      compile et installe le mod (un seul dll a la fois dans le jeu)"
Write-Host "  .\test2.ps1 -Manuel                lance 2 jeux non connectes (test du salon)"
Write-Host "  .\test2.ps1                        lance 2 jeux connectes automatiquement"
Write-Host "  .\test2.ps1 -Logs / -Stop          resume des logs / ferme les jeux"
Write-Host "  .\package.ps1                      cree dist\MultiplayerMegabonk-<version>.zip pour un joueur"
Write-Host "Lis docs\COORDINATION.md (roles, regles, cycle de travail) avant de lancer des sessions."
