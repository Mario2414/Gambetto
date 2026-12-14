using System.Collections.Generic;
using Gambetto.Scripts.Community;
using Gambetto.Scripts.GameCore.Grid;
using Gambetto.Scripts.GameCore.Room;
using UnityEngine;

namespace Gambetto.Scripts
{
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance;

        public List<RoomLayout> rooms;
        
        private GameObject colorScheme;

        [SerializeField]
        private GameObject gridManager;

        // One LevelManager per level: it lives inside the level's CoreComponents and goes away with it.
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
        

        // Start is called before the first frame update
        void Start()
        {
            // the CustomLevel scene has no rooms of its own: it plays the level the level maker
            // or the community list handed over
            if (rooms == null || rooms.Count == 0)
            {
                if (!CustomLevelSession.IsActive)
                {
                    Debug.LogError("LevelManager: this level has no rooms and no custom level to play");
                    return;
                }
                rooms = new List<RoomLayout> { CustomLevelSession.BuildRoomLayout() };
            }

            var gm = gridManager.GetComponent<GridManager>();
            gm.CreateGrid(rooms, null);
        }
    }
}
