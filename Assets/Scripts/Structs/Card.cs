using System;
using UnityEngine;

namespace Structs
{
    public struct Card : IEquatable<Card>
    {
        public string Name;
        public int Value;

        public bool Equals(Card other)
        {
            return Name == other.Name && Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return obj is Card other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Name, Value);
        }
    }
}