using Registries;
using TMPro;
using UnityEngine;

namespace UI
{
    public class GiveDrinkElement : MonoBehaviour
    {
        private GiveDrinksUI _giveDrinksUI = null!;
        public TextMeshProUGUI nameText = null!;
        public ulong clientId;

        private void OnEnable()
        {
            _giveDrinksUI = FindAnyObjectByType<GiveDrinksUI>();
        }

        public void GotDrink()
        {
            _giveDrinksUI.GiveDrink(clientId);
        }
    }
}