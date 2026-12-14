# Multiplayer Mégabonk

Mod **coop** pour **Megabonk** (version **1.0.69**) : joue à plusieurs au lieu de jouer seul.

> ⚠️ Version de développement (0.1.0). Aujourd'hui, deux joueurs se retrouvent sur la **même map** et se voient. Les ennemis, les coffres, l'XP et les armes ne sont **pas encore partagés**.

## Installation (joueur)

Pré-requis : Windows, Megabonk installé via Steam, Steam ouvert.

1. **Installe BepInEx** (le chargeur de mods) :
   télécharge [BepInEx 6.0.0-be.793 IL2CPP win-x64](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) et dézippe son contenu **à côté de `Megabonk.exe`** (clic droit sur le jeu dans Steam → Gérer → Parcourir les fichiers locaux).
2. **Lance le jeu une fois, puis ferme-le.** Compte 1 à 3 minutes : l'écran peut rester noir, c'est normal.
3. **Ajoute le mod** : dézippe `MultiplayerMegabonk-0.1.0.zip` dans le même dossier (il ajoute `BepInEx\plugins\MultiplayerMegabonk.dll`).
4. **Lance le jeu.** C'est installé.

## Désinstallation
Supprime `BepInEx\plugins\MultiplayerMegabonk.dll` pour désactiver le mod.
Pour tout retirer : supprime aussi `BepInEx`, `dotnet`, `winhttp.dll`, `doorstop_config.ini` et `changelog.txt` du dossier du jeu.
Aucun fichier d'origine du jeu n'est modifié.

## À savoir
- **Ta sauvegarde est protégée** : en partie coop, ta progression, tes scores et tes succès ne sont pas modifiés.
- Le mod est fait pour la version **1.0.69** : après une mise à jour du jeu, il peut ne plus fonctionner.
- Un problème ? Regarde `BepInEx\LogOutput.log` : il doit contenir `[PATCH] N classes patchees, 0 en echec`.

## Documentation
- [Installation détaillée (joueur et développeur)](docs/INSTALLATION.md)
- [Développement : structure, scripts, tests](docs/DEVELOPPEMENT.md)
- [Suivi du projet](docs/MULTIPLAYER_MOD.md)
