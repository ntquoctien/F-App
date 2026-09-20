using System;

namespace Meowdoku.Generation
{
    public readonly struct BoardDimensions : IEquatable<BoardDimensions>
    {
        public int x { get; }
        public int y { get; }
        public BoardDimensions(int width, int height) { x = width; y = height; }
        public bool Equals(BoardDimensions other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is BoardDimensions other && Equals(other);
        public override int GetHashCode() => unchecked((x * 397) ^ y);
        public static bool operator ==(BoardDimensions a, BoardDimensions b) => a.Equals(b);
        public static bool operator !=(BoardDimensions a, BoardDimensions b) => !a.Equals(b);
        public override string ToString() => $"({x}, {y})";
    }
}
