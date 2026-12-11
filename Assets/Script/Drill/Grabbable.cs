// Copyright (c) MR-ExitReady contributors.

using System;
using UnityEngine;

namespace MRExitReady.Drill
{
    /// <summary>
    /// A small prop the user picks up with grip and puts down by letting go (a towel, a phone).
    /// Held, it rides on the controller; let go, it drops to the floor where it is (or stays on
    /// the surface it was lifted from if it's dropped right back there). Build the look under
    /// <see cref="Visual"/>.
    /// </summary>
    public class Grabbable : MonoBehaviour
    {
        private const float PickupDistance = 0.25f;

        public event Action<Grabbable> PickedUp;

        /// <summary>Raised on release with the floor position it landed at.</summary>
        public event Action<Grabbable, Vector3> Dropped;

        public Transform Visual { get; private set; }
        public bool IsHeld => Holder != OVRInput.Controller.None;
        public OVRInput.Controller Holder { get; private set; } = OVRInput.Controller.None;

        /// <summary>Set false to freeze it (end of the drill).</summary>
        public bool Interactable { get; set; } = true;

        private Transform _home;
        private float _floorY;
        private Vector3 _holdOffset;

        /// <param name="holdOffset">Where the prop sits relative to the controller while held.</param>
        public static Grabbable Create(Transform parent, string name, Vector3 position, float floorY, Vector3 holdOffset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var g = go.AddComponent<Grabbable>();
            g._home = parent;
            g._floorY = floorY;
            g._holdOffset = holdOffset;
            g.Visual = new GameObject("Visual").transform;
            g.Visual.SetParent(go.transform, false);
            return g;
        }

        private void Update()
        {
            if (!Interactable)
            {
                return;
            }

            if (!IsHeld)
            {
                TryPickUp();
            }
            else if (!ControllerInput.Grip(Holder))
            {
                Drop();
            }
        }

        private void TryPickUp()
        {
            foreach (var hand in ControllerInput.Hands)
            {
                if (!ControllerInput.TryGetPosition(hand, out var p) ||
                    Vector3.Distance(p, transform.position) > PickupDistance ||
                    !ControllerInput.GripDown(hand))
                {
                    continue;
                }

                Holder = hand;
                transform.SetParent(ControllerInput.Anchor(hand), false);
                transform.localPosition = _holdOffset;
                transform.localRotation = Quaternion.identity;
                ControllerInput.Pulse(hand, 0.35f, 0.06f);
                DrillLog.Info($"Picked up {name}.");
                PickedUp?.Invoke(this);
                return;
            }
        }

        private void Drop()
        {
            var p = transform.position;
            Holder = OVRInput.Controller.None;
            transform.SetParent(_home, true);
            transform.position = new Vector3(p.x, _floorY, p.z);
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            DrillLog.Info($"Put down {name}.");
            Dropped?.Invoke(this, transform.position);
        }

        /// <summary>Lets go without an event (end of drill).</summary>
        public void Release()
        {
            Interactable = false;
            if (IsHeld)
            {
                var p = transform.position;
                Holder = OVRInput.Controller.None;
                transform.SetParent(_home, true);
                transform.position = new Vector3(p.x, _floorY, p.z);
            }
        }
    }
}
