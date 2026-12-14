# Développement

## Contenu du dépôt
| Chemin | Rôle |
|---|---|
| `MegabonkCoop/` | le mod (C#) : `Contracts/` (interfaces figées), `Net/`, `Players/`, `Session/`, `Debug/`, `Safety/`, `Enemies/`, `World/`, `Progression/`, `Plugin.cs` |
| `InteropDump/` | outil qui dumpe les signatures du jeu → `dump/` |
| `dump/` | signatures des classes du jeu (`core.txt`, `_types.txt`) |
| `docs/` | documentation et suivi du projet |
| `init-dev.ps1` | **initialisation complète d'un poste de développement** (BepInEx, SDK .NET, assemblies, worktrees, compilation) |
| `install.ps1` | installe BepInEx et les fichiers utiles (+ SDK .NET en option) |
| `deploy.ps1` | compile et copie le dll dans `BepInEx/plugins` du jeu (garde-fou : refuse d'écraser le dll d'un autre objectif déployé il y a moins de 15 min, `-Force` pour passer outre) |
| `test2.ps1` | lance deux instances et résume les logs (`-Manuel` : deux jeux non connectés pour tester le salon) |
| `package.ps1` | crée `dist/MultiplayerMegabonk-<version>.zip` |
| `common.ps1` | fonctions communes (dossier du jeu, SDK .NET) |

## Tester à deux sur une seule machine
```powershell
.\test2.ps1          # hôte + client en UDP, sauvegarde/scores/succès bloqués
.\test2.ps1 -Logs    # résumé des logs
.\test2.ps1 -Stop    # ferme les deux instances
```
Détails et pièges : `MegabonkCoop/Debug/DEUX_INSTANCES.md`. Toujours `MEGABONK_COOP_NOSAVE=1` (le script le fait) : sinon les instances écrasent la sauvegarde.

## Touches et variables
- **F1–F4** session (S4) · **F5** overlay de debug (puis **F10** : dump de l'interface du menu, S8b) · **Inser** console (`/spawn`, `/seed`, `/tp`, `/help`) · **F6–F11** réseau (S1) · **Page préc.** salon IMGUI (repli) · **Fin** compteurs des ennemis (S3).
- Variables : `MEGABONK_COOP_NOSAVE=1` (bloque saves/scores/succès), `MEGABONK_COOP_DEBUG=1` (overlay et logs), `MEGABONK_NET=host|join` (démarrage réseau automatique).

## Architecture
- Un objectif = un dossier = une session Claude Code (voir `COOP_OBJECTIVES.md`). Les modules ne communiquent que par `Contracts/` (`INetTransport`, `INetControl`, `ICoopSession`, `IPlayerRegistry`, `Coop`).
- Si `Coop.Active` est faux, tous les patchs doivent être des no-op : le jeu reste 100 % solo.
- Git : un worktree par objectif (`git worktree add ../ModDev_S2 -b s2`). Commits et pushs faits par l'utilisateur uniquement.
- Les logs des modules sont préfixés : `[NET]`, `[GHOST]`, `[SESSION]`, `[SAFETY]`, `[DEBUG]`, `[PATCH]`.

## Premier démarrage (poste neuf ou projet déplacé)
```powershell
.\init-dev.ps1 -SaveGameDir -Sessions S5,S6
```
Installe BepInEx et le SDK .NET 8 local, lance le jeu **une fois** (sans sauvegarde) pour générer `BepInEx\interop`, crée un dossier de travail par session, compile et installe le mod. Chaque étape est sautée si elle est déjà faite. Options : `-GameDir`, `-SkipGame` (ne lance pas le jeu), `-SkipBuild`.

## Déplacer le projet (par exemple hors du dossier du jeu)
1. Ferme le jeu et toutes les sessions Claude Code.
2. Déplace le dossier du dépôt, puis ses dossiers de travail : `git worktree move ../ModDev_S3 <nouveau chemin>` (ou, si tu les as déplacés à la main : `git worktree repair` depuis le dépôt principal).
3. Indique le jeu : `.\init-dev.ps1 -GameDir "D:\...\Megabonk" -SaveGameDir -SkipGame` (ou la variable `MEGABONK_DIR`).
4. Dans les prompts (`COOP_PROMPTS.md`), remplace l'ancien chemin `D:\SteamLibrary\steamapps\common\Megabonk\ModDev` par le nouveau.
5. Vérifie : `.\deploy.ps1 -Name main -Force`, puis `[PATCH] N classes patchees, 0 en echec` dans le log.

## Rôles et règles
Voir [COORDINATION.md](COORDINATION.md) : rôle du coordinateur, rôle de chaque session (S0 à S8b), règles git et déploiement, échecs rencontrés, à venir.
