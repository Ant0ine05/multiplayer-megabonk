# Coordination du projet : rôle du coordinateur et des sessions

Ce document explique **comment le projet est piloté** : qui fait quoi, les règles, le cycle de travail, où on en est (résultats, échecs, à venir) et comment reprendre la main dans une nouvelle conversation.
Documents liés : `COOP_OBJECTIVES.md` (contrats et objectifs détaillés), `COOP_PROMPTS.md` (prompts prêts à coller), `MULTIPLAYER_MOD.md` (journal daté), `DEVELOPPEMENT.md` (scripts et tests).

---

## 1. Principe
Le mod est découpé en **objectifs indépendants** (S0 à S8b). Chaque objectif = **un dossier de code** = **une session Claude Code** dans **son propre worktree git** (`ModDev_S3`, branche `s3`, etc.).
Les modules ne se parlent que par des **contrats** (`MegabonkCoop/Contracts/`). Une session ne modifie jamais le dossier d'une autre.
Une session (la **principale**, celle du coordinateur) pilote l'ensemble ; l'**utilisateur** reste le seul à pousser du code et à décider.

## 2. Rôle du coordinateur (la session principale)
**Ce que le coordinateur fait**
- Définit les objectifs et écrit les **prompts** des sessions (`COOP_PROMPTS.md`).
- Possède le **socle** : `Contracts/`, `Plugin.cs`, les scripts (`deploy.ps1`, `test2.ps1`, `install.ps1`, `init-dev.ps1`, `package.ps1`), les docs. Les sessions n'y touchent pas ; si un contrat manque elles s'arrêtent et le demandent.
- **Relit chaque rapport** de session avant fusion : conformité au contrat, solo intact (`Coop.Active` faux = no-op), pas de patch sur une méthode appelée à chaque image en solo, protection des sauvegardes, compilation de l'ensemble.
- **Construit et déploie** le dll dans le jeu (seul le coordinateur déploie), un seul dll à la fois, puis donne à l'utilisateur la **liste de test** précise.
- **Lit les logs** du test, conclut (validé / à corriger), renvoie la correction à la bonne session.
- Tranche les **conflits** entre sessions et les conflits git (en gardant les deux côtés quand ce sont des ajouts indépendants).
- Tient à jour **le journal et le suivi** à chaque étape (`MULTIPLAYER_MOD.md`, tableau de `COOP_OBJECTIVES.md`), en synchronisant les copies (racine du jeu et `docs/`).
- Dit **honnêtement** ce qui est testé et ce qui ne l'est pas.

**Ce que le coordinateur ne fait pas**
- Il ne code pas à la place d'une session, sauf correction minime et signalée (exemples : 2 lignes de coordination entre S4 et S8b, résolution d'un conflit de `csproj`).
- Il ne pousse sur GitHub, ne force rien, ne supprime aucune branche, sans accord explicite de l'utilisateur.
- Il ne déploie pas pendant qu'un jeu est ouvert.

