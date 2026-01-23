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

        private int _gottenDrinks;
        private GameState _gs = null!;

        public void Awake()
        {
            _gs = FindAnyObjectByType<GameState>();
        }

        public void AddDrink(int drinkAmount) => _gottenDrinks += drinkAmount;

        public void Enable()
        {
            if (_gottenDrinks == 0)
            {
                SubmitDoDrinksDone();
                return;
            }

            drinksToGiveText.text = $"You got {_gottenDrinks.ToString()} drinks to do.";
            uiContainer.SetActive(true);
        }

        public void Disable()
        {
            _gottenDrinks = 0;
            uiContainer.SetActive(false);
        }

        public void SubmitDoDrinksDone()
        {
            _gs.SubmitDoDrinksDoneRpc();
            _gottenDrinks = 0;
        }
    }
}