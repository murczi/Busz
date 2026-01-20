using System.Collections.Generic;
using System.Linq;
using Structs;

namespace Registries
{
    public static class HandRegistry
    {
        private static readonly Dictionary<ulong, List<Card>> Hands = new();

        public static void Set(ulong id, List<Card> hand) => Hands[id] = hand.Any() ? hand : new();
        public static List<Card> Get(ulong id) => Hands.TryGetValue(id, out var n) ? n : new();
        public static void Remove(ulong id) => Hands.Remove(id);
    }
}