using Assets.Scripts._Data.MapsAndStages;
using Assets.Scripts.Game.Other;

namespace MultiplayerMegabonk.Session
{
    /// <summary>Conversion RunConfig &lt;-&gt; RunSetup.</summary>
    internal static class RunSetups
    {
        public static RunSetup From(RunConfig config)
        {
            var setup = new RunSetup
            {
                Map = (int)config.mapData.eMap,
                Tier = config.mapTierIndex,
                Music = config.musicTrackIndex,
                Challenge = config.challenge != null ? config.challenge.internalName : ""
            };
            var stages = config.mapData.stages;
            for (int i = 0; i < stages.Length; i++)
                if (stages[i] == config.stageData) setup.Stage = i;
            return setup;
        }

        public static RunSetup Default(int seed)
            => new RunSetup { Seed = seed, Map = (int)DataManager.Instance.maps[0].eMap, Challenge = "" };

        public static RunConfig ToConfig(RunSetup setup)
        {
            var map = DataManager.Instance?.GetMap((EMap)setup.Map);
            if (map == null || setup.Stage < 0 || setup.Stage >= map.stages.Length)
            {
                Plugin.Log.LogError($"[SESSION] map {setup.Map} / stage {setup.Stage} inconnus : versions du jeu differentes ?");
                return null;
            }

            var config = new RunConfig
            {
                mapData = map,
                stageData = map.stages[setup.Stage],
                mapTierIndex = setup.Tier,
                musicTrackIndex = setup.Music
            };

            if (!string.IsNullOrEmpty(setup.Challenge))
            {
                var achievement = DataManager.Instance.GetAchievement(setup.Challenge);
                config.challenge = achievement?.TryCast<ChallengeData>();
                if (config.challenge == null)
                    Plugin.Log.LogWarning($"[SESSION] defi '{setup.Challenge}' introuvable, run sans defi");
            }
            return config;
        }
    }
}
