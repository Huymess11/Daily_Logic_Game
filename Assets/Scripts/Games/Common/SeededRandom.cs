namespace DailyLogic.Games
{
    /// <summary>
    /// Bộ sinh số ngẫu nhiên xorshift: cùng seed cho cùng dãy số trên mọi nền tảng,
    /// nên đề hằng ngày giống nhau với mọi người chơi. Không dùng System.Random vì không đảm bảo điều đó.
    /// </summary>
    public sealed class SeededRandom
    {
        private uint _state;

        public SeededRandom(int seed) => _state = (uint)seed * 2654435761u ^ 0x9E3779B9u | 1u;

        public int Next(int max)
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (int)(_state % (uint)max);
        }

        public int[] Shuffled(int count)
        {
            var items = new int[count];
            for (var i = 0; i < count; i++) items[i] = i;
            for (var i = count - 1; i > 0; i--)
            {
                var j = Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
            return items;
        }
    }
}
