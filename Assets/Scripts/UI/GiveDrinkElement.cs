using Registries;
using TMPro;
using UnityEngine;

namespace UI
{
    public class GiveDrinkElement : MonoBehaviour
    {
        private DrinksUI _drinksUI = null!;
        public TextMeshProUGUI nameText = null!;
        public ulong clientId;

        private void OnEnable()
        {
            _drinksUI = FindAnyObjectByType<DrinksUI>();
            nameText.text = NameRegistry.Get(clientId);
        }

        public void GotDrink()
        {
            _drinksUI.GiveDrink(clientId);
        }
    }
}