using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Game.Other;
using Assets.Scripts.Managers;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Etape "pret". Chacun se declare pret quand il veut : le client en validant son personnage, l'hote en
    /// validant la map (son lancement est retenu). La run part quand tout le monde est pret, ou, apres le pret
    /// de l'hote, au bout du delai avec les seuls joueurs prets. L'hote fait foi et rediffuse l'etat.
    /// </summary>
    internal sealed partial class CoopSession
    {
        private const float LaunchFallback = 3f;

        private readonly HashSet<int> readySet = new();    // hote : clients prets ; client : liste recue de l'hote
        private readonly HashSet<int> participants = new(); // joueurs dans la run courante

        private bool waiting;             // l'hote est pret, depart en attente
        private float waitUntil;
        private float nextReminder;
        private RunSetup prepared;        // hote : choix retenu
        private bool localPlayerReady;    // client : je suis pret
        private MapSelectionUi startUi;   // hote : menu a rejouer au depart
        private RunConfig hostPending;    // hote : config retenue
        private int pendingSeed;          // hote : seed annoncee aux clients
        private bool launchingRun;        // hote : le depart vient de l'attente
        private RunConfig launch;         // config attendue par le prochain StartNewMap
        private float launchUntil;

        // ---- etat expose (contrat ICoopSession) ----

        public bool LocalReady => Net != null && (IsHost ? waiting : localPlayerReady);
        public bool WaitingForReady => waiting;
        internal IReadOnlyList<int> ReadyPlayers => readySet.OrderBy(id => id).ToList();
        public float ReadyTimeLeft => waiting ? Mathf.Max(0f, waitUntil - Time.unscaledTime) : -1f;
        internal event Action OnLobbyChanged;

        public void CancelReady()
        {
            try
            {
                if (!LocalReady) return;
                if (IsHost)
                {
                    CancelWait();
                    Log("annule : plus de depart en attente");
                    return;
                }
                localPlayerReady = false;
                SendReady(false);
                Log("annule : tu n'es plus pret");
                NotifyLobby();
            }
            catch (Exception e) { Plugin.Log.LogError($"[SESSION] annulation impossible : {e}"); }
        }

        /// <summary>F3 : annule mon pret ; sinon, avec le faux transport client, fait valider l'hote simule.</summary>
        public void CancelOrSimulate()
        {
            if (Net == null) return;
            if (LocalReady) { CancelReady(); return; }
            if (Net is FakeTransport fake && !fake.IsHost) { fake.HostConfirms(SessionModule.ImmediateStart.Value); return; }
            Log("F3 : rien a annuler");
        }

        // ---- clics du menu ----

        internal bool HasPendingLaunch => launch != null;

        /// <summary>Consomme la config du depart en cours (null si ce n'en est pas un).</summary>
        internal RunConfig ConsumeLaunch()
        {
            var config = launch;
            launch = null;
            return config;
        }

        /// <summary>Retient un lancement demande depuis le menu. Vrai si le jeu ne doit pas demarrer maintenant.</summary>
        internal bool HoldStart(RunConfig config, MapSelectionUi ui)
        {
            if (Applying || Loading) return false;

            if (IsHost)
            {
                if (SessionModule.ImmediateStart.Value || Net.PlayerIds.Count < 2) return false;
                BeginWait(config, ui);
                return true;
            }

            MarkReady();
            return true;
        }

        /// <summary>"Confirmer" sur l'ecran de personnage. Vrai si le client ne doit pas passer au choix de la map.</summary>
        internal bool HoldCharacterConfirm()
        {
            if (Net == null || IsHost || Applying || Loading || !MapController.IsMainMenu()) return false;
            MarkReady();
            return true;
        }

        private void MarkReady()
        {
            nextCharacterPoll = 0f; // le personnage valide part avec le prochain Tick
            if (localPlayerReady) { Log("deja pret (F3 pour annuler)"); return; }

            localPlayerReady = true;
            SendReady(true);
            Log(waiting ? "pret : en attente du depart" : "pret : en attente que l'hote choisisse la partie");
            NotifyLobby();
        }

        // ---- hote ----

        private void BeginWait(RunConfig config, MapSelectionUi ui)
        {
            var setup = RunSetups.From(config);
            startUi = ui;
            if (waiting && SameChoice(setup, prepared))
            {
                Log($"deja pret : {readySet.Count}/{Net.PlayerIds.Count - 1} client(s) pret(s), {ReadyTimeLeft:F0} s restantes");
                return;
            }

            pendingSeed = setup.Seed = NewSeed();
            prepared = setup;
            hostPending = config;
            waiting = true;
            waitUntil = Time.unscaledTime + Mathf.Max(1, SessionModule.ReadyTimeout.Value);
            nextReminder = Time.unscaledTime + 10f;
            SendReadyState();
            Log($"pret, attente des joueurs ({ReadyTimeLeft:F0} s max) : map={setup.Map} tier={setup.Tier} seed={setup.Seed}");
            NotifyLobby();
        }

        private static bool SameChoice(RunSetup a, RunSetup b)
            => a.Map == b.Map && a.Stage == b.Stage && a.Tier == b.Tier && a.Challenge == b.Challenge;

        /// <summary>L'hote n'est plus pret ; les clients prets le restent.</summary>
        private void CancelWait()
        {
            EndWait();
            startUi = null;
            SendReadyState();
            NotifyLobby();
        }

        private void SendReadyState()
            => Send(Msg.ReadyState, w =>
            {
                w.Write(waiting);
                Protocol.WriteIds(w, readySet.ToList());
                w.Write(ReadyTimeLeft);
                if (waiting) Protocol.WriteSetup(w, prepared);
            });

        private void ReceiveReady(int from, bool isReady)
        {
            if (!(isReady ? readySet.Add(from) : readySet.Remove(from))) return;
            Log($"joueur {from} : {(isReady ? "pret" : "n'est plus pret")}");
            SendReadyState();
            NotifyLobby();
        }

        private void TickWait()
        {
            if (!MapController.IsMainMenu()) { CancelWait(); return; }

            var others = Net.PlayerIds.Where(id => id != LocalPlayerId).ToList();
            bool everyoneReady = others.All(readySet.Contains);

            if (!everyoneReady && Time.unscaledTime < waitUntil)
            {
                if (Time.unscaledTime < nextReminder) return;
                nextReminder += 10f;
                Log($"en attente : {others.Count(readySet.Contains)}/{others.Count} pret(s), {ReadyTimeLeft:F0} s restantes");
                return;
            }

            participants.Clear();
            participants.Add(LocalPlayerId);
            foreach (var id in others.Where(readySet.Contains)) participants.Add(id);
            if (!everyoneReady)
                Plugin.Log.LogWarning($"[SESSION] delai depasse : depart avec {participants.Count - 1}/{others.Count} client(s)");
            else Log("tous les joueurs sont prets : depart");

            waiting = false;
            launchingRun = true;
            NotifyLobby();
            Launch(hostPending, startUi);
        }

        /// <summary>Une run part : l'hote n'est plus en attente et les participants ne sont plus "prets".</summary>
        private void ConsumeReady()
        {
            EndWait();
            readySet.ExceptWith(participants);
            SendReadyState();
            NotifyLobby();
        }

        // ---- client ----

        private void ReceiveReadyState(bool hostReady, List<int> ids, float timeLeft, RunSetup setup)
        {
            if (hostReady && !waiting)
                Log($"l'hote est pret : map={setup.Map} tier={setup.Tier} seed={setup.Seed} ({timeLeft:F0} s)");
            else if (!hostReady && waiting) Log("l'hote n'est plus pret");

            waiting = hostReady;
            if (hostReady) waitUntil = Time.unscaledTime + timeLeft;
            readySet.Clear();
            foreach (var id in ids) readySet.Add(id);
            // message croise ou perdu : on redit a l'hote ou on en est
            if (readySet.Contains(LocalPlayerId) != localPlayerReady) SendReady(localPlayerReady);
            NotifyLobby();
        }

        private void SendReady(bool isReady) => Send(Msg.Ready, w => w.Write(isReady));

        // ---- commun ----

        /// <summary>Rejoue le bouton du menu (toutes les initialisations du jeu), avec repli sur StartNewMap.</summary>
        private void Launch(RunConfig config, MapSelectionUi ui)
        {
            launch = config;
            launchUntil = Time.unscaledTime + LaunchFallback;
            startUi = null;
            Apply(() => { if (ui != null) ui.StartMap(); else MapController.StartNewMap(config); });
        }

        private void TickLobby()
        {
            if (launch != null && Time.unscaledTime > launchUntil)
            {
                Plugin.Log.LogWarning("[SESSION] le menu n'a pas lance la run, lancement direct");
                var config = launch;
                Apply(() => MapController.StartNewMap(config));
                launch = null;
            }
            if (waiting && IsHost) TickWait();
        }

        private void LobbyPlayerJoined(int id)
        {
            SendProfile(id);
            if (IsHost) SendReadyState();
        }

        private void LobbyPlayerLeft(int id)
        {
            profiles.Remove(id);
            participants.Remove(id);
            bool wasReady = readySet.Remove(id);
            if (IsHost && wasReady) SendReadyState();
            NotifyLobby();
        }

        private void EndWait()
        {
            waiting = launchingRun = false;
            hostPending = null;
            pendingSeed = 0;
        }

        private void ResetLobby()
        {
            EndWait();
            localPlayerReady = false;
            startUi = null;
            launch = null;
            readySet.Clear();
            NotifyLobby();
        }

        private void NotifyLobby()
        {
            try { OnLobbyChanged?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogError($"[SESSION] abonne en erreur : {e}"); }
        }
    }
}
