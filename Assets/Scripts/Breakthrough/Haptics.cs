using System;
using System.Collections.Generic;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>The events that can vibrate a controller.</summary>
    public enum Buzz { Move, Capture, GameOver, Aim, Refused, Premove, Grab, Snap, Button }

    /// <summary>
    /// Controller vibration for game events. Each event can be turned off, and all of them scale with the strength and
    /// length dials. Hands have no motor, so only controllers vibrate.
    /// </summary>
    public class Haptics
    {
        struct Pulse
        {
            public OVRInput.Controller controller;
            public float start, end, amplitude;
        }

        readonly Tuning tuning;
        readonly List<Pulse> pulses = new List<Pulse>();
        float left, right;

        /// <summary>Told about every event that is turned on, whether or not a controller is there to feel it.</summary>
        public Action<Buzz> Played;

        public Haptics(Tuning tuning) => this.tuning = tuning;

        /// <summary>Strength and length relative to the dials, and how many pulses in a row.</summary>
        static (float strength, float length, int times) Shape(Buzz kind)
        {
            switch (kind)
            {
                case Buzz.Capture: return (1.5f, 2.2f, 1);
                case Buzz.GameOver: return (1.5f, 3f, 3);
                case Buzz.Aim: return (0.4f, 0.4f, 1);
                case Buzz.Refused: return (1f, 0.8f, 2);
                case Buzz.Premove: return (0.7f, 0.6f, 1);
                case Buzz.Grab: return (0.7f, 0.8f, 1);
                case Buzz.Snap: return (0.4f, 0.4f, 1);
                case Buzz.Button: return (0.5f, 0.5f, 1);
                default: return (1f, 1f, 1);
            }
        }

        /// <param name="controller">One controller, or Controller.Touch for both.</param>
        public void Play(Buzz kind, OVRInput.Controller controller)
        {
            if (!tuning.Buzzes(kind)) return;
            Played?.Invoke(kind);
            var shape = Shape(kind);
            float length = tuning.buzzLength * shape.length;
            float gap = Mathf.Max(length, 0.05f);
            float now = Time.realtimeSinceStartup;
            foreach (var one in new[] { OVRInput.Controller.LTouch, OVRInput.Controller.RTouch })
            {
                if ((controller & one) == 0) continue;
                for (int i = 0; i < shape.times; i++)
                {
                    float start = now + i * (length + gap);
                    pulses.Add(new Pulse { controller = one, start = start, end = start + length, amplitude = Mathf.Clamp01(tuning.buzzStrength * shape.strength) });
                }
            }
            Update();
        }

        /// <summary>Starts and stops the motors. Call every frame.</summary>
        public void Update()
        {
            float now = Time.realtimeSinceStartup;
            float wantLeft = 0f, wantRight = 0f;
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var p = pulses[i];
                if (now >= p.end) pulses.RemoveAt(i);
                else if (now < p.start) continue;
                else if (p.controller == OVRInput.Controller.LTouch) wantLeft = Mathf.Max(wantLeft, p.amplitude);
                else wantRight = Mathf.Max(wantRight, p.amplitude);
            }
            Set(OVRInput.Controller.LTouch, ref left, wantLeft);
            Set(OVRInput.Controller.RTouch, ref right, wantRight);
        }

        static void Set(OVRInput.Controller controller, ref float current, float want)
        {
            if (Mathf.Approximately(current, want)) return;
            current = want;
            OVRInput.SetControllerVibration(want > 0f ? 1f : 0f, want, controller);
        }
    }
}
