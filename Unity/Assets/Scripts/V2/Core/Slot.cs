namespace Crossnumbers.V2.Core
{
    public readonly struct Slot
    {
        public Slot(int row, int col, int length, bool isHorizontal)
        {
            Row = row;
            Col = col;
            Length = length;
            IsHorizontal = isHorizontal;
        }

        public int Row { get; }
        public int Col { get; }
        public int Length { get; }
        public bool IsHorizontal { get; }

        public string Key => $"{Row}:{Col}:{Length}:{(IsHorizontal ? 'H' : 'V')}";
    }
}
