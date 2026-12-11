// Copyright (c) MR-ExitReady contributors.

using UnityEngine;

namespace MRExitReady.Common
{
    /// <summary>
    /// A button that has to be held for a moment before it fires, for debug toggles that share a
    /// control with the app (the thumbsticks also pick a drill, so a quick click must do nothing).
    /// </summary>
    public class HoldButton
    {
        private readonly OVRInput.RawButton _button;
        private readonly float _holdSeconds;
        private float _pressedAt = -1f;

        public HoldButton(OVRInput.RawButton button, float holdSeconds = 1f)
        {
            _button = button;
            _holdSeconds = holdSeconds;
        }

        /// <summary>True on the one frame the hold completes. Call once per frame.</summary>
        public bool Fired()
        {
            if (OVRInput.GetDown(_button))
            {
                _pressedAt = Time.unscaledTime;
            }

            if (!OVRInput.Get(_button))
            {
                _pressedAt = -1f;
                return false;
            }

            if (_pressedAt >= 0f && Time.unscaledTime - _pressedAt >= _holdSeconds)
            {
                _pressedAt = -1f; // once per hold
                return true;
            }

            return false;
        }
    }
}
