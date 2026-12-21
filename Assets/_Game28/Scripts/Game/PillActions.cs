using System;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// Lives on the always-active object that holds the pill's action chips (Ask for trump). The chip is switched on and off
    /// from many places in the presenter, so this watches them once a frame and lets the table stretch or shrink the pill to match.
    /// </summary>
    public sealed class PillActions : MonoBehaviour
    {
        public Action Tick;

        void Update()
        {
            if (Tick != null) Tick();
        }
    }
}
