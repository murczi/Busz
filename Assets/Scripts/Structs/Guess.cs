using System;

namespace Structs
{
    public struct Guess : IEquatable<Guess>
    {
        public string Rank;
        public ulong PlayerId;

        public bool Equals(Guess other)
        {
            return Rank == other.Rank && PlayerId == other.PlayerId;
        }

        public override bool Equals(object obj)
        {
            return obj is Guess other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Rank, PlayerId);
        }
    }
}
