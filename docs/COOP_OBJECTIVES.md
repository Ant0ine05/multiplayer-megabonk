# Megabonk Coop — Objectifs parallélisables

> Objectif : pouvoir lancer **plusieurs sessions Claude Code en même temps**, chacune sur un objectif isolé, sans se marcher dessus.
> Suivi global : `MULTIPLAYER_MOD.md` · Dump des signatures : `ModDev/dump/core.txt` · Code : `ModDev/MegabonkCoop/`

---

## 0. Règles communes (à donner à chaque session)

1. **Chaque objectif possède son dossier** dans `ModDev/MegabonkCoop/<Dossier>/` et ne modifie **que** celui-ci.
2. **Ne jamais éditer** les fichiers d'un autre objectif ni `Contracts/` (voir §1). Si un contrat doit changer : s'arrêter et le signaler à l'utilisateur.
3. **Plugin.cs ne se modifie pas.** Il appelle déjà `XxxModule.Init(harmony)` de chaque objectif (fait par S0). Les classes `[HarmonyPatch]` de tous les dossiers sont appliquées automatiquement (PatchAll). Namespace racine : `MultiplayerMegabonk`.
4. Build + déploiement : `powershell -File ModDev/deploy.ps1 -Name <objectif>` (compile vers `ModDev/out/<objectif>` puis copie le dll dans `BepInEx/plugins`). **Une seule instance du jeu teste à la fois**, donc une seule session déploie à la fois.
5. Logs : préfixer par le tag de l'objectif (`[NET]`, `[GHOST]`, `[ENEMY]`...) via `Plugin.Log`.
6. **Pas de dépendance directe entre objectifs** : on passe uniquement par les interfaces de `Contracts/`.
7. Le jeu est en IL2CPP : pas de `MyPlayer` instancié deux fois, pas de réflexion .NET classique sur les types du jeu. Utiliser `ModDev/dump/core.txt` pour les signatures. Dumper d'autres types : `dotnet ModDev/InteropDump/bin/Release/net8.0/InteropDump.dll BepInEx/interop <out.txt> <Type>...`
8. Fin de session : ajouter 3 à 5 lignes au journal de `MULTIPLAYER_MOD.md` (ce qui marche, ce qui reste, pièges découverts).
9. **Dépôt git dans `ModDev/`** (branche `main`, commit S0). Une session = un `git worktree` : `git -C ModDev worktree add ../ModDev_S2 -b s2`.
   **Règle stricte : seul l'utilisateur fait `git add`, `git commit` et `git push`.** Aucune session Claude ne commit ni ne push, jamais, même en fin de tâche. À la fin, la session liste les fichiers modifiés et propose un message de commit que l'utilisateur utilise lui-même.

---

## 1. S0 — Socle et contrats (✅ FAIT)

Rien d'autre ne démarre avant que S0 soit terminé : c'est lui qui rend le parallélisme possible.

**Livrables**
- Arborescence de dossiers vides + un `XxxModule.cs` par objectif avec `public static void Init(Harmony h) {}`.
- `Plugin.cs` qui appelle tous les modules.
- `Contracts/` : les interfaces et enums ci-dessous, figés.
- Script de build par objectif (sortie séparée) + script de déploiement `deploy.ps1 <objectif>`.

**Contrats (brouillon)**
```csharp
// (namespace MultiplayerMegabonk.Contracts) Contracts/INetTransport.cs — fourni par S1, consommé par tous
public interface INetTransport {
    bool IsHost { get; }
    bool IsConnected { get; }
    int LocalPlayerId { get; }                       // 0 = hôte
    IReadOnlyList<int> PlayerIds { get; }
    void Send(int toPlayer, byte channel, ReadOnlySpan<byte> data, bool reliable);
    void Broadcast(byte channel, ReadOnlySpan<byte> data, bool reliable);
    event Action<int, byte, ArraySegment<byte>> OnMessage;   // from, channel, data
    event Action<int> OnPlayerJoined;
    event Action<int> OnPlayerLeft;
}

// (namespace MultiplayerMegabonk.Contracts) Contracts/Channels.cs — un canal par domaine
public static class Channels {
    public const byte Session = 0;   // S4
    public const byte Players = 1;   // S2
    public const byte Enemies = 2;   // S3
    public const byte World   = 3;   // S5
    public const byte Events  = 4;   // S5/S6 (fiable)
}

// (namespace MultiplayerMegabonk.Contracts) Contracts/ICoopSession.cs — fourni par S4
public interface ICoopSession {
    bool Active { get; }
    bool IsHost { get; }
    int LocalPlayerId { get; }
    IReadOnlyList<int> PlayerIds { get; }
    int RunSeed { get; }
    INetTransport Net { get; }
    event Action OnRunStart;
    event Action OnRunEnd;
}
public static class Coop { public static ICoopSession Session; }   // null => mode solo, tout reste inactif
```
Principe clé : **si `Coop.Session == null` ou `!Active`, tous les patchs doivent être des no-op.** Le jeu doit rester 100 % solo sinon.

