using System;
using System.Collections.Generic;
using Arena.Gameplay;
using UnityEngine;

namespace Arena.Presentation
{
    public sealed class VfxRingPool<T>
    {
        public const string ErrorPoolExhausted = "ERR_POOL_EXHAUSTED";

        private readonly List<T> _items;
        private readonly int _capacity;
        private int _nextOverwriteIndex;

        public int Capacity => _capacity;
        public int Count => _items.Count;

        public VfxRingPool(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Pool capacity must be > 0.");
            }

            _capacity = capacity;
            _items = new List<T>(capacity);
        }

        public bool Acquire(T item, out T recycledOldest, out string errorCode)
        {
            if (_items.Count < _capacity)
            {
                _items.Add(item);
                recycledOldest = default;
                errorCode = string.Empty;
                return true;
            }

            recycledOldest = _items[_nextOverwriteIndex];
            _items[_nextOverwriteIndex] = item;
            _nextOverwriteIndex = (_nextOverwriteIndex + 1) % _capacity;
            errorCode = ErrorPoolExhausted;
            return true;
        }

        public void Clear()
        {
            _items.Clear();
            _nextOverwriteIndex = 0;
        }
    }

    public static class ElementVfxPalette
    {
        public static Color GetColor(ElementType element)
        {
            return element switch
            {
                ElementType.Fire => new Color(1.0f, 0.36f, 0.14f, 1f),
                ElementType.Ice => new Color(0.45f, 0.86f, 1.0f, 1f),
                ElementType.Lightning => new Color(1.0f, 0.92f, 0.25f, 1f),
                ElementType.Wind => new Color(0.56f, 0.96f, 0.72f, 1f),
                ElementType.Poison => new Color(0.42f, 0.84f, 0.22f, 1f),
                ElementType.Earth => new Color(0.76f, 0.56f, 0.30f, 1f),
                ElementType.Light => new Color(1.0f, 0.96f, 0.76f, 1f),
                ElementType.Dark => new Color(0.52f, 0.24f, 0.74f, 1f),
                _ => new Color(0.95f, 0.96f, 1.0f, 1f)
            };
        }
    }
}
