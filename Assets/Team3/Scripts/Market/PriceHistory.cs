using System;
using System.Collections.Generic;

namespace Team3.Market
{
    /// <summary>
    /// 固定長のリングバッファ。古い値から順に取り出せる。
    /// </summary>
    public sealed class PriceHistory
    {
        private readonly float[] _buffer;
        private int _start;
        private int _count;

        public PriceHistory(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new float[capacity];
        }

        public int Capacity => _buffer.Length;
        public int Count => _count;

        /// <summary>index 0 が最も古い値。</summary>
        public float this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                return _buffer[(_start + index) % _buffer.Length];
            }
        }

        public float Last => _count == 0 ? 0f : this[_count - 1];

        public void Add(float value)
        {
            if (_count < _buffer.Length)
            {
                _buffer[(_start + _count) % _buffer.Length] = value;
                _count++;
            }
            else
            {
                _buffer[_start] = value;
                _start = (_start + 1) % _buffer.Length;
            }
        }

        public void Clear()
        {
            _start = 0;
            _count = 0;
        }

        public float[] ToArray()
        {
            var result = new float[_count];
            for (int i = 0; i < _count; i++) result[i] = this[i];
            return result;
        }

        public void CopyTo(List<float> target)
        {
            target.Clear();
            for (int i = 0; i < _count; i++) target.Add(this[i]);
        }
    }
}
