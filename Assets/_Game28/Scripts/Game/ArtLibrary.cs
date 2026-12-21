using System;
using System.Collections.Generic;
using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>Sprites referenced by key (file name without extension). Filled by the editor setup tool.</summary>
    public sealed class ArtLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string key;
            public Sprite sprite;
        }

        public List<Entry> entries = new List<Entry>();
        Dictionary<string, Sprite> map;

        public Sprite Get(string key)
        {
            if (map == null)
            {
                map = new Dictionary<string, Sprite>();
                foreach (var e in entries) map[e.key] = e.sprite;
            }
            map.TryGetValue(key, out var s);
            return s;
        }

        public Sprite SuitSprite(Core.Suit suit)
        {
            switch (suit)
            {
                case Core.Suit.Spades: return Get("suit-spade");
                case Core.Suit.Hearts: return Get("suit-heart");
                case Core.Suit.Clubs: return Get("suit-club");
                default: return Get("suit-diamond");
            }
        }
    }
}