---

## 2. Objectifs parallèles (après S0)

Légende dépendances : *aucune* = démarrable tout de suite après S0.

### S1 — Transport réseau Steam + transport de dev
- **Dossier** : `Net/`
- **But** : implémenter `INetTransport` (a) via Steamworks (Steam Networking Messages / sockets, lobby Steam, invitations d'amis) et (b) via **UDP en loopback/LAN** pour tester sans Steam.
- **À vérifier d'abord** : où est Steamworks.NET (probablement compilé dans `Assembly-CSharp`), et si ses appels passent bien via l'interop IL2CPP.
- **Critères d'acceptation** : deux instances s'échangent un ping fiable et un message non fiable ; événements join/leave corrects ; aucune dépendance au code de gameplay.
- **Dépendances** : aucune. **Difficulté** : moyenne.

### S2 — Joueur distant (fantôme)
- **Dossier** : `Players/`
- **But** : afficher un 2e joueur sans toucher au singleton `MyPlayer` : instancier le modèle du personnage (`ECharacter`, `PlayerRenderer`), interpoler position/rotation/animation reçues, nom au-dessus de la tête. Envoyer l'état du joueur local (≈20 Hz) sur `Channels.Players`.
- **Pièges** : `MyPlayer.Instance` utilisé partout ; le fantôme ne doit être ni `MyPlayer` ni déclencher ses événements (`A_Collided`, pickups).
- **Critères** : deux joueurs se voient bouger de façon fluide à 100 ms de latence.
- **Dépendances** : contrats seulement (peut simuler le transport avec un faux). **Difficulté** : moyenne.

### S3 — Ennemis (hôte autoritaire)
- **Dossier** : `Enemies/`
- **But** : l'hôte simule tout ; les clients reçoivent des snapshots compressés (id, type, position, hp, flags) et interpolent. Désactiver l'IA/le spawn côté client (`EnemyManager.SpawnEnemy`, `Update`). Ciblage : l'ennemi choisit le joueur **le plus proche** (hôte ou fantôme). Mort d'ennemi : événement fiable.
- **Cible perf** : 300+ ennemis sans dépasser ~30 Ko/s par client.
- **Dépendances** : S2 pour les positions des fantômes (via contrat `IPlayerRegistry`, à ajouter par S0). **Difficulté** : élevée.

### S4 — Session, lobby et flux de run
- **Dossier** : `Session/`
- **But** : implémenter `ICoopSession`. Menu/commande pour créer ou rejoindre un lobby ; l'hôte choisit `RunConfig` et la seed et les envoie ; démarrage synchronisé de la run (`MapGenerationController.StartNewMap` / `GenerateMap(seed)`) ; passage d'étape (`TeleportPlayerNextStage`) ; fin de run (`A_GameOver`) ; déconnexions.
- **Critères** : deux clients arrivent sur la même map (mêmes obstacles, mêmes coffres) à partir d'une seed.
- **Dépendances** : S1 pour le vrai réseau (mais testable avec le transport UDP). **Difficulté** : moyenne.

### S5 — Monde : coffres, shrines, pickups, XP
- **Dossier** : `World/`
- **But** : les interactables sont déterministes grâce à la seed ; synchroniser **les changements d'état** (coffre ouvert, shrine chargé, pickup ramassé, XP gagné, argent). Décider du partage de l'XP et de l'or. Les tirages aléatoires (contenu d'un coffre, drops) sont faits par l'hôte et diffusés.
- **Dépendances** : S4 (seed). **Difficulté** : moyenne à élevée.

### S6 — Progression joueur : armes, items, level-up, mort
- **Dossier** : `Progression/`
- **But** : chaque joueur garde son inventaire ; synchroniser les armes/items visibles (pour que le fantôme tire), les dégâts infligés/subis, `OnLevelUp`, la mort et la réanimation (ou spectateur). Les projectiles du fantôme sont cosmétiques côté client ; les dégâts sont validés par l'hôte.
- **Dépendances** : S2, S3. **Difficulté** : élevée.

### S7 — Sécurité, saves et outils de debug
- **Dossier** : `Safety/` et `Debug/`
- **But** : (a) bloquer en mode coop l'envoi des scores au leaderboard, les sauvegardes de progression et les succès Steam, pour ne pas corrompre la sauvegarde solo ; (b) overlay de debug (ping, nb d'ennemis, joueurs, octets/s) ; (c) commandes de test (`/spawn`, `/seed`, `/tp`) ; (d) procédure pour lancer **deux instances** du jeu sur la même machine (Steam n'en autorise qu'une avec le même compte : tester `steam_appid.txt` + lancement direct).
- **Dépendances** : aucune. **Difficulté** : faible à moyenne.

---

## 3. Ordre et parallélisme

