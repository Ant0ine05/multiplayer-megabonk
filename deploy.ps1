<#
 Usage : .\deploy.ps1 [-Name S2] [-Force]
 - compile le projet de CE dossier vers ModDev\out\<Name> (sorties separees par session)
 - copie le dll dans BepInEx\plugins du jeu (remplace l'ancienne version)
 Garde-fou : si un AUTRE objectif a deploye il y a moins de 15 min, le deploiement est refuse
 (sinon on ecrase le dll qu'une autre session est en train de tester). -Force pour passer outre.
 Une seule instance du jeu teste a la fois.
#>
param([string]$Name = "main", [switch]$Force)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$game = "D:\SteamLibrary\steamapps\common\Megabonk"
$marker = "$game\BepInEx\plugins\.deployed-by.txt"
if ((Test-Path $marker) -and -not $Force) {
    $parts = (Get-Content $marker -Raw).Trim() -split '\|'
    $prev = $parts[0]; $when = [datetime]::Parse($parts[1])
    $age = ((Get-Date) - $when).TotalMinutes
    if ($prev -ne $Name -and $age -lt 15) {
        throw ("Le dll de '$prev' a ete deploye il y a {0:N0} min : il est peut-etre en cours de test. Relance avec -Force si tu veux l'ecraser." -f $age)
    }
}
$env:DOTNET_ROOT = "C:\Users\antoi\.dotnet"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$dotnet = "C:\Users\antoi\.dotnet\dotnet.exe"
$out = Join-Path $root "out\$Name"
& $dotnet build "$root\MegabonkCoop\MegabonkCoop.csproj" -c Release -o $out -v q
if ($LASTEXITCODE -ne 0) { throw "build en echec" }
Remove-Item "$game\BepInEx\plugins\MegabonkCoop.dll" -ErrorAction SilentlyContinue
Copy-Item "$out\MultiplayerMegabonk.dll" "$game\BepInEx\plugins\" -Force
"$Name|$((Get-Date).ToString('o'))" | Set-Content $marker
Write-Host "OK ($Name) -> $game\BepInEx\plugins\MultiplayerMegabonk.dll"
