# Megabonk — Mod Multijoueur : suivi de projet

> Dernière mise à jour : 2026-12-14
> **Nom du mod : Multiplayer Mégabonk** (dll `MultiplayerMegabonk.dll`, GUID `dev.local.multiplayer.megabonk`)
> Objectif : ajouter un mode coop multijoueur à Megabonk via un mod, pour allonger la durée de vie du jeu.

---

## 1. État actuel

| Étape | Statut |
|---|---|
| Analyse de faisabilité | ✅ Fait |
| Installation de BepInEx IL2CPP | ✅ Fait et validé en jeu |
| Premier lancement (génération des interop) | ✅ Fait (jeu v1.0.69) |
| Plugin "hello world" | ⏳ Compilé et déployé, à tester en jeu |
| Exploration des classes du jeu | ⏳ Dump des signatures fait (`ModDev/dump/`) |
| Prototype réseau (lobby + 2e joueur) | ⬜ À faire |
| Synchro ennemis / loot / XP | ⬜ À faire |
| Gestion level-up, mort, fin de run | ⬜ À faire |

Légende : ✅ fait · ⏳ en cours / en attente · ⬜ à faire

---

## 2. Informations techniques

| Élément | Valeur |
|---|---|
| Dossier du jeu | `D:\SteamLibrary\steamapps\common\Megabonk` |
| Moteur | Unity **2023.2.22f1** |
| Backend | **IL2CPP** (`GameAssembly.dll` + `global-metadata.dat`) |
| Mod loader | **BepInEx 6.0.0-be.793** (Unity.IL2CPP, win-x64) |
| Hooks | Harmony (inclus avec BepInEx) |
| Réseau dispo dans le jeu | **Steamworks.NET** (lobbies, Steam Networking), Discord SDK |
| Netcode existant | Aucun (jeu 100 % solo) |
| Input | Rewired (supporte déjà plusieurs joueurs) |
| Outil Python | Non installé |
| SDK .NET | **8.0.428** installé en local dans `C:SERSNTOI.DOTNET` (SANS ADMIN, PAS DANS LE PATH) |

### Fichiers ajoutés par l'installation de BepInEx
```
BepInEx/            (core, plugins, patchers, config)
dotnet/
winhttp.dll
doorstop_config.ini
changelog.txt
BepInEx/config/BepInEx.cfg   (console activée, créé manuellement)
```
Aucun fichier d'origine du jeu n'a été modifié.

### Désinstallation
Supprimer : `BepInEx/`, `dotnet/`, `winhttp.dll`, `doorstop_config.ini`, `changelog.txt`.

---

## 3. Classes du jeu repérées

Source : strings de `global-metadata.dat`. Les signatures exactes restent à confirmer dans `BepInEx/interop/Assembly-CSharp.dll`.

| Domaine | Classes / éléments |
|---|---|
| Joueur | `MyPlayer` (probable singleton), `PlayerMovement`, `PlayerInventory`, `PlayerStatsNew`, `CharacterController` |
| Ennemis | `EnemyManager`, `EnemySpawner`, `EEnemy`, pools d'ennemis, cartes d'ennemis, boss |
| Monde | `MapGenerator`, `GameManager`, `RunConfig`, `SaveManager`, `SpawnPositions` |
| Aléatoire | `GenerateSeed`, `customSeed`, `HasCustomSeed`, `ConsistentRandom`, `GetRandom*` |
| Contenu | `EWeapon`, `AddWeapon`, projectiles poolés, coffres, shrines, pickups |
| Événements | Callbacks `A_*` : `A_EnemyDied`, `A_EnemySpawned`, `A_ChestOpened`, `A_WeaponAdded`, `A_BossDefeated`... |

---

## 4. Plan de développement

### Phase 0 — Mise en place
- [x] Analyser le dossier du jeu
- [x] Installer BepInEx IL2CPP
- [x] Lancer le jeu une fois (interop générés dans `BepInEx/interop/`)
- [x] Vérifier `BepInEx/LogOutput.log` (0 plugins, Steam initialisé, pas d erreur)
- [x] Installer le SDK .NET (8.0.428, local)

### Phase 1 — Exploration
- [ ] Lire les signatures de `MyPlayer`, `EnemyManager`, `GameManager`, `MapGenerator`
- [ ] Identifier comment une run démarre et où est utilisée la seed
- [ ] Lister tous les endroits qui lisent `MyPlayer` (ciblage, caméra, UI, pickups)
- [x] Plugin "hello world" écrit (reste à valider en jeu)

