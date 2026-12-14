using UnityEngine;

namespace Gambetto.Scripts.UI
{
    public class MainMenu : MonoBehaviour
    {
        public void PlayGame()
        {
            GameManager.Instance.sceneTransition.CrossFade(1);
        }
        
        public void OpenCredits()
        {
            GameManager.Instance.sceneTransition.CrossFade("CreditsScene");
        }

        public void OpenLevelEditor()
        {
            GameManager.Instance.sceneTransition.CrossFade(Community.CustomLevelSession.EditorScene);
        }

        public void OpenCommunityLevels()
        {
            GameManager.Instance.sceneTransition.CrossFade(Community.CustomLevelSession.CommunityScene);
        }

        public void QuitGame()
        {
            Application.Quit();
        }
    }
}
