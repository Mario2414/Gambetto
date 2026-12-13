using System.Collections.Generic;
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
            var gm = gridManager.GetComponent<GridManager>();
            gm.CreateGrid(rooms, null);
        }
    }
}
