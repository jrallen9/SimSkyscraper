using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation.Controllers
{
    /// <summary>The Boot scene's only component: loads the World scene. A main menu goes here later.</summary>
    public sealed class BootLoader : MonoBehaviour
    {
        public string SceneName = "World"; // text: not shown

        private void Start()
        {
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
        }
    }
}
