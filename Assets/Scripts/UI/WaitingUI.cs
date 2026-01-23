using UnityEngine;

namespace UI
{
    public class WaitingUI : MonoBehaviour
    {
        [SerializeField] private GameObject waitingUi = null!;

        public void Enable()
        {
            waitingUi.SetActive(true);
        }

        public void Disable()
        {
            waitingUi.SetActive(false);
        }
    }
}