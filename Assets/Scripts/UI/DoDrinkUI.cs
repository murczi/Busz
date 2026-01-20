using System.Collections.Generic;
using Network;
using TMPro;
using UnityEngine;

namespace UI
{
    public class DoDrinkUI : MonoBehaviour
    {
        [SerializeField] private GameObject uiContainer = null!;
        [SerializeField] private TextMeshProUGUI drinksToGiveText = null!;

        private GameState _gs = null!;

        public void Awake()
        {
            _gs = FindAnyObjectByType<GameState>();
        }

        public void Enable(Dictionary<ulong,int> givenDrinks)
        {
            if (!givenDrinks.TryGetValue(_gs.OwnerClientId, out var drinkAmount))
            {
                SubmitDoDrinksDone();
                return;
            }
            drinksToGiveText.text = $"You got {drinkAmount.ToString()} drinks to do.";
            uiContainer.SetActive(true);
        }

        public void Disable()
        {
            uiContainer.SetActive(false);
        }

        public void SubmitDoDrinksDone()
        {
            drinksToGiveText.text = $"You got 0 drinks to do.";
            _gs.SubmitDoDrinksDoneServerRpc();
        }
    }
}