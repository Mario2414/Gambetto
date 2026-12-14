using System;
using System.Collections.Generic;
using Gambetto.Scripts.GameCore.Room;
using UnityEngine;
using UnityEngine.SceneManagement;
using Behaviour = Gambetto.Scripts.GameCore.Room.Behaviour;

namespace Gambetto.Scripts.Community
{
    public enum CustomLevelMode
    {
        None,
        Test, // playing the level maker's draft
        Community // playing a level downloaded from the server
    }

    /// <summary>
    /// Carries a level made in the level maker (or downloaded) into the CustomLevel scene, and
    /// back. It's static, so it survives scene loads.
    /// </summary>
    public static class CustomLevelSession
    {
        public const string PlayScene = "CustomLevel";
        public const string EditorScene = "LevelEditor";
        public const string CommunityScene = "CommunityLevels";

        public static CustomLevelMode Mode { get; private set; }
        public static LevelData Level { get; private set; }

        /// <summary>Fingerprint of the last layout the player beat in test play.</summary>
        public static string BeatenFingerprint { get; private set; }

        public static bool IsActive => Mode != CustomLevelMode.None && Level != null;

        /// <summary>Raised when the player reaches the exit of a custom level.</summary>
        public static event Action Completed;

        public static bool WasBeaten(LevelData level) =>
            level != null && BeatenFingerprint == level.Fingerprint();

        public static void StartTest(LevelData draft)
        {
            Level = draft.Clone();
            Mode = CustomLevelMode.Test;
            LoadScene(PlayScene);
        }

        public static void StartCommunity(LevelData level)
        {
            Level = level.Clone();
            Mode = CustomLevelMode.Community;
            CommunityApi.Instance.CountPlay(level.code);
            LoadScene(PlayScene);
        }

        /// <summary>Leaves the custom level: back to the level maker or to the community list.</summary>
        public static void Leave()
        {
            var target = Mode == CustomLevelMode.Test ? EditorScene : CommunityScene;
            Mode = CustomLevelMode.None;
            LoadScene(target);
        }

        public static void NotifyCompleted()
        {
            if (!IsActive)
                return;
            if (Mode == CustomLevelMode.Test)
                BeatenFingerprint = Level.Fingerprint();
            else
                CommunityApi.Instance.CountWin(Level.code);
            Completed?.Invoke();
        }

        public static RoomLayout BuildRoomLayout()
        {
            var title = string.IsNullOrWhiteSpace(Level.name) ? "Custom level" : Level.name;
            return RoomLayout.FromCsv(title, Level.ToCsv(), DefaultBehaviours());
        }

        /// <summary>Behaviours the level maker's enemy ids refer to (see LevelData.Hunter/Sleeper).</summary>
        public static List<Behaviour> DefaultBehaviours()
        {
            return new List<Behaviour>
            {
                Behaviour.Create(LevelData.Hunter, aggressive: true, activationDistanceCells: 0),
                Behaviour.Create(
                    LevelData.Sleeper,
                    aggressive: false,
                    activationDistanceCells: LevelData.SleeperWakeDistance
                )
            };
        }

        /// <summary>Loads a scene with the game's cross-fade when the GameManager is around.</summary>
        public static void LoadScene(string scene)
        {
            if (GameManager.Instance != null && GameManager.Instance.sceneTransition != null)
                GameManager.Instance.sceneTransition.CrossFade(scene);
            else
                SceneManager.LoadScene(scene);
        }
    }
}