### Phase 2 — Prototype réseau
- [ ] Lobby Steam (création, invitation d'ami, join)
- [ ] Transport via Steam Networking Messages
- [ ] Hôte envoie la seed, les deux clients génèrent la même map
- [ ] 2e joueur visible (modèle + position synchronisée)

### Phase 3 — Gameplay coop
- [ ] Ennemis : hôte autoritaire, clients reçoivent positions compressées
- [ ] Ennemis ciblent le joueur le plus proche
- [ ] Dégâts, XP et loot partagés
- [ ] Coffres, shrines, boss
- [ ] Level-up et choix d'items par joueur
- [ ] Mort d'un joueur, fin de run

### Phase 4 — Finition
- [ ] Désactiver l'envoi de scores au leaderboard en mode mod
- [ ] Gestion des déconnexions
- [ ] Test avec latence réelle
- [ ] Compatibilité avec les mises à jour du jeu

---

## 5. Risques

| Risque | Impact | Mitigation |
|---|---|---|
| Singleton `MyPlayer` utilisé partout | Élevé | Patchs Harmony ciblés, ou joueur distant "fantôme" qui n'utilise pas `MyPlayer` |
| Beaucoup d'ennemis et de projectiles | Élevé | Hôte autoritaire, snapshots compressés, interpolation côté client |
| RNG désynchronisée (drops, coffres, level-up) | Moyen | Seul l'hôte tire au sort et diffuse les résultats |
| Mises à jour du jeu cassent le mod | Moyen | Vérifier la version au chargement, limiter les patchs fragiles |
| Leaderboards et scores | Faible | Bloquer l'upload en mode mod |
| Debug IL2CPP pénible | Moyen | Beaucoup de logs, événements `A_*` plutôt que patchs bas niveau |

---

## 6. Décisions prises

| Date | Décision |
|---|---|
| 2026-12-14 | Utiliser **BepInEx 6 IL2CPP** + Harmony |
| 2026-12-14 | Réseau via **Steamworks** déjà présent (pas de lib externe) |
| 2026-12-14 | Modèle **hôte autoritaire**, 2 joueurs en premier objectif |

## 7. Questions ouvertes

- Nombre de joueurs visé au final (2, 4 ?)
- Mode ami uniquement (invitation Steam) ou lobby public ?
- Chaque joueur choisit-il son personnage et ses items, ou équipe partagée ?
- Le mod doit-il rester utilisable en solo sans rien changer ?

---

## 8. Journal

### 2026-12-14
- Analyse du dossier : Unity 2023.2.22f1, IL2CPP, Steamworks.NET présent, aucun netcode.
- Classes clés repérées dans les métadonnées.
- BepInEx 6.0.0-be.793 IL2CPP installé, console activée.
- **Prochaine action** : lancer le jeu une fois, puis analyser `LogOutput.log` et les assemblies interop.

### 2026-12-14 (suite)
- Premier lancement OK : jeu **v1.0.69**, BepInEx charge sans erreur, interop générés (`Assembly-CSharp.dll` ~4,6 Mo).
- Types confirmés dans l'interop : `MyPlayer`, `EnemyManager`, `EnemySpawner`, `GameManager`, `MapGenerator`, `MapController`, `MapGenerationController`, `GameTimer`, `EnemyTargeting`, `EnemyBehaviour`, `EnemyStats`, `EnemyWave`, `PlayerHealth`, `PlayerXp`, `PlayerInput`, `PlayerCamera`, `PlayerTag`, `RunStats`, `SpawnEnemies`, `SpawnChests`.
- `RunConfig` et `PlayerInventory` n'apparaissent pas comme types dans l'interop (probablement dans un autre assembly ou renommés) : à vérifier.
- **Bloqué** : pas de SDK .NET (ni dotnet, ni winget exécuté). Installation locale via `dotnet-install.ps1` refusée par le classifieur de permissions. Nécessaire pour inspecter les signatures et compiler le plugin.

### 2026-12-14 (suite 2)
- SDK .NET 8.0.428 installé en local (autorisé par l'utilisateur). Commande : `C:\Users\antoi\.dotnet\dotnet.exe` (définir `DOTNET_ROOT`).
- Outil `ModDev/InteropDump` : dumpe les signatures de `Assembly-CSharp.dll` → `ModDev/dump/core.txt` (types listés dans `_types.txt`, 1221 types).
- Plugin `ModDev/MegabonkCoop` : compile, se copie seul dans `BepInEx/plugins/` après build. Il logue : seed de map, début de run, spawns d'ennemis, position du joueur (toutes les 3 s).

**Constats clés sur le code du jeu**
- `MyPlayer.Instance` : singleton confirmé (namespace `Assets.Scripts.Actors.Player`). `GameManager.Instance.player` pointe aussi sur lui.
- `MyPlayer` : `inventory`, `character` (ECharacter), `playerMovement`, `playerInput`, `OnDamage`, `OnLevelUp`, `OnPlayerDied`, `Spawn`, `StartPlayer`, `TeleportPlayerImmediate`.
- `EnemyManager` (`Assets.Scripts.Managers`) : `enemies`, `waveEnemies`, `numEnemies`, `SpawnEnemy(...)` (2 surcharges), `SpawnBoss`, `RemoveEnemy`, `GetNumMaxEnemies`. IDs d'ennemis via un compteur `id` (uint) : utile pour la synchro réseau.
- Seed : `MapGenerationController.GenerateMap(int seed)` et `GenerateMap(MapData, StageData, int seed)` ; `RunConfig` dans `Assets.Scripts.Game.Other` ; `MapGenerationController.StartNewMap(RunConfig)` statique.
- `GameManager` : événements `A_RunStarted`, `A_StageStarted`, `A_GameOver`, `OnDied`, `isGameOver`, `gameTimer`.
- Le point d'entrée d'une run semble être `MapGenerationController.StartNewMap(RunConfig)`.

**Prochaine action** : lancer le jeu, démarrer une run, fermer, puis lire `BepInEx/LogOutput.log` pour valider que les hooks se déclenchent.

### 2026-12-14 (suite 3) — S0 terminé
- Mod renommé **Multiplayer Mégabonk** (namespace `MultiplayerMegabonk`, dll `MultiplayerMegabonk.dll`, version 0.1.0). Ancien `MegabonkCoop.dll` supprimé des plugins.
- `git init` dans `ModDev/` (branche `main`), commit `ec272ea`.
- Structure : `ModDev/MegabonkCoop/{Contracts,Net,Players,Enemies,Session,World,Progression,Safety,Debug}` ; un `XxxModule.Init()` par objectif ; `Plugin.cs` les appelle tous.
- Contrats figés : `INetTransport`, `Channels`, `ICoopSession`, `IPlayerRegistry`, `Coop` (si `Coop.Active` est faux, tout est no-op).
- `ModDev/deploy.ps1 -Name <objectif>` : build vers `ModDev/out/<objectif>` puis copie dans `BepInEx/plugins`.
- Les hooks du hello world sont conservés dans `Debug/DebugPatches.cs` (toujours à valider en jeu).
- **Prochaine action** : lancer les sessions de la vague 1 (S1, S2, S4, S7) ; en parallèle, tester une fois le jeu pour valider `[MAP]`, `[RUN]`, `[ENEMY]`, `[PLAYER]` dans `LogOutput.log`.
- **Règle git** : seul l'utilisateur fait les `git add`, `commit` et `push`. Les sessions Claude ne committent jamais (le commit S0 `ec272ea` a été fait avant cette règle, à la demande du `git init`).

### 2026-12-14 — S2 joueur fantôme (branche `s2`, code écrit, **pas encore validé en jeu**)
- Fait : `Players/` (envoi 20 Hz, interpolation, modèle `CharacterData.prefab` sans collider, nom, `Coop.Players`). Build OK, dll déployé ; csproj : +`AnimationModule` et `TextRenderingModule` (accord utilisateur).
- Vérifié hors jeu seulement : fluidité du calcul à 100 ms + 30 ms de gigue + 5 % de perte (aucune image figée), codec du paquet (82 o).
- À tester : `BepInEx/config/multiplayer.megabonk.ghost.cfg` → `FauxFantome = true` (créé au 1er lancement), puis une run ; lire les lignes `[GHOST]`. Risques : animations, skin, police du nom, chapeau non synchronisé.
- Pour S1/S4 : avec 3+ joueurs, l'hôte doit relayer le canal `Players` (le paquet utilise `from`) ; `OnMessage` attendu sur le thread principal.

### 2026-12-14 — S4 Session (code écrit, **pas encore testé en jeu**)
- `Session/` : `ICoopSession`, F1 héberger / F2 rejoindre / F3 run simulée / F4 quitter (F6-F11 pris par S1), envoi RunConfig + seed, attente mutuelle après génération, étapes, fin de run, déconnexions, faux transport interne (latence 100 ms). Build OK ; dll à redéployer (`deploy.ps1 -Name S4`), une autre session a déployé depuis.
- **Bloquant** : `Debug/DebugPatches.cs` (S7) vise `MapGenerationController.GenerateMap(int)`, qui n'existe pas (la bonne cible est `MapGenerator.GenerateMap`) : `PatchAll` lève une exception et aucun `Init` n'est appelé.
- Reste : valider en jeu la même map (lignes `[SESSION] map prete` identiques sur deux runs avec `Seed` fixée dans `BepInEx/config/multiplayer.megabonk.session.cfg`), puis à deux instances avec S1.
- **Contrats à compléter** avant intégration : rien ne permet à S1 de fournir son transport à S4 (création hôte / join avec adresse ou lobby).

### 2026-12-14 — S1 Transport (branche `s1`, code écrit, **pas encore testé en jeu**, non déployé)
- `Net/` : `NetCore` (`INetTransport`, hôte relais, 4 joueurs) sur UDP fiable/non fiable ou Steam Networking Messages + lobby/invitations. F6 héberger, F7 rejoindre, F8 ping, F9 quitter, F10 lobby Steam, F11 inviter ; `MEGABONK_NET=host|join` pour l'auto-test.
- Vérifié hors jeu (build + banc d'essai, 3 nœuds UDP, 30 % de perte) : join/leave, fiable ordonné, relais, expiration. **Steam non testé** (il faut 2 comptes).
- Pièges : Steamworks est dans `com.rlabrecque.steamworks.net.dll` (non référencée) → API flat `steam_api64` + détour Dobby de `ManualDispatch_GetNextCallback`, sans toucher au csproj. Confirmé par `LogOutput.log` : le bug `GenerateMap` signalé par S4 bloque bien tout chargement.
- Pour S4 : API côté S1 = `NetModule.Transport / HostUdp / JoinUdp / HostSteam / JoinSteam / Leave` ; à exposer via `Contracts/` (décision utilisateur).

### 2026-12-14 (suite 4) — correctif S0
- Bug trouvé via le log : `GenerateMap(int)` cherché sur `MapGenerationController` (inexistant) → `PatchAll` échouait → le mod ne se chargeait pour personne. Corrigé : patch sur `MapGenerator`. `Plugin.cs` patche maintenant classe par classe (`[PATCH] N ok, M en échec`).
- Ajout du contrat `INetControl` (`Coop.Net`) demandé par S1.
- **À committer par l'utilisateur sur `main`, puis `git merge main` dans s1, s2, s4, s7.**

### 2026-12-14 — S4 branché sur `Coop.Net` (**non déployé, non testé en jeu**)
- F1/F2 passent par `Coop.Net` (`[Reseau] Mode`, `Cible`) ; la session s'ouvre sur `State == Connected` (au menu principal) et se ferme sur `Idle`. Faux transport : `[Debug] FauxTransport = true`.
- Compilé contre les fichiers **non commités** de `main` : la branche `s4` seule ne compile pas tant que `main` n'est pas commité puis fusionné.
- Pour S1 : implémenter `INetControl` et renseigner `Coop.Net` (absent de la branche `s1`) ; **l'hôte aussi** doit passer à `Connected` quand un client arrive.

### 2026-12-14 — S7 Sécurité / Debug (branche `s7`, **testé en jeu** sur la base S0)
- Fait : saves, scores et succès bloqués dès qu'une coop est active, **jusqu'au redémarrage** (choix utilisateur). Run auto complète : `progression.json`/`stats.json` intacts, envoi leaderboard bloqué. Overlay F5, console Inser (`/spawn`, `/tp`), 2 instances OK (`Debug/DEUX_INSTANCES.md`, toujours avec `MEGABONK_COOP_NOSAVE=1`).
- Reste : `/seed` sans effet sur la forêt ; ping/débit, console au clavier et touches non testés (pas de vraie session). Ping sur le canal privé 250, débit **reçu** seulement (pas de compteur d'envoi dans le contrat).
- **Pour S4** : la forêt n'appelle pas `MapGenerator.GenerateMap` ; sa seed (`MapGenerationController.mapSeed`, statique) change à chaque run et ne passe ni par `Random.InitState` (jamais appelé au test) ni par les constructeurs de `ConsistentRandom`/`System.Random`.
- Fusion dans `main` : `DebugPatches.cs` → prendre la version `s7` ; csproj → garder les références des deux côtés (essai de compilation OK).

### 2026-12-14 (suite 5) — premier test en jeu de main (f254e94)
- Chargement : `[PATCH] 7 classes patchees, 0 en echec`, 8 modules chargés, pas d'exception (Player.log propre).
- **Validé en jeu** : hook `[PLAYER]` (position, perso Fox) et `[ENEMY]` (spawn #1 → #51, 11 vivants). F6 : `[NET] hote pret (joueur 0)` puis fermeture propre → l'hébergement UDP démarre.
- **Non vu** : `[RUN] GameManager.Start` et `[MAP]` (F5 probablement activé après le début de run) ; fantôme S2 non testé (`FauxFantome = false`).
- **Bug S1** : `Steam indisponible : Unable to load DLL 'steam_api64'` (la DLL est dans `Megabonk_Data/Plugins/x86_64/`, non résolue) → lobby/invitations Steam inutilisables tant que non corrigé.
- **Warning S7** : `DebugBehaviour.Report(Exception)` non supporté par Il2CppInterop (inoffensif, à passer en privé).

### 2026-12-14 — S2 : correctif « Method unstripping failed » (dll `S2` déployé, **à retester en jeu**)
- Cause : `Animator.GetParameter` (et `AnimatorControllerParameter.type/nameHash`, `Font.CreateDynamicFontFromOSFont`) sont strippées ; l'exception bloquait l'envoi.
- Fait : plus de synchro des paramètres, on rejoue l'état d'animation + son temps (paquet v2) ; un échec d'animation/skin/nom n'empêche plus envoi ni fantôme. Limites : pas de fondu entre états, blend trees éventuels figés sur leurs valeurs par défaut.
- Piège pour tous : un appel Unity peut compiler et échouer en jeu. Vérifier dans l'interop que la méthode ne lève pas « unstripping failed ».

### 2026-12-14 — S2 : noms des joueurs en IMGUI (compilé, **non déployé, non testé**)
- Validé en jeu par l'utilisateur : le fantôme apparaît et bouge.
- `AddComponent<TextMesh>()` échoue en IL2CPP (`TextMesh` absent des métadonnées) : remplacé par `Players/NameTags.cs` (OnGUI + `WorldToViewportPoint`), masqué quand le jeu est en pause.
- La référence `TextRenderingModule` du csproj reste nécessaire pour `TextAnchor`.


## Backlog (à faire plus tard)
- **Touche de la console de debug (Inser) peu pratique** : la rendre configurable (config) et proposer une touche plus accessible. Concerne S7. Idem pour les autres touches F1-F11 : les rendre configurables.
- Fantôme S2 : à valider avec `FauxFantome = true`.
- Test `[RUN]`/`[MAP]` : activer F5 **avant** de lancer la run.

### 2026-12-14 — S1 : INetControl + chargement des DLL natives (build OK, **non déployé, pas testé en jeu**)
- `Coop.Net` renseigné dans `NetModule.Init` ; F6-F10 passent par le contrat (F11 invitation reste interne, absente de `INetControl`). Hôte seul = `Hosting`, premier client = `Connected` (S4 ne s’attache que là). `Host`/`Join` refusent si une session est ouverte.
- `steam_api64.dll` et `dobby.dll` chargées par chemin complet (`NativeLibs`). Vérifié hors jeu : états UDP à 2 instances, résolution des imports, pose du détour.

### 2026-12-14 (suite 6) — S2 validé en jeu (main + 1bc752d)
- **Fantôme visible et animé** (mode FauxFantome) : `[GHOST] joueur 1 cree : Fox skin=0 animator=True nom=False`. `[RUN] GameManager.Start` validé.
- Correctif S2 : `Animator.GetParameter` n'existe pas dans le build IL2CPP ; captures skin/animation isolées dans try/catch.
- **Reste S2** : le nom au-dessus de la tête (`AddComponent<TextMesh>` non utilisable en IL2CPP → `AddComponent(Il2CppType.Of<>())` ou IMGUI).
- **S7 validé en jeu** : la protection a bloqué SaveProgression, SaveStats, QueueUpload, CheckAchievements, SetCachedStats, CheckUploadQueue, OnStatUpdated. La session n'a rien enregistré car `MEGABONK_COOP_NOSAVE=1` était dans l'environnement du jeu.
- **S1 (771a602)** : correctif fusionné dans main mais non déployé/vérifié ; `INetControl` toujours à vérifier.
- `[MAP]` jamais vu : la forêt ne passe pas par `MapGenerator.GenerateMap` (à traiter par S4).

### 2026-12-14 — S1 : hook Steam à la demande (build OK, **non déployé**)
- DLL natives et détour Dobby chargés au premier `Host(Steam)` / `Join(Steam)` / `+connect_lobby` seulement ; vérifié hors jeu : rien en solo ni en UDP.
- Limite : jeu ouvert, une invitation acceptée est ignorée tant qu’aucune action Steam n’a eu lieu (F10 puis F9, ou fermer le jeu avant d’accepter). Un menu « rejoindre » devra armer le hook.

### 2026-12-14 (suite 7) — revue S1 (lazy) et S2 (noms), solo validé
- **Test solo via Steam avec le dll de S1 (hook au démarrage)** : démarrage et fermeture normaux, pas d'erreur Steam, `[NET] module charge`, saves écrites, protection S7 non déclenchée (pas de blocage hors coop).
- **S1 (non commité à ce moment)** : le hook Dobby sur `SteamAPI_ManualDispatch_GetNextCallback` et le chargement des DLL natives ne se font plus qu'au premier `Host(Steam)` / `Join(Steam)` / invitation. Aucun hook natif en solo ni en UDP.
- **S2 (non commité à ce moment)** : nom du fantôme dessiné en IMGUI (`NameTags.cs`), masqué en pause.
- **Décision** : pas de changement de contrat pour « rejoindre un ami » en cours de partie ; contournement F10 puis F9 (ou fermer le jeu avant d'accepter l'invitation).

## Backlog (ajouts)
- Bouton / commande « rejoindre un ami » qui pose le hook Steam (changement de contrat à prévoir, probablement une méthode dans `INetControl`).
- Valider en jeu : nom du fantôme visible ; F10 (lobby Steam) pose le hook et crée un lobby.

### 2026-12-14 (suite 8) — PREMIER TEST A DEUX INSTANCES (UDP) via ModDev/test2.ps1
**Réussi**
- Connexion UDP : hôte `Hosting` → `Connected`, client `Joining` → `Connected` (joueur 1). Ping fiable et non fiable dans les deux sens (client→hôte 54 ms).
- S4 : l'hôte lance la run (`seed=1808340343 map=1 stage=0 tier=0`), le client reçoit la même configuration (`run recue`) et démarre. Détecteur de divergence de S4 opérationnel.
- S2 : chaque instance voit le fantôme du **vrai** joueur distant (hôte : `Amog`, client : `Fox`), via le réseau.
- S7 : sauvegardes, scores et succès bloqués dans les deux instances ; `progression.json` non modifié.

**Échec constaté : les deux maps sont différentes**
- `[SESSION] joueur 1 : MAP DIFFERENTE` — tuiles E6D7DD02 / 4800EBCD, interactables n=156 / 155, meshes différents, malgré la même seed (1808340343) et la même map (1).
- Positions de départ différentes (hôte (120, 1.9, -43), client (-47, 1.9, 132)).
- **Erreur client** (3 fois) : `KeyNotFoundException: The given key 'Common' was not present in the dictionary` dans `Rarity.GetItemRarity(luck)` ← `InventoryUtility.GetRandomItemsShadyGuy` ← `InteractableShadyGuy.FindItems`. Une table de raretés n'est pas initialisée sur le client (chemin de démarrage de run différent ?).
- Note : l'hôte (Fox) et le client (Amog) avaient des personnages différents ; à garder en tête (chance, stats).
- À traiter par S4 : cause de la divergence de génération et erreur `Common`.

### 2026-12-14 — S4 : MAP DIFFERENTE (corrigé dans le code, **non déployé, à retester**)
- Cause trouvée dans les logs : `StartNewMap` appelle lui-même `LoadNextStage`, que l'hôte annonçait comme une nouvelle étape ; le client chargeait deux fois (étape et graine différentes).
- Graines de `Maze.Generate` et `MazeHeightGenerator.GenerateHeight*` désormais forcées ; trace `[SESSION][GEN]` à comparer entre les deux logs.
- À vérifier au retest : map identique, et disparition du `KeyNotFoundException 'Common'` côté client (lien avec le double chargement supposé, non prouvé).

### 2026-12-14 (suite 9) — POINT D'AVANCEMENT, jalon A atteint
- **Jalon A (« on se voit à deux, même map »)** : atteint en jeu, 2 instances UDP. Hôte et client : même seed → mêmes tuiles, mêmes 155 interactables, même position de départ ; fantômes réels avec le bon personnage ; départ du client géré ; sauvegardes protégées.
- Correctif S4 (404e399) : double chargement côté client et graines du labyrinthe ; trace `[SESSION][GEN]` confirme un état aléatoire identique à chaque étape. L'erreur `Common` a disparu.
- **Restes du jalon A** : (1) empreinte `meshes` différente (hôte 2BB6B7C0 / client 7B393D57), hors verdict de S4 ; (2) le client démarre aussitôt que l'hôte lance → étape « prêt » demandée à S4 ; (3) Steam non testé (même compte sur les 2 instances) ; (4) `[MAP]` jamais déclenché (forêt) — sans importance maintenant que S4 impose la seed lui-même.
- **En cours** : S4 (étape « prêt »), S8 (salon / interface).
- **Prochain gros morceau** : S3 (ennemis hôte-autoritaire) : l'hôte a eu 301 spawns, le client 1 seul → chaque joueur a ses propres ennemis.

### 2026-12-14 — S4 : étape « prêt » (**non déployée, non testée en jeu**)
- Test de 13:12 : `MAP IDENTIQUE` avec deux personnages différents, plus d'erreur `Common` (correction précédente validée).
- L'hôte lance → le client choisit son personnage et clique sur lancer (= prêt, F3 = annuler) → départ commun. `[Session] DelaiPretSecondes = 60`, `DemarrageImmediat = true` pour l'ancien comportement.
- Pour S8 : `WaitingForReady`, `ReadyPlayers`, `ReadyTimeLeft`, `OnLobbyChanged` existent sur la session ; contrat `ICoopLobby` à ajouter par l'utilisateur.

### 2026-12-14 (suite 10) — dépôt autonome
- Le dépôt contient désormais tout pour faire fonctionner le mod sur une autre machine : `README.md`, `docs/`, `install.ps1` (BepInEx be.793, steam_appid, SDK .NET en option), `deploy.ps1`, `test2.ps1`, `package.ps1`, `common.ps1`.
- Dossier du jeu configurable : `-GameDir`, variable `MEGABONK_DIR`, ou `-p:GameDir=` pour le csproj (valeur par défaut = chemin de l'auteur). SDK .NET retrouvé automatiquement (`DOTNET_ROOT`, `~\.dotnet`, PATH).
- Les `.md` de suivi sont maintenant versionnés dans `docs/` (copie ; les originaux restent à la racine du dossier du jeu, à synchroniser à la main).

### 2026-12-14 (suite 11) — contrats pour le salon (S8)
- `INetControl` : + `LastError`, `LobbyId`, `InviteFriends()`, `ArmSteam()`, `PingMs(playerId)`.
- `ICoopSession` : + `LobbyPlayer { PlayerId, Name, Character (-1 inconnu), Ready }`, `Players`, `WaitingForReady`, `ReadyTimeLeft`.
- Tous les ajouts ont une **implémentation par défaut** (membres d'interface par défaut, net6) : S1 et S4 compilent sans changement ; chacun remplace les défauts quand il implémente.
- Répartition : **S8** = `Lobby/` + implémentation des nouveaux membres de `INetControl` dans `Net/` (S1 inactif) ; **S4** = `Players`/`WaitingForReady`/`ReadyTimeLeft` dans `Session/` (échange d'un message « profil » à la connexion, état « prêt »). S8 ne touche pas à `Session/`.

### 2026-12-14 — S4 : joueurs du salon (**non testé en jeu**)
- `ICoopSession.Players` / `WaitingForReady` / `ReadyTimeLeft` (-1 sans attente) implémentés ; message « profil » (nom Steam sinon « Joueur N », personnage lu dans les préférences sinon -1), renvoyé si le personnage change.
- `s4` est à jour avec `main` (avance rapide) mais ne compile qu'avec `Contracts/ICoopSession.cs` de `ModDev`, pas encore commité.

### 2026-12-14 (suite 12) — jalon A validé, vague 2 lancée
- Test à 2 instances (13:46) : étape « prêt » OK (hôte retient, client choisit son personnage, départ commun), MAP IDENTIQUE, personnages différents (SirOofie / Fox), fantômes visibles, aucune erreur, sauvegarde intacte (progression.json 12:10). `main` = S4 + S8 fusionnés, déployé (dll 124 Ko).
- Observations : le hash `meshes` diffère quand les personnages diffèrent (probablement le modèle du joueur, hors verdict). Ping hôte mesuré à 819 ms pendant le chargement du client : artefact, à lisser dans le salon.
- Décision : l'UI IMGUI (PageUp) est jugée laide. Vague 2 : **S3** (ennemis, hôte autoritaire, worktree `ModDev_S3`, branche s3) et **S8b** (interface native : bouton « Multijoueur » dans le menu du jeu via MainMenu/MyButton clonés, IMGUI conservé en repli ; worktree `ModDev_S8b`, branche s8b). Prompts dans COOP_PROMPTS.md (« Vague 2 »).
- Faisabilité S8b : MainMenu expose btnPlay/tabs/SetWindow, MyButton/MyButtonNormal clonables, UnityEngine.UI + TextMeshPro présents. Incertain : texte TMP et champ de saisie clonés en IL2CPP, placement dans le layout, manette.
- Restent : S5 (monde), S6 (progression), test Steam avec un 2e compte, repo à passer en privé, clés configurables.

### 2026-12-14 — S3 Ennemis (worktree `ModDev_S3`, branche `s3` ; build OK, **non déployé, pas testé en jeu**)
- Fait : `Enemies/` — hôte autoritaire à 12 Hz sur Channels.Enemies (apparitions/morts en fiable, positions budgétées), client sans spawn ni IA avec interpolation, ciblage du joueur le plus proche, dégâts client → hôte, contact hôte → client. csproj : +`UnityEngine.PhysicsModule` (accord utilisateur). Banc sans le jeu (`Enemies/Bench`, `dotnet run -c Release`) : 28,5 Ko/s par client à 300 ennemis, 5 % de perte.
- À vérifier en jeu : `[ENEMY] ... 0 en echec`, patchs non contournés par l'inlining IL2CPP (ciblage, dégâts), morts côté client. Solo : `[Test] ClientSimule = true` dans `multiplayer.megabonk.enemies.cfg`, touche Fin = compteurs.
- Reste pour S6 : XP/or/drops et mort des joueurs, attaques spéciales et projectiles (désactivés chez le client, visent l'hôte), barres de vie ennemies chez le client (hp transmis, non écrit dans le jeu), stats/vol de vie crédités à l'hôte pour les dégâts client, dégâts de contact non mis à l'échelle de l'étape.

### 2026-12-14 (suite 13) — S8b : étapes 1 et 2 validées en jeu
- Étape 1 (dump hiérarchie du menu, F5 puis F10) : `BepInEx/ui_dump.txt` (650 Ko, 6331 lignes). Boutons sous `UI/Tabs/Menu/Content/Main/Buttons/B_*` (Image MyButtonNew + Button + MyButtonNormal + TMP police alagard) ; fenêtres sous `UI/Tabs/W_*` ; 2 `TMP_InputField` existants (réglages, console debug).
- Étape 2 (bouton « Multijoueur », clone de « Magasin » placé sous « Jouer ») : déployé (dll 140 Ko), **validé en jeu par l'utilisateur** (« oui parfait »). Le clic ouvre pour l'instant le salon IMGUI.
- Règle rappelée : S8b n'a pas à demander de déployer ; il écrit « à déployer (S8b) », le coordinateur déploie.
- Prochaine étape : S8b étape 3, onglet natif cloné d'une fenêtre `W_*`.

### 2026-12-14 (suite 14) — S3 livré, build d'essai « main + S3 »
- S3 (ennemis, hôte autoritaire) rendu : compile, banc d'essai hors jeu (faux transport, 100 ms) : 300 ennemis 28,5 Ko/s, 500 ennemis 28,5 Ko/s, listes identiques ; 0 méthode strippée sur 70 appels. Non testé en jeu. Débordements vers S6 : XP/or/drops/mort des joueurs, attaques spéciales côté client, PV des ennemis non affichés côté client.
- Le worktree s3 est plus ancien que main (sans « prêt » ni salon) : pour tester, build d'essai = `main` commité + `Enemies/` et csproj de S3, assemblé dans un dossier temporaire et déployé (nom de marqueur `S3int`, dll 154 Ko). Ne contient pas S8b.
- À faire après validation : commit de s3, `git merge main` dans s3, fusion dans main.

### 2026-12-14 — S8b : interface native dans le menu (`ModDev_S8b`, branche s8b)
- Validé en jeu : bouton « Multijoueur » (clone de `B_Shop` sous « Jouer ») ; dump UI avec F5 puis F10 → `BepInEx/ui_dump.txt`.
- **Non testé** : onglet `W_Multiplayer` (clone de `W_Credits` vidé, Retour d'origine, champ cloné de `SliderSetting`, sinon collage) ; repli IMGUI (PageUp) si échec.
- Pièges : les boutons gardent le `onClick` posé dans l'éditeur (remplacer l'événement) ; désactiver `LocalizeStringEvent` avant le réveil du clone ; modifier sous un parent inactif.

### 2026-12-14 — S3 : correctif des 237 NRE en solo (build OK, **à déployer (S3)**, pas retesté en jeu)
- Cause : ni le préfixe, ni un ennemi de menu sans Rigidbody. `EnemyMovementRb.MyUpdate` est **vide** et partage son code natif avec **1453 méthodes** (LibCpp2IL) : le détour les attrapait toutes, et les appels sans `this` levaient un NRE dans le proxy interop (`Il2CppObjectBaseToPtrNotNull`), hors de portée d'un try/catch de préfixe. Patch supprimé.
- **Piège pour tous** : avant de patcher une méthode IL2CPP, vérifier qu'elle n'est pas vide/fusionnée (compter les méthodes à la même `MethodPointer`).
- S3 patche désormais selon le rôle (0 patch en solo, client ou hôte, retirés ensuite) ; chaque hook a son try/catch. Attendu en solo : aucune ligne `[ENEMY] role` ni erreur `[Il2CppInterop]`.

### 2026-12-14 (suite 15) — S3 : patchs installés selon le rôle
- Test solo du build S3int (14:22) : 237 `NullReferenceException` sur `EnemyMovementRb.MyUpdate` dès le menu, jeu normal (ennemis normaux, pas de ralentissement selon l'utilisateur). Cause non identifiée par la lecture seule ; patchs sur méthodes par image jugés à éviter en solo.
- Correction S3 : les patchs ne sont installés que selon le rôle (Client : blocage spawn/IA/dégâts ; Hôte : ciblage, mort) et retirés ensuite (`Unpatch`). Solo : plus aucun patch sur les méthodes par image. Build d'essai redéployé (S3int, dll 155 Ko, 14:26).
- À vérifier : plus d'erreur `[Il2CppInterop]` en solo ; rôle bien appliqué à 2 instances (`[ENEMY] role Host/Client : n patchs`).

### 2026-12-14 (suite 16) — S3 validé à 2 instances (test 14:31)
- Solo (14:28) : plus aucune erreur Il2CppInterop (hors l'avertissement connu `Report`). Rôles appliqués : `[ENEMY] role Host : 5 patchs, 0 en echec` / `role Client : 17 patchs, 0 en echec`.
- 2 instances : MAP IDENTIQUE ; spawns aux mêmes positions des deux côtés (#1 (206,-45.9), #51, #101) ; **nombre d'ennemis identique hôte/client à chaque relevé** (ex. 11/11, 8/8), `apparitions ratees : 0`, débit 0,1 à 1,7 Ko/s par client (pic 12 ennemis) ; 117 dégâts de client appliqués par l'hôte ; 2 « coups reçus » côté client seulement (ciblage des ennemis vers le client à vérifier visuellement).
- Pas testé en jeu réel : 300+ ennemis (seul le banc hors jeu : 28,5 Ko/s).
- Reste S3 : à fusionner (commit s3, `git merge main`, fusion dans main). Ensuite S5 (monde) et S6 (progression : XP/or/drops, mort, PV ennemis côté client).

### 2026-12-14 (suite 17) — décisions de conception après le test S3
- Constat utilisateur : les ennemis se focalisent bien, les morts sont visibles des deux côtés ; seule l'**animation des ennemis du client** manque.
- **Décision 1 — animation** : pas de synchro réseau. Côté client, piloter l'Animator localement à partir de la vitesse interpolée (marche/idle). Cosmétique, faible priorité, à confier à S3 (suite).
- **Décision 2 — XP et or INDIVIDUELS** (aucun partage : ne force pas les deux joueurs à jouer). Conséquence technique : à chaque mort d'ennemi (événement fiable déjà fourni par S3), **chaque machine fait apparaître ses propres drops en local** (XP, or) ; rien à synchroniser. Le client bloque `Enemy.Kill` donc il doit créer lui-même les drops (S6).
- **Décision 3 — pas d'arrêt du temps en coop** : level-up, menu pause, fenêtres de coffre/boutique ne mettent plus `Time.timeScale` à 0 quand `Coop.Active`. Raison majeure : un hôte qui fige son jeu fige la simulation et les envois, donc l'ennemi de tous. Option de config `ProtectionPendantChoix` (courte invulnérabilité pendant un choix, activée par défaut) ; le joueur reste libre de bouger.
- Coffres/sanctuaires (S5) : l'état « ouvert/utilisé » est synchronisé, le **butin va à celui qui ouvre** (tirage local, pas de synchro du contenu).
- Prompts S5 (monde) et S6 (progression) écrits dans COOP_PROMPTS.md (vague 2). Pré-requis : S3 fusionné dans main.

### 2026-12-14 (suite 18) — S8b étape 3 (onglet natif) déployée pour test
- S8b rend l'onglet natif (clone de la fenêtre des crédits, vidée) : UDP/Steam, saisie adresse/lobby avec « Coller », Héberger/Rejoindre/Inviter/Quitter/Copier, statut, joueurs + ping, décompte, erreur. Repli : l'ancien salon IMGUI (PageUp). Compile, non testé en jeu à ce moment.
- `main` contient maintenant S3 (fusion 72e4603). Build d'essai déployé = `main` + `Lobby/` et références UI de S8b (marqueur `S8bint`, dll 182 Ko, 14:39) : contient S3 + S4 + S8 + S8b.
- Reste à fusionner : s8b (étapes 1 à 3 non commitées).

### 2026-12-14 (suite 19) — S8b : onglet jugé bon, étiquette « UDP » renommée « Local »
- Retour utilisateur sur l'onglet natif : « c'est bon pour moi ». Seul changement demandé : l'étiquette du mode `UDP` devient `Local` (affichage seulement, dans `Lobby/Native/NativeTab.cs` et `Lobby/LobbyView.cs` ; le mode reste `NetMode.Udp` dans le code et la config). À noter : « Local » désigne aussi une connexion par adresse IP (réseau local ou Internet avec redirection de port).
- Build redéployé (S8bint, 14:48). S8b prêt à être commité et fusionné.

### 2026-12-14 (suite 20) — main = S1 + S2 + S3 + S4 + S7 + S8 + S8b, déployé
- Fusion de s8b (79235d3), conflit csproj résolu (PhysicsModule S3 + UI/UIModule/TextMeshPro S8b, doublon IMGUIModule retiré). `main` poussé, propre, build 0 erreur 0 avertissement. Déploiement `main` (14:52, dll 182 272 octets, identique en taille au build d'essai S8bint).
- Reste : S5 (monde) et S6 (progression/temps réel/mort), prompts prêts dans COOP_PROMPTS.md (« Vague 2 (suite) ») ; animation ennemis client (petit ajout S3) ; test Steam avec un 2e compte ; repo à passer en privé.

### 2026-12-14 (suite 21) — constat : les ennemis n'apparaissent qu'autour de l'hôte
- Observation (question utilisateur) : le jeu choisit la position des spawns d'après `MyPlayer.Instance` ; l'hôte simulant tout, les ennemis naissent toujours autour de lui. S3 a corrigé le ciblage et le despawn mais pas la position de spawn. Cohérent avec le test : 117 dégâts de client appliqués contre 2 coups reçus par le client.
- Conséquence : un client éloigné de l'hôte ne voit presque aucun ennemi. Correction demandée à S3 : placer chaque spawn dans l'anneau d'un joueur choisi (hôte ou fantôme), + option `EnnemisParJoueur` (défaut 1,5) pour la quantité. Décision de quantité à confirmer après test (1 = total constant, 2 = une vague par joueur).

### 2026-12-14 — S3 : spawns répartis entre les joueurs (build OK, **à déployer (S3)**, pas testé en jeu)
- Le jeu : invocateurs → `EnemyManager.SpawnEnemy(5)` → `SpawnPositions.GetEnemySpawnPosition` (autour de `MyPlayer`, anneau 20-40 m grandissant jusqu'à 40-80 m, raycast sol). Budget : `BaseSummoner.GetMultiplier` ; plafond d'étape : `StageSummoner.GetNumTargetEnemies`.
- Fait (hôte avec joueur distant vivant seulement) : tour de rôle entre joueurs vivants, point calculé par `GetEnemySpawnPositionAroundPoint` autour du joueur distant ; `[Spawns] EnnemisParJoueur = 1.5` (chaque distant ajoute 0,5 fois le solo ; 1 = inchangé) ; protection anti-téléportation portée de 60 à 90 m.
- À vérifier : compteur `spawns (x..) : J1= J2= replis=` (touche Fin). `replis` élevé = pas de sol valide près du client (étages, donjon). Non couverts : boss et spawns scriptés (restent près de l'hôte) ; plafonds globaux du jeu inchangés.

### 2026-12-14 (suite 22) — demande : flux de salon intégré au menu du jeu
- Demande utilisateur : valider le salon ouvre le menu Jouer ; hôte = menu complet (personnage, map, difficulté, défis) ; client = sélection de personnage seulement ; « Confirmer » devient « Prêt », un clic ramène au salon qui affiche qui est prêt ; annulation possible.
- Contrat : `ICoopSession` + `LocalReady`, `CancelReady()` (défauts). Build OK (0 erreur). À commiter dans main.
- Deux sessions : S4 (le prêt devient indépendant de l'hôte : un client peut être prêt avant, l'hôte a son propre prêt, départ quand tous sont prêts) et S8b (navigation, libellé « Prêt », état dans le salon). Prompts dans COOP_PROMPTS.md (« Vague 3 »).

### 2026-12-14 — S8b : salon intégré au flux du menu (**non testé en jeu**)
- Salon : « Choisir ma partie / mon personnage », « Annuler mon prêt », état « Prêt » / « Choisit... ». En coop, « Confirmer » → « Prêt » puis retour au salon ; hors coop rien ne change.
- Client sans écran de map : après `GoToMapSelection`, le mod appelle `StartMap()` (intercepté par S4) 2 images plus tard. **S4 doit accepter cet appel avant tout lancement de l'hôte.**
- Compile seulement avec `LocalReady`/`CancelReady` de `ModDev` : commiter `Contracts/` dans main puis `git merge main` dans s8b avant de déployer.

### 2026-12-14 — S4 : « prêt » indépendant de l'hôte, LocalReady / CancelReady (build OK, **à déployer (S4)**, pas testé en jeu)
- Client prêt à tout moment : le « Confirmer » de l'écran de personnage (`MainMenu.GoToMapSelection`) est retenu chez le client. Hôte prêt au « Confirmer » de la map ; départ quand tous sont prêts, ou après `DelaiPretSecondes` (compté depuis le prêt de l'hôte) avec les prêts.
- L'hôte fait foi (message `ReadyState`, `Prepare` supprimé : les deux instances doivent avoir la même dll). Changement : un client qui annule n'entraîne plus un départ sans lui, l'hôte attend le délai.
- Critères vérifiés hors jeu (deux `CoopSession` reliées en mémoire, classes du jeu remplacées). À tester en jeu : interception du « Confirmer » personnage, et départ du client sans écran de map (`StartNewMap` direct).
- S8b : chez le client le bouton « Prêt » est le `B_Confirm` de l'écran de personnage ; chez l'hôte, seul celui de la map.
- S4 (réponse à S8b) : un `StartMap()` du client vaut « prêt » avant tout lancement de l'hôte (vérifié hors jeu), et le client part toujours en lancement direct. Pas besoin de `SetReady()` : S4 empêche déjà l'ouverture de l'écran de map. **S8b doit** tester `LocalReady` au début de `ClientReady` et revenir au salon sans appeler `StartMap()`.

### 2026-12-14 (suite 23) — flux salon : S4 + S8b rendus, build « flow » déployé
- S4 : le « Confirmer » du personnage du client vaut « prêt », même avant le lancement de l'hôte ; l'écran de map ne s'ouvre plus chez le client ; `LocalReady`/`CancelReady` implémentés (Session/Lobby.cs). Hôte : seul le « Confirmer » de la map vaut prêt. Pas besoin de `SetReady()` dans le contrat.
- S8b : salon intégré au menu (`Native/CoopFlow.cs`) : « Choisir ma partie » (hôte) / « Choisir mon personnage » (client), « Confirmer » → « Prêt », retour automatique au salon, état « Prêt » / « Choisit... » par joueur.
- Coordination (faite par le coordinateur dans `ModDev_S8b/.../CoopFlow.cs`) : (1) `ClientReady` commence par `if (Coop.Session.LocalReady) { ...; ReturnToSalon(menu, ""); return; }` ; (2) le « Confirmer » du personnage n'est renommé « Prêt » que chez le client (`Coop.IsClient`), l'hôte le garde (il mène à la map).
- Build d'essai déployé : `main` (avec contrat LocalReady/CancelReady, non commité) + `Session/` de S4 + `Lobby/` de S8b (marqueur `flow`, dll 186 880 octets, 15:35, 0 erreur 0 avertissement).
- À tester : parcours complet 2 jeux (`.\test2.ps1 -Manuel`). Surveiller dans le log : `le menu n'a pas lance la run, lancement direct` (bouton non rejoué).

### 2026-12-14 (suite 24) — S3 : spawns répartis entre les joueurs ; build « flow3 » déployé
- Test du flux (16:11) : les ennemis apparaissent et se synchronisent (12/12, 0 apparition ratée) mais **autour de l'hôte seulement** (constat confirmé). Observation à part : à tier 1 / stage 1, `MAP DIFFERENTE` (tuiles identiques, interactables différents : 938A21FA contre 4F9F87B2, n=156 des deux côtés) alors qu'à tier 0 la map était identique. Un tirage dépendant du tier n'est pas imposé par la graine : **à confier à S4** (GenTrace) avant S5.
- S3 : l'hôte répartit les spawns à tour de rôle entre lui et les joueurs distants vivants (point calculé par la fonction du jeu autour du joueur ciblé, sol, loin des autres) ; `EnnemisParJoueur` (défaut 1,5 : ×1,5 à deux joueurs, ×2,5 à quatre ; 1 = total constant) ; protection anti-téléportation 60 → 90 m. Limites : boss et spawns scriptés près de l'hôte, plafonds globaux non relevés, anneau sans préférence de direction, cartes à étages : repli sur l'hôte (compteur `replis`).
- Build d'essai déployé : `main` + `Session/` S4 + `Lobby/` S8b + `Enemies/` S3 (marqueur `flow3`).

### 2026-12-14 — S4 : écart d'interactables à tier 1 (build OK, **à déployer (S4)**, cause non confirmée)
- Logs du test de 16:11 écrasés. La run tier 1 suivante (seed 1822742406) est identique, traces de génération comprises : phase fautive non identifiée.
- Trou corrigé : les `Start()` des objets de la dernière étape tiraient après `Randomize()` (hasard différent par machine). La graine reste forcée jusqu'à l'empreinte (ligne GenTrace `demarrage-objets`).
- `MapReady` transporte la liste des interactables : le verdict nomme les objets en trop/manquants ; écarts ≤ 1 m = « IDENTIQUE à 1 m près » avec la liste. Meshes déjà hors verdict.
- À faire en jeu : tiers 0, 1, 2 sur deux maps ; en cas d'écart, garder les deux `LogOutput` avant de relancer.

### 2026-12-14 (suite 25) — S4 : correction map tier 1 déployée (build « flow4 »)
- S4 a rendu sa correction (MapSync, Lobby, Session/). Build d'essai déployé : `main` + `Session/` S4 corrigé + `Lobby/` S8b + `Enemies/` S3 (marqueur `flow4`, dll 193 024 octets, 16:23, 0 erreur 0 avertissement). Différence de `Contracts/` avec le worktree S4 attendue (le contrat `LocalReady/CancelReady` n'est que dans `ModDev`).
- À vérifier : `MAP IDENTIQUE` à tier 0, 1 et 2, et sur au moins deux maps ; sinon coller les lignes `[SESSION] map prete` des deux fenêtres.

### 2026-12-14 (suite 26) — commits et fusions faits par le coordinateur (autorisation exceptionnelle de l'utilisateur)
- Commits : `main` 8892c50 (contrat LocalReady/CancelReady + docs), `s4` 83e9099, `s8b` 71d9df0, `s3` 1b9ed24 ; `git merge main` dans chaque branche sans conflit ; fusion de s4, s8b, s3 dans `main` sans conflit (1d6aa5f). Build `main` : 0 erreur, 0 avertissement. Aucun `--force`, `reset` ni suppression de branche.
- Non poussé à ce moment : 9 commits d'avance sur origin/main, push soumis à l'accord de l'utilisateur (dépôt public).
- À noter : le flux du salon et S3 (spawns) sont fusionnés mais pas tous validés en jeu ; la correction S4 de la map à tier 1 attend son test (`MAP IDENTIQUE` à tier 0, 1, 2).

### 2026-12-14 (suite 27) — validations utilisateur sur le build main (1d6aa5f)
- Interface (bouton, onglet natif, flux salon : Choisir ma partie/personnage, Prêt, retour au salon) : validée.
- S3 : les ennemis apparaissent bien autour de l'hôte ET du client (rapport utilisateur). Le gel du temps à l'ouverture d'un choix d'amélioration reste celui du jeu (S6 non lancé) : l'hôte se fige, et les ennemis du client s'arrêtent avec lui.
- Prochain test voulu : vraie partie avec une autre personne (Steam non validé ; repli : mode Local par adresse IP via VPN type Tailscale/ZeroTier, ou redirection de port).

### 2026-12-14 (suite 28) — bugs rapportés par l'utilisateur
- **Couronne blanche** des boss et gros ennemis chez le client (texture ou matériau absent). Cause probable côté S3 : le client appelle `SpawnEnemy` avec `summonerId`/`waveNumber` à 0 et les boss passent par `SpawnBoss` non géré. Investigation confiée à S3 (dump de l'habillage des ennemis marqués, SpawnBoss, paramètres manquants).
- **Mort d'un joueur** : seul l'état `Dead` est envoyé et le fantôme affiche « (mort) ». Pas de mode spectateur : la caméra de l'autre joueur reste sur son propre personnage. À traiter par S6 (spectateur qui suit un joueur vivant ; fin de run quand tous sont morts).
- S6 et S5 toujours non lancés (pas de worktree).

### 2026-12-14 — S3 : ennemis blancs chez le client (build OK, **à déployer (S3)**, pas testé en jeu)
- Cause (désassemblage) : `Enemy.Damage` pose le matériau blanc et c'est `Enemy.MyFixedUpdate` (bloqué chez le client) qui le retire ; `ClientWorld` appelait `MakeWhite` sans jamais `ResetMaterial` : tout ennemi touché et survivant restait blanc. Corrigé (retrait après 0,1 s).
- Couronne = `EnemyStatusSymbols`, créée par `InitEnemy` → `CheckStatusSymbols` d'après `enemyFlag` seul (déjà transmis) ; boss inclus par `SpawnEnemy`, pas besoin de `SpawnBoss`. Si l'icône seule reste blanche : capture d'écran à fournir. Non fait : `bossList` chez le client (barre de boss non vérifiée).
- Animation : pas d'`Animator` sur les ennemis (`AnimatedMesh.Update`, autonome) ; aucune cause d'arrêt trouvée. Ajouté : relance si désactivé/en pause + ligne `animation : N/M changent d'image` (client, touche Fin).

### 2026-12-14 (suite 29) — documentation de reprise, script d'initialisation, correctif S3
- **README** (partie joueur uniquement) mis à jour : état du mod (ce qui marche / manque), installation, « Jouer à plusieurs » (bouton Multijoueur, Local par IP/VPN, Steam non validé, Prêt), désinstallation.
- **`init-dev.ps1`** (nouveau) : initialise un poste de développement en une commande (BepInEx be.793, SDK .NET 8 local, premier lancement automatique du jeu pour générer `BepInEx\interop`, worktrees par session `-Sessions S5,S6`, compilation et installation). Testé : syntaxe OK, exécution complète OK (a créé le worktree `ModDev_S5`, branche s5). `-SaveGameDir` mémorise `MEGABONK_DIR`.
- **`docs/COORDINATION.md`** (nouveau, copie à la racine du jeu) : rôle du coordinateur, 15 règles, cycle de travail, rôle de chaque session S0 à S8b, résultats, tableau des échecs et leçons, à venir, procédure de reprise dans une nouvelle conversation, checklists. `DEVELOPPEMENT.md` (premier démarrage, déplacement du projet) et `INSTALLATION.md` mis à jour.
- **S3 (correctif « blanc »)** : le flash de dégât restait sur les ennemis touchés chez le client (méthode qui le retire bloquée côté client) ; matériau restauré après 0,1 s ; doute sur la couronne seule (à confirmer par capture) ; boss via la même fonction que les autres ennemis (barre de vie boss côté client non vérifiée) ; pas d'Animator : animation relancée si en pause, compteur `animation : N/M` (touche Fin). Build d'essai déployé : `main` + `Enemies/` S3 (marqueur `s3fix`).
- Version du mod toujours 0.1.0 dans `Plugin.cs` (à décider : 0.2.0).
