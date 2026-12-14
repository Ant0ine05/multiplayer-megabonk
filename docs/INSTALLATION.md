# Installation

Le mod est prévu pour **Megabonk 1.0.69** (Unity 2023.2.22f1, IL2CPP) avec **BepInEx 6.0.0-be.793**.
Rien du jeu n'est modifié : seul le dll du mod est ajouté dans `BepInEx/plugins`.

## Cas 1 : joueur (le plus simple)
Pré-requis : Windows, Megabonk installé via Steam, Steam ouvert.

1. **BepInEx** : télécharge
   `https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip`
   et dézippe-le à côté de `Megabonk.exe`.
2. **Lance le jeu une fois puis ferme-le** (1 à 3 minutes : génération des fichiers de BepInEx).
3. **Dézippe `MultiplayerMegabonk-<version>.zip`** dans le dossier du jeu.
4. **Lance le jeu.** Vérification : `BepInEx\LogOutput.log` contient `[PATCH] N classes patchees, 0 en echec`.

Le zip est créé par `package.ps1` (voir le cas 2).

## Cas 2 : développeur, depuis le code source
Pré-requis : Windows, Megabonk installé, Steam ouvert, Git.

```powershell
git clone https://github.com/Ant0ine05/multiplayer-megabonk.git
cd multiplayer-megabonk
$env:MEGABONK_DIR = "C:\chemin\vers\Megabonk"   # seulement si ce n'est pas le chemin par défaut
.\install.ps1 -InstallDotnet                    # BepInEx + steam_appid.txt + SDK .NET 8 local
# lance le jeu UNE fois puis ferme-le (génération des assemblies)
.\deploy.ps1                                    # compile et installe le mod
```
Vérification : même ligne `[PATCH] ...` dans `BepInEx\LogOutput.log`.

Pour fabriquer le zip à donner à un joueur : `.\package.ps1` → `dist\MultiplayerMegabonk-<version>.zip`.

Le dossier du jeu se règle par `-GameDir <chemin>` sur chaque script, par la variable `MEGABONK_DIR`, ou par `-p:GameDir=<chemin>` pour `dotnet build`. Le SDK .NET est retrouvé via `DOTNET_ROOT`, `%USERPROFILE%\.dotnet` ou le PATH.

## Désinstallation
- Désactiver le mod : supprimer `BepInEx\plugins\MultiplayerMegabonk.dll`.
- Tout retirer : supprimer aussi `BepInEx\`, `dotnet\`, `winhttp.dll`, `doorstop_config.ini`, `changelog.txt` (et `steam_appid.txt` si créé par `install.ps1`).

## Jouer à plusieurs
- **Deux instances sur une machine** (tests) : voir `DEVELOPPEMENT.md`.
- **Deux machines** : pas encore validé. L'UDP demande qu'un port (par défaut 27777) soit joignable chez l'hôte ; le lobby Steam (F10) n'est pas encore testé avec deux comptes.

## Problèmes courants
| Symptôme | Piste |
|---|---|
| Aucun `[PATCH]` dans le log | le mod n'est pas dans `BepInEx\plugins`, ou BepInEx n'a pas fini sa première génération |
| `N en echec` non nul | version du jeu différente de 1.0.69 : garde la ligne `[PATCH] echec ...` du log |
| Écran noir très long au premier lancement | normal (génération des assemblies) |
| Le jeu ne démarre plus | supprime `BepInEx\plugins\MultiplayerMegabonk.dll`, puis relance |
