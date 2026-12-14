<#
 Test a deux instances (UDP loopback) : une commande, deux jeux.
   .\test2.ps1            lance l'hote, attend qu'il soit pret, lance le client, affiche le resume des logs
   .\test2.ps1 -Logs      affiche seulement le resume des logs (a relancer pendant ou apres le test)
   .\test2.ps1 -Stop      ferme les deux instances

 Pre-requis : Steam ouvert, aucune instance du jeu deja lancee, le mod deploye (deploy.ps1).
 Protections : MEGABONK_COOP_NOSAVE=1 (ni sauvegarde, ni score, ni succes) et MEGABONK_COOP_DEBUG=1 (overlay + logs).
 Les variables ne sont posees que pour les deux processus lances, jamais pour ton terminal ni ton jeu normal.
 Script volontairement sans accents (PowerShell 5.1 lit mal l'UTF-8 sans BOM).
#>
param([switch]$Logs, [switch]$Stop, [switch]$Manuel, [string]$GameDir = "")
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\common.ps1"
$game = Resolve-GameDir $GameDir
$exe  = Join-Path $game "Megabonk.exe"
$bep  = Join-Path $game "BepInEx"
$pattern = '\[NET\]|\[SESSION\]|\[GHOST\] joueur|\[MAP\]|\[RUN\]|saves/scores|\[PATCH\]|Error|Exception'

function Show-Logs {
    foreach ($pair in @(@("HOTE   (LogOutput.log)", "LogOutput.log"), @("CLIENT (LogOutput.1.log)", "LogOutput.1.log"))) {
        $path = Join-Path $bep $pair[1]
        Write-Host ""
        Write-Host "=== $($pair[0]) ===" -ForegroundColor Cyan
        if (-not (Test-Path $path)) { Write-Host "(absent)"; continue }
        $lines = Get-Content $path -Encoding UTF8 -ErrorAction SilentlyContinue | Select-String -Pattern $pattern | Select-Object -Last 25
        if (-not $lines) { Write-Host "(rien de notable)" } else { $lines | ForEach-Object { $_.Line } }
    }
}

function Wait-Log($file, $text, $seconds) {
    $path = Join-Path $bep $file
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) {
        if ((Test-Path $path) -and (Select-String -Path $path -Pattern $text -SimpleMatch -Quiet -ErrorAction SilentlyContinue)) { return $true }
        Start-Sleep -Seconds 2
    }
    return $false
}

if ($Stop) { Get-Process Megabonk -ErrorAction SilentlyContinue | Stop-Process; Write-Host "Instances fermees."; return }
if ($Logs) { Show-Logs; return }

# --- verifications ---
if (Get-Process Megabonk -ErrorAction SilentlyContinue) { throw "Le jeu est deja lance : ferme-le (ou .\test2.ps1 -Stop)." }
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { throw "Steam n'est pas ouvert : lance Steam d'abord." }
if (-not (Test-Path (Join-Path $game "steam_appid.txt"))) { throw "steam_appid.txt manquant (voir MegabonkCoop\Debug\DEUX_INSTANCES.md)." }
if (-not (Test-Path (Join-Path $bep "plugins\MultiplayerMegabonk.dll"))) { throw "Mod absent : lance deploy.ps1 -Name main." }

# fantome de test desactive (on veut le vrai fantome de l'autre instance)
$ghostCfg = Join-Path $bep "config\multiplayer.megabonk.ghost.cfg"
if (Test-Path $ghostCfg) {
    (Get-Content $ghostCfg -Raw) -replace 'FauxFantome\s*=\s*true', 'FauxFantome = false' | Set-Content $ghostCfg -Encoding UTF8 -NoNewline
}
# anciens logs
Remove-Item (Join-Path $bep "LogOutput*.log") -ErrorAction SilentlyContinue

if ($Manuel) {
    # 2 jeux SANS connexion automatique : on teste le salon (bouton Multijoueur) a la main
    $env:MEGABONK_COOP_NOSAVE = "1"
    try {
        Write-Host "Lancement du jeu 1..." -ForegroundColor Green
        Start-Process $exe -WorkingDirectory $game | Out-Null
        Start-Sleep -Seconds 25
        Write-Host "Lancement du jeu 2..." -ForegroundColor Green
        Start-Process $exe -WorkingDirectory $game | Out-Null
    } finally { Remove-Item Env:MEGABONK_COOP_NOSAVE -ErrorAction SilentlyContinue }
    Write-Host ""
    Write-Host "Deux jeux lances, non connectes (aucune sauvegarde). Jeu 1 : Multijoueur > Heberger. Jeu 2 : Multijoueur > Rejoindre (127.0.0.1:27777)."
    Write-Host "Ensuite : .	est2.ps1 -Logs"
    exit 0
}

$env:MEGABONK_COOP_NOSAVE = "1"
$env:MEGABONK_COOP_DEBUG  = "1"
try {
    Write-Host "1/3  Lancement de l'HOTE..." -ForegroundColor Green
    $env:MEGABONK_NET = "host"
    Start-Process $exe -WorkingDirectory $game | Out-Null
    $ready = Wait-Log "LogOutput.log" "hote pret" 120
    if (-not $ready) { Write-Host "L'hote n'a pas annonce 'hote pret' en 120 s. On continue quand meme." -ForegroundColor Yellow }
    else { Write-Host "     hote pret." }

    Write-Host "2/3  Lancement du CLIENT..." -ForegroundColor Green
    $env:MEGABONK_NET = "join"
    Start-Process $exe -WorkingDirectory $game | Out-Null
    $joined = Wait-Log "LogOutput.log" "[NET] join" 120
    if ($joined) { Write-Host "     le client a rejoint l'hote." } else { Write-Host "Aucun 'join' vu en 120 s : voir le resume ci-dessous." -ForegroundColor Yellow }
}
finally {
    Remove-Item Env:MEGABONK_NET, Env:MEGABONK_COOP_NOSAVE, Env:MEGABONK_COOP_DEBUG -ErrorAction SilentlyContinue
}

Write-Host "3/3  Resume des logs" -ForegroundColor Green
Show-Logs
Write-Host ""
Write-Host "A FAIRE DANS LE JEU :" -ForegroundColor Cyan
Write-Host "  - Les deux fenetres sont sur le menu principal. Alt+Tab pour passer de l'une a l'autre."
Write-Host "  - Dans la fenetre de l'HOTE : choisis un personnage, une map et un tier, puis lance la run."
Write-Host "  - Le CLIENT doit demarrer la meme map tout seul. Dans chacune, tu dois voir l'autre joueur (fantome + nom)."
Write-Host "  - F5 = overlay de debug. Les touches F1 a F4 et F6 a F11 sont utilisables dans les deux."
Write-Host "  - Quand tu as fini : ferme les jeux puis relance  .\test2.ps1 -Logs  et colle-moi le resultat."
