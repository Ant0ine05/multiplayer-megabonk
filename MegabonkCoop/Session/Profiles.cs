using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using MultiplayerMegabonk.Contracts;
using UnityEngine;

namespace MultiplayerMegabonk.Session
{
    /// <summary>
    /// Joueurs du salon. Chacun diffuse son profil (nom, personnage) a la connexion et quand son personnage
    /// change ; on repond a un profil inconnu, pour couvrir le cas ou l'autre s'est branche apres nous.
    /// </summary>
    internal sealed partial class CoopSession
    {
        private const float CharacterPollDelay = 0.5f;
        private const int MaxNameLength = 32;

        private readonly Dictionary<int, (string name, int character)> profiles = new();
        private string myName;
        private int myCharacter = -1;
        private float nextCharacterPoll;

        public IReadOnlyList<LobbyPlayer> Players
        {
            get
            {
                if (Net == null) return Array.Empty<LobbyPlayer>();
                return Net.PlayerIds.OrderBy(id => id).Select(Describe).ToList();
            }
        }

        private LobbyPlayer Describe(int id)
        {
            bool local = id == LocalPlayerId;
            bool known = profiles.TryGetValue(id, out var profile);
            return new LobbyPlayer
            {
                PlayerId = id,
                Name = local ? myName : known ? profile.name : DefaultName(id),
                Character = local ? myCharacter : known ? profile.character : -1,
                // hote : pret des qu'il a valide la map ; client : des qu'il a valide son personnage
                Ready = id == 0 ? waiting : local ? localPlayerReady : readySet.Contains(id)
            };
        }

        private void StartProfiles()
        {
            profiles.Clear();
            myName = SteamName() ?? DefaultName(LocalPlayerId);
            myCharacter = ReadCharacter();
            SendProfile();
        }

        private void TickProfiles()
        {
            if (Time.unscaledTime < nextCharacterPoll) return;
            nextCharacterPoll = Time.unscaledTime + CharacterPollDelay;

            int character = ReadCharacter();
            if (character == myCharacter) return;
            myCharacter = character;
            SendProfile();
            NotifyLobby();
        }

        /// <summary>A tous, ou a un seul joueur si 'to' est donne.</summary>
        private void SendProfile(int? to = null)
        {
            var data = Protocol.Write(Msg.Profile, epoch, w => { w.Write(myName); w.Write(myCharacter); });
            if (to.HasValue) Net.Send(to.Value, Channels.Session, data, true);
            else Net.Broadcast(Channels.Session, data, true);
        }

        private void ReceiveProfile(int from, string name, int character)
        {
            bool isNew = !profiles.ContainsKey(from);
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);
            profiles[from] = (name, character);
            if (isNew)
            {
                SendProfile(from);
                // l'autre s'est peut-etre branche apres OnPlayerJoined : on lui redonne l'etat "pret"
                if (IsHost) SendReadyState();
            }
            NotifyLobby();
        }

        private static string DefaultName(int id) => $"Joueur {id + 1}";

        /// <summary>Personnage retenu dans le menu (celui avec lequel la run demarrera), -1 si illisible.</summary>
        private static int ReadCharacter()
        {
            try
            {
                var preferences = SaveManager.Instance?.config?.preferences;
                return preferences == null ? -1 : (int)preferences.selectedCharacter;
            }
            catch (Exception) { return -1; }
        }

        [DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SteamAPI_SteamFriends_v017();

        [DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SteamAPI_ISteamFriends_GetPersonaName(IntPtr self);

        /// <summary>null si Steam n'est pas disponible.</summary>
        private static string SteamName()
        {
            try
            {
                var friends = SteamAPI_SteamFriends_v017();
                if (friends == IntPtr.Zero) return null;
                string name = Marshal.PtrToStringUTF8(SteamAPI_ISteamFriends_GetPersonaName(friends));
                if (string.IsNullOrWhiteSpace(name)) return null;
                return name.Length > MaxNameLength ? name.Substring(0, MaxNameLength) : name;
            }
            catch (Exception e)
            {
                Log($"nom Steam illisible : {e.Message}");
                return null;
            }
        }
    }
}