## 3. Règles (à respecter par tout le monde)
**Git**
1. **Seul l'utilisateur** fait `git add / commit / push`. Autorisation **exceptionnelle et ponctuelle** : le coordinateur peut commiter et fusionner quand l'utilisateur le dit explicitement ; le **push** reste soumis à un accord distinct (dépôt public).
2. Jamais `--force`, `reset --hard`, suppression de branche, ni `git stash` nu (la pile est partagée entre worktrees).
3. Chaque commit se termine par `Co-Authored-By: Claude <noreply@anthropic.com>` (ligne exacte donnée par l'environnement).
4. Ordre de fusion : la session livre → l'utilisateur (ou le coordinateur autorisé) commite la branche → `git merge main` dans la branche → fusion dans `main` → build de contrôle.

**Déploiement et tests**
5. **Une session ne déploie jamais** dans le jeu. Elle écrit « à déployer (Sx) » ; le coordinateur déploie. `deploy.ps1` refuse d'écraser un dll d'un autre objectif de moins de 15 min (`-Force` pour passer outre).
6. **Un seul dll et un seul test en jeu à la fois.** Si une branche est plus ancienne que `main`, le coordinateur assemble une **build d'essai** (main + dossier de la session) dans un dossier temporaire.
7. Le jeu doit être **fermé** avant un déploiement.
8. Tests à deux sur une machine : `MEGABONK_COOP_NOSAVE=1` toujours (le script le fait), sinon les instances écrasent la sauvegarde.

**Code**
9. `Coop.Active` faux ⇒ **tous les patchs sont des no-op** : le jeu reste 100 % solo. Les patchs sur les méthodes appelées à chaque image ne s'installent **que selon le rôle** (hôte / client) et se retirent ensuite.
10. IL2CPP : pas de `AddComponent<T>()` générique (`AddComponent(Il2CppType.Of<T>())`), pas de `GUI.TextField`, `try/catch` autour de tout appel au jeu, `ClassInjector.RegisterTypeInIl2Cpp` pour les `MonoBehaviour`.
11. Contrats : **ajouts seulement**, avec implémentation par défaut (membres d'interface par défaut) pour ne casser personne.
12. Aucune sauvegarde, aucun score, aucun succès en coop (`SaveGuard` de S7).
13. Scripts PowerShell **sans accents** (PowerShell 5.1 lit mal l'UTF-8 sans BOM).

**Documentation**
14. Chaque étape = une entrée datée dans `MULTIPLAYER_MOD.md`. Le tableau de suivi de `COOP_OBJECTIVES.md` est mis à jour à chaque changement de statut.
15. Le **README ne contient que la partie joueur** ; tout le reste va dans `docs/`.

## 4. Cycle de travail (par objectif)
1. **Prompt** : le coordinateur écrit le prompt (bloc commun + objectif + critères d'acceptation). L'utilisateur le colle dans la session.
2. **Travail** : la session code dans son dossier, compile, teste hors jeu (faux transport, banc d'essai), puis rend un **rapport** : ce qui est fait, ce qui n'est pas testé, fichiers modifiés, message de commit, « à déployer (Sx) ».
3. **Revue** : le coordinateur lit le code (et pas seulement le rapport), vérifie les règles ci-dessus et compile l'ensemble.
4. **Déploiement** : le coordinateur déploie une build d'essai et donne une liste de test courte et ordonnée.
5. **Test en jeu** par l'utilisateur ; `.\test2.ps1 -Logs` ; le coordinateur lit les logs et conclut.
6. **Correction** (retour à 1) ou **fusion** : commit, `git merge main`, fusion dans `main`, build, déploiement propre de `main`, entrée de journal.

**Modèle de rapport attendu d'une session** : (a) fait, (b) vérifié hors jeu, (c) non testé en jeu, (d) risques à surveiller, (e) fichiers modifiés, (f) message de commit, (g) « à déployer (Sx) ».

## 5. Les sessions
| Session | Dossier de code | Rôle | Statut |
|---|---|---|---|
| **Coordinateur** (S0) | `Contracts/`, `Plugin.cs`, scripts, `docs/` | socle, contrats, revue, déploiement, journal | actif en permanence |
| **S1** Transport | `Net/` | `INetTransport` / `INetControl` : Local (UDP) et Steam, ping, erreurs, lobby, invitations | ✅ Local validé ; **Steam non testé** |
| **S2** Joueur distant | `Players/` | fantôme de l'autre joueur, nom (IMGUI), état (`IPlayerRegistry`) | ✅ |
| **S3** Ennemis | `Enemies/` | hôte autoritaire : snapshots, interpolation, ciblage, spawns répartis, dégâts du client | ✅ synchro et spawns ; correctif « blanc » à déployer ; animation et 300+ ennemis à valider |
| **S4** Session | `Session/` | graine commune, étape « prêt » (`LocalReady`, `CancelReady`), joueurs du salon, empreinte de map | ✅ ; correction map tier 1 à confirmer |
| **S5** Monde | `World/` | coffres, sanctuaires, interactables : états synchronisés, butin au joueur qui ouvre | ⏳ non commencé (dossier prêt) |
| **S6** Progression | `Progression/` | **pas d'arrêt du temps en coop**, XP et or individuels (drops locaux), dégâts, mort et spectateur | ⏳ non commencé — **priorité** |
| **S7** Sécurité / Debug | `Safety/`, `Debug/` | blocage des sauvegardes, overlay F5, console Inser, 2 instances | ✅ |
| **S8** Salon IMGUI | `Lobby/` | panneau IMGUI (PageUp), repli de l'interface native | ✅ |
| **S8b** Interface native | `Lobby/Native/` | bouton « Multijoueur » dans le menu du jeu, onglet salon, « Prêt », retour au salon | ✅ validé par l'utilisateur |

Dépendances : S4 → S5 (graine et map identique) ; S3 + S2 → S6 ; S1 → tout (transport).

## 6. Résultats à ce jour
**Validé en jeu** : chargement du mod, solo intact, sauvegarde protégée ; réseau Local à deux instances ; fantôme ; même map (tier 0) ; étape « prêt » ; ennemis synchronisés (mêmes ennemis, morts visibles des deux côtés, 0 apparition ratée, ≤ 1,7 Ko/s pour 12 ennemis) ; apparitions autour de l'hôte **et** du client ; bouton et onglet « Multijoueur », flux salon (choisir sa partie/personnage → Prêt → retour au salon).
**Pas encore testé** : Steam (lobby, invitation) ; 300+ ennemis en vraie partie ; map identique à tier 1 et 2 ; « Annuler mon prêt » ; animation des ennemis du client ; couronne des élites ; quatre joueurs ; test avec une personne distante.
**Connu manquant** : le jeu se fige quand l'hôte choisit une amélioration (S6) ; coffres non synchronisés (S5) ; pas de mort/spectateur (S6) ; XP et or non gérés à deux (S6).

## 7. Échecs rencontrés et comment on les a gérés
| Échec | Cause | Réponse | Règle tirée |
|---|---|---|---|
| Le mod ne chargeait pour aucune session | un patch visait une méthode inexistante (`MapGenerationController.GenerateMap`, en fait sur `MapGenerator`) et faisait échouer `PatchAll` | `PatchAllSafe` : chaque classe patchée dans un `try/catch`, ligne `[PATCH] N classes patchees, M en echec` | toujours vérifier cette ligne dans le log après un déploiement |
| Le fantôme n'apparaissait pas | `Animator.GetParameter` supprimé du build IL2CPP | `try/catch` autour de la capture, suppression de l'appel | méthodes IL2CPP supprimées : isoler, ne pas supposer |
| Nom du joueur invisible | `AddComponent<TextMesh>` lève une exception de type | `NameTags` en IMGUI | pas de génériques sur IL2CPP |
| `Unable to load DLL 'steam_api64'` | résolution des DLL natives | chargement par chemin complet + `SetDllImportResolver` | — |
| Hook Steam posé même en solo | installation au démarrage | installation **paresseuse** au premier usage de Steam | le solo ne doit rien changer |
| Deux instances : maps différentes + `KeyNotFoundException 'Common'` | graines non imposées, double chargement côté client | S4 : graines forcées, `GenTrace` ; empreinte de map | vérifier `MAP IDENTIQUE` à chaque tier |
| Les sessions écrasaient le dll les unes des autres | plusieurs déploiements concurrents | garde-fou dans `deploy.ps1` + règle « seul le coordinateur déploie » | un dll, un test à la fois |
| Dll périmé après fusion | on avait fusionné sans recompiler | recompiler et redéployer après chaque fusion | build de contrôle obligatoire |
| Conflits git (CRLF/LF, csproj, `DebugPatches.cs`) | deux sessions modifient les mêmes fichiers ; fins de ligne | garder les deux séries de références ; prendre la version de la session propriétaire | chaque dossier a un propriétaire |
| S3 : 237 `NullReferenceException` en solo sur `EnemyMovementRb.MyUpdate` | patch sur une méthode appelée à chaque image, installé en permanence | patchs **installés selon le rôle** (hôte/client) puis retirés | règle 9 |
| S3 : ennemis blancs chez le client | le flash de dégât n'était jamais effacé (méthode qui le fait bloquée côté client) | matériau restauré après 0,1 s | surveiller les effets que le jeu défait ailleurs |
| Ennemis seulement autour de l'hôte | le jeu place les spawns d'après `MyPlayer.Instance` | S3 répartit les spawns entre les joueurs, `EnnemisParJoueur` | la simulation côté hôte voit un seul joueur |
| `GUI.TextField` plante le panneau | méthodes de `TextEditor` supprimées | champ de saisie maison | — |
| S8b a demandé à l'utilisateur de déployer | oubli de la règle | rappel : « à déployer (Sx) », le coordinateur déploie | rappeler la règle dans chaque prompt |
| Map différente à tier 1 | un tirage qui dépend du tier n'est pas couvert par la graine | confié à S4 (`GenTrace`) ; correction à confirmer | tester plusieurs tiers et plusieurs maps |

**Comment gérer un nouvel échec** : (1) lire le log (`[PATCH]`, `[ENEMY]`, `[SESSION]`, `[Il2CppInterop]`) ; (2) déterminer le **propriétaire** du dossier concerné ; (3) lui envoyer un message court : constat observé, hypothèse, ce qu'il doit dumper/vérifier, critère de réussite, « à déployer » ; (4) ne rien corriger soi-même hors cas minime ; (5) consigner l'échec et la règle apprise dans le journal ET dans le tableau ci-dessus.

## 8. À venir et comment le gérer
1. **S6 (priorité)** : créer le worktree (`.\init-dev.ps1 -Sessions S6` ou `git worktree add ../ModDev_S6 -b s6`), coller le prompt de `COOP_PROMPTS.md`. Premier jalon : plus d'arrêt du temps en coop ; puis XP/or individuels (drops locaux sur l'événement de mort de S3) ; puis mort et spectateur. **S3 devra ensuite ne plus s'arrêter d'envoyer quand le temps tourne** (il ignore aujourd'hui l'envoi si `timeScale <= 0`).
2. **S5** en parallèle (dossier `World/`) : états des interactables synchronisés ; dépend de la map identique à tous les tiers (S4).
3. **S3 (suite)** : déployer le correctif « blanc » ; surveiller la couronne des élites et la barre de vie des boss ; tester 300+ ennemis.
4. **S4 (suite)** : confirmer `MAP IDENTIQUE` à tier 0, 1, 2 et sur une autre map.
5. **Test Steam** avec un deuxième compte ou un ami (la plus grosse inconnue réseau). Repli : mode Local par IP via un VPN (Tailscale, ZeroTier).
6. **Backlog** : touches configurables, bouton « rejoindre un ami », dépôt à passer en privé, projet à sortir du dossier du jeu, test de `install.ps1` sur une machine vierge, publication du zip (GitHub Releases), version 0.2.0 à fixer dans `Plugin.cs`, décision 2 ou 4 joueurs.
**Décisions déjà prises** : XP et or **individuels** ; **pas d'arrêt du temps** en coop ; butin d'un coffre au joueur qui l'ouvre ; quantité d'ennemis par défaut ×1,5 par joueur (à ajuster après test).

## 9. Reprendre le rôle de coordinateur dans une nouvelle conversation
Colle ceci dans la nouvelle session, à la racine du jeu :
> Tu es le coordinateur du projet « Multiplayer Mégabonk ». Lis `ModDev/docs/COORDINATION.md` (ton rôle et les règles), puis `COOP_OBJECTIVES.md` (§1 contrats, suivi) et la fin de `MULTIPLAYER_MOD.md` (dernières entrées du journal). Vérifie ensuite l'état avec `git status`, `git log --oneline -10` et `git worktree list` dans `ModDev`, et dis-moi où on en est.

Commandes d'état :
```powershell
cd <depot>; git status --short; git log --oneline -10; git worktree list
Get-Content "<jeu>\BepInEx\plugins\.deployed-by.txt"     # quel objectif est installé dans le jeu
Select-String "\[PATCH\]|\[ENEMY\] role|MAP (IDENTIQUE|DIFFERENTE)" "<jeu>\BepInEx\LogOutput*.log"
```

## 10. Checklists
**Avant de déployer** : jeu fermé ? build sans erreur ni avertissement ? dll déployé = dll compilé ? marqueur `.deployed-by.txt` cohérent ?
**Après chaque test** : ligne `[PATCH]` sans échec ? aucune erreur `[Il2CppInterop]` ? `MAP IDENTIQUE` ? sauvegarde intacte (date de `progression.json`) ? solo vérifié ?
**Avant de pousser** : build de `main` propre, journal à jour, accord explicite de l'utilisateur.
