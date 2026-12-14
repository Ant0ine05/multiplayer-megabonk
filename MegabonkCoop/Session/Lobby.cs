using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Game.Other;
using Assets.Scripts.Managers;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Etape "pret". L'hote clique sur lancer : son lancement est retenu et la config part aux clients.
    /// Chaque client choisit son personnage et clique sur lancer : retenu aussi, il signale "pret".
    /// Quand tout le monde a repondu (ou delai depasse), l'hote rejoue son lancement et les joueurs prets rejouent le leur.
    /// </summary>
    internal sealed partial class CoopSession
    {
        private const float LaunchFallback = 3f;

        private readonly HashSet<int> readySet = new();    // hote : clients prets ; client : liste recue de l'hote
        private readonly HashSet<int> declined = new();    // hote : clients qui ont annule
        private readonly HashSet<int> participants = new(); // joueurs dans la run courante

        private bool waiting;             // attente des joueurs en cours
        private float waitUntil;
        private float nextReminder;
        private int prepareEpoch;
        private RunSetup prepared;
        private bool localPlayerReady;    // client : j'ai clique sur lancer
        private MapSelectionUi startUi;   // menu a rejouer au depart
        private RunConfig hostPending;    // hote : config retenue
        private int pendingSeed;          // hote : seed annoncee dans Prepare
        private bool launchingRun;        // hote : le depart vient de l'attente
        private RunConfig launch;         // config attendue par le prochain StartNewMap
        private float launchUntil;

        // ---- etat expose (WaitingForReady, ReadyTimeLeft : contrat ICoopSession) ----

        public bool WaitingForReady => waiting;
        internal IReadOnlyList<int> ReadyPlayers => readySet.OrderBy(id => id).ToList();
        public float ReadyTimeLeft => waiting ? Mathf.Max(0f, waitUntil - Time.unscaledTime) : -1f;
        internal event Action OnLobbyChanged;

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

            if (!waiting) { Log("seul l'hote lance la run : attends son lancement"); return true; }
            if (localPlayerReady) { Log("deja pret, en attente du depart (F3 pour annuler)"); return true; }

            localPlayerReady = true;
            startUi = ui;
            SendReady(true);
            Log($"pret ({ReadyTimeLeft:F0} s avant depart sans toi si tu annules ou tardes)");
            return true;
        }

        /// <summary>F3 : le client annule pendant l'attente ; hors attente, run simulee avec le faux transport.</summary>
        public void CancelOrSimulate()
        {
            if (Net == null) return;
            if (!IsHost && waiting)
            {
                localPlayerReady = false;
                startUi = null;
                SendReady(false);
                Log("annule : l'hote ne t'attend plus (relance depuis le menu s'il attend encore)");
                return;
            }
            if (Net is not FakeTransport fake || fake.IsHost) { Log("F3 : annuler (client en attente) ou run simulee (faux transport)"); return; }
            fake.SimulateStartRun(RunSetups.Default(NewSeed()), SessionModule.ImmediateStart.Value);
        }

        // ---- hote ----

        private void BeginWait(RunConfig config, MapSelectionUi ui)
        {
            var setup = RunSetups.From(config);
            if (waiting && SameChoice(setup, prepared))
            {
                Log($"deja en attente : {readySet.Count}/{Net.PlayerIds.Count - 1} pret(s), {ReadyTimeLeft:F0} s restantes");
                return;
            }

            pendingSeed = setup.Seed = NewSeed();
            prepared = setup;
            hostPending = config;
            startUi = ui;
            readySet.Clear();
            declined.Clear();
            waiting = true;
            waitUntil = Time.unscaledTime + Mathf.Max(1, SessionModule.ReadyTimeout.Value);
            nextReminder = Time.unscaledTime + 10f;
            prepareEpoch = ++epoch;
            SendPrepare();
            Log($"attente des joueurs ({ReadyTimeLeft:F0} s max) : map={setup.Map} tier={setup.Tier} seed={setup.Seed}");
            OnLobbyChanged?.Invoke();
        }

        private static bool SameChoice(RunSetup a, RunSetup b)
            => a.Map == b.Map && a.Stage == b.Stage && a.Tier == b.Tier && a.Challenge == b.Challenge;

        private void SendPrepare()
            => Send(Msg.Prepare, w => { Protocol.WriteSetup(w, prepared); w.Write(ReadyTimeLeft); });

        private void SendReadyState()
            => Send(Msg.ReadyState, w => { Protocol.WriteIds(w, readySet.ToList()); w.Write(ReadyTimeLeft); });

        private void ReceiveReady(int from, bool isReady)
        {
            if (!waiting) return;
            if (isReady) { declined.Remove(from); readySet.Add(from); }
            else { readySet.Remove(from); declined.Add(from); }
            Log($"joueur {from} : {(isReady ? "pret" : "a annule")}");
            SendReadyState();
            OnLobbyChanged?.Invoke();
        }

        private void TickWait()
        {
            if (!MapController.IsMainMenu()) { ResetLobby(); return; }

            var others = Net.PlayerIds.Where(id => id != LocalPlayerId).ToList();
            bool everyoneAnswered = others.All(id => readySet.Contains(id) || declined.Contains(id));
            bool expired = Time.unscaledTime >= waitUntil;

            if (!everyoneAnswered && !expired)
            {
                if (Time.unscaledTime < nextReminder) return;
                nextReminder += 10f;
                Log($"en attente : {readySet.Count}/{others.Count} pret(s), {ReadyTimeLeft:F0} s restantes");
                return;
            }

            participants.Clear();
            participants.Add(LocalPlayerId);
            foreach (var id in others.Where(readySet.Contains)) participants.Add(id);
            if (participants.Count < others.Count + 1)
                Plugin.Log.LogWarning($"[SESSION] {(expired ? "delai depasse" : "annulation")} : depart avec {participants.Count - 1}/{others.Count} client(s)");
            else Log("tous les joueurs sont prets : depart");

            waiting = false;
            launchingRun = true;
            OnLobbyChanged?.Invoke();
            Launch(hostPending, startUi);
        }

        // ---- client ----

        private void ReceivePrepare(int messageEpoch, RunSetup setup, float timeLeft)
        {
            prepareEpoch = messageEpoch;
            prepared = setup;
            waiting = true;
            localPlayerReady = false;
            startUi = null;
            readySet.Clear();
            waitUntil = Time.unscaledTime + timeLeft;
            Log($"l'hote attend : map={setup.Map} tier={setup.Tier} seed={setup.Seed}. " +
                $"Choisis ton personnage puis lance une run depuis le menu ({timeLeft:F0} s)");
            OnLobbyChanged?.Invoke();
        }

        private void ReceiveReadyState(List<int> ids, float timeLeft)
        {
            readySet.Clear();
            foreach (var id in ids) readySet.Add(id);
            waitUntil = Time.unscaledTime + timeLeft;
            OnLobbyChanged?.Invoke();
        }

        private void SendReady(bool isReady)
            => Net.Broadcast(Contracts.Channels.Session, Protocol.Write(Msg.Ready, prepareEpoch, w => w.Write(isReady)), true);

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
            if (!waiting || !IsHost) return;
            SendPrepare(); // les clients deja prets ignorent le doublon
            SendReadyState();
        }

        private void LobbyPlayerLeft(int id)
        {
            profiles.Remove(id);
            readySet.Remove(id);
            declined.Remove(id);
            participants.Remove(id);
            if (waiting) OnLobbyChanged?.Invoke();
        }

        private void ResetLobby()
        {
            bool was = waiting;
            waiting = localPlayerReady = launchingRun = false;
            startUi = null;
            hostPending = launch = null;
            pendingSeed = 0;
            readySet.Clear();
            declined.Clear();
            if (was) OnLobbyChanged?.Invoke();
        }
    }
}