```
S0 (seul) ─┬─ S1 Transport ──────────────┐
           ├─ S7 Sécurité / Debug        │
           ├─ S2 Fantôme ──┬─ S3 Ennemis ┼─ intégration
           ├─ S4 Session ──┴─ S5 Monde   │
           └───────────────── S6 Progression
```

| Vague | Objectifs | Sessions en parallèle |
|---|---|---|
| 0 | S0 | 1 |
| 1 | S1, S2, S4, S7 | 4 |
| 2 | S3, S5 | 2 |
| 3 | S6 + intégration, tests à deux | 1 à 2 |

**Chemin critique** : S0 → S2 → S3 → S6. Si une seule personne teste, les vagues 1 et 2 se chevauchent sans problème.

---

## 4. Prompt type à donner à chaque session

```
Projet : mod coop pour Megabonk (Unity IL2CPP, BepInEx 6, Harmony).
Lis d'abord : COOP_OBJECTIVES.md (règles §0, contrats §1, ton objectif §2) et MULTIPLAYER_MOD.md.
Ton objectif : <Sx — nom>. Tu ne modifies que ModDev/MegabonkCoop/<Dossier>/.
Signatures du jeu : ModDev/dump/core.txt (outil InteropDump pour en dumper d'autres).
Quand c'est fini : critères d'acceptation vérifiés, puis résumé dans le journal de MULTIPLAYER_MOD.md.
Si un contrat doit changer, arrête-toi et dis-le moi.
Git : ne fais JAMAIS git add / commit / push (c est moi qui le fais). À la fin, liste les fichiers modifiés et propose un message de commit.
```

---

## 5. Suivi

| Objectif | Statut | Session / notes |
|---|---|---|
| S0 Socle et contrats | ✅ | commit `ec272ea`, build OK, `deploy.ps1` testé |
| S1 Transport | ✅ UDP validé à 2 instances ; Steam non testé | hook Steam à la demande, INetControl OK |
| S2 Joueur distant | ✅ validé en jeu (solo test + réseau réel) | nom en IMGUI |
| S3 Ennemis | ✅ fusionné dans main (72e4603) ; validé à 2 instances (14:31) | animation côté client et 300+ ennemis en vrai : à faire |
| S4 Session / run | ✅ prêt indépendant de l’hôte (LocalReady/CancelReady) codé, à tester en jeu | build « flow » déployé |
| S5 Monde | ⏳ | prompt écrit (vague 2), attend la fusion de S3 |
| S6 Progression | ⏳ | prompt écrit (vague 2) : XP/or individuels, pas d’arrêt du temps, mort |
| S7 Sécurité / Debug | ✅ validé en jeu | procédure 2 instances, test2.ps1 |
| S8 Salon (IMGUI) | ✅ fusionné, panneau PageUp (retour visuel à confirmer) | Lobby/ + membres INetControl dans Net/ |
| S8b Interface native | ✅ fusionné dans main (79235d3) | onglet natif + bouton Multijoueur, mode « Local » |

## 6. Points à valider avec l'utilisateur
- Le hello world a-t-il été testé en jeu (hooks qui se déclenchent) ? Pas encore confirmé.
- ~~git init~~ fait.
- 2 joueurs d'abord, extensible à 4 ? (le contrat est déjà multi-joueurs)
- ~~Coop partagée ou individuelle~~ : **XP et or individuels** (décidé le 2026-12-14). Pas d’arrêt du temps en coop.

## 7. Ajouts au socle (post-S0)
- **Contrat `INetControl`** (`Contracts/INetControl.cs`, `Coop.Net`) : `Host(mode)`, `Join(mode, target)`, `Leave()`, `State`, `Transport`. Fourni par **S1**, utilisé par **S4** pour héberger/rejoindre.
- **Relais à 3+ joueurs** : l'hôte relaie les messages du canal `Channels.Players` vers les autres clients (S1 : le transport relaie déjà ; S4 : ne pas le dupliquer).
- **Correction S0** : le hook `GenerateMap(int)` appartient à `MapGenerator`, pas à `MapGenerationController` (erreur de lecture du dump). `StartNewMap(RunConfig)` est dans `MapController`.
- **Chargement tolérant** : `Plugin.cs` applique les patchs classe par classe ; un patch cassé est loggué `[PATCH] echec ...` mais n'empêche plus le mod de se charger. Vérifier la ligne `[PATCH] N classes patchees, M en echec` dans le log.
- **Pour tout le monde : fusionner `main` dans ta branche** (`git merge main`) une fois que l'utilisateur y a commité ce correctif.
- **Garde-fou de déploiement** : `deploy.ps1` refuse d écraser le dll d un autre objectif déployé il y a moins de 15 min (`-Force` pour passer outre). Le marqueur est `BepInEx/plugins/.deployed-by.txt`.
- **Pas de second contrat de transport** : S4 utilise `Coop.Net` (`INetControl`, fourni par S1) pour héberger/rejoindre. Pas d `ITransportProvider`.
