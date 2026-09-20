using System;

public enum DifficultyRank
{
    R1 = 1,
    R2 = 2,
    R3 = 3,
    R4 = 4,
    R5 = 5
}

[Serializable]
public struct CellPosition
{
    public int Row;
    public int Col;

    public CellPosition(int row, int col)
    {
        Row = row;
        Col = col;
    }
}

