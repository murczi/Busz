using System.Collections.Generic;
using System.Linq;

namespace Registries
{
    public static class NameRegistry
    {
        private static readonly Dictionary<ulong, string> Names = new();

        public static void Set(ulong id, string name) => Names[id] = string.IsNullOrWhiteSpace(name) ? $"P{id}" : name.Trim();
        public static string Get(ulong id) => Names.TryGetValue(id, out var n) ? n : $"P{id}";
        public static List<ulong> GetAll() => Names.Select(x => x.Key).ToList();
        public static void Remove(ulong id) => Names.Remove(id);
    }
}