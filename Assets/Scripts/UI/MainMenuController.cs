#nullable enable
using Enums;
using Network;
using Structs;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private TMP_InputField nameInput = null!;
        [SerializeField] private TMP_InputField lobbyIpInput = null!;


        public void Host()
        {
            SessionType.StartMode = ConnectionMode.Host;
            Go();
        }

        public void Join()
        {
            SessionType.StartMode = ConnectionMode.Client;
            Go();
        }

        private void Go()
        {
            SessionType.PlayerName = nameInput.text;

            SessionType.HostIp = lobbyIpInput.text;

            SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex + 1);
        }
    }
}