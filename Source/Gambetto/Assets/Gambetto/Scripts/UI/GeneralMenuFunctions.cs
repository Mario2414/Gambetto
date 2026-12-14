using Gambetto.Scripts.Community;
using Gambetto.Scripts.GameCore.Grid;
using Gambetto.Scripts.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gambetto.Scripts.UI
{
    public class GeneralMenuFunctions : MonoBehaviour
    {
        private GridManager gridManager;

        private void Awake()
        {
            gridManager = FindAnyObjectByType<GridManager>();
        }

        /// <summary>
        /// Restart the level and sets a given menu to inactive,
        /// </summary>
        /// <param name="menuToClose">Menu to set inactive.</param>
        public void RestartAndCloseMenu(GameObject menuToClose = null)
        {
            if (menuToClose != null)
                menuToClose.SetActive(false);
            TimeManager.ResumeTime();
            PauseButton.mouseOverItemDropLocation = false;
            gridManager.RestartLevel();
            AudioManager.Instance.FadeUpVoicing();
        }

        public void BackToLevels(GameObject menuToClose = null)
        {
            if (menuToClose != null)
                menuToClose.SetActive(false);
            if (CustomLevelSession.IsActive)
            {
                // a custom level goes back to where it came from: the level maker or the community list
                TimeManager.ResumeTime();
                AudioManager.Instance.FadeUpVoicing();
                CustomLevelSession.Leave();
                return;
            }
            GameManager.Instance.sceneTransition.CrossFade("Level selection");
            TimeManager.ResumeTime();
            AudioManager.Instance.FadeUpVoicing();
        }

        public void ResumeGame(GameObject menuToClose = null)
        {
            if (menuToClose != null)
                menuToClose.SetActive(false);
            TimeManager.ResumeTime();
        }

        public void LoadNextLevel()
        {
            if (CustomLevelSession.IsActive)
            {
                BackToLevels();
                return;
            }
            var nextLevel = GameManager.Instance.GetNextLevel(SceneManager.GetActiveScene().name);
            if (nextLevel == SceneManager.GetActiveScene().name)
            {
                BackToLevels();
                return;
            }
            GameManager.Instance.sceneTransition.CrossFade(nextLevel);

            TimeManager.ResumeTime();
        }
    }
}
