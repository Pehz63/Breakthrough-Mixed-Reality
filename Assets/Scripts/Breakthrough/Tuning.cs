using System;
using System.Globalization;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>
    /// Every number that affects how the board looks and how grabbing feels, in one place so it can be changed live
    /// from the in-headset panel. All distances are in world meters unless noted.
    /// Saved to PlayerPrefs on every change, so it survives restarts.
    /// </summary>
    [Serializable]
    public class Tuning
    {
        const string PrefsKey = "BreakthroughTuning";

        // Board
        /// <summary>Width of one square. The whole board scales with it, pieces and buttons included.</summary>
        public float squareSize = 0.05f;
        /// <summary>Piece diameter as a fraction of a square, so pieces grow with the board.</summary>
        public float pieceDiameter = 0.72f;
        /// <summary>Piece height. Independent of the board size.</summary>
        public float pieceHeight = 0.024f;
        /// <summary>Thickness of the board, which rests on the table, so this is also how high its top sits.</summary>
        public float boardThickness = 0.01f;

        // Touch (middle finger or grip: the piece goes to the hand)
        /// <summary>How far from a piece's center, sideways, the hand can be and still touch it.</summary>
        public float reachRadius = 0.1f;
        public float reachBelow = 0.1f;
        public float reachAbove = 0.1f;
        /// <summary>A controller grabs at a point this far in front of its tracked origin.</summary>
        public float controllerGrabOffset = -0.02f;
        /// <summary>A held piece snaps to a legal square when it is within this many squares of its center.</summary>
        public float snapRadius = 1.5f;
        /// <summary>
        /// Every press, grab and drop acts on what was pointed at or touched longest in this many seconds before it, so
        /// the twitch of working a button does not change the result.
        /// </summary>
        public float voteWindow = 0.2f;

        // View
        public bool showRay = true;
        public float rayWidth = 0.002f;
        public float reticleSize = 0.016f;
        public bool showTip = true;
        public float tipSize = 0.024f;
        public bool hideControllers = true;
        public bool debugView = false;

        // Occlusion
        /// <summary>Real objects in front of the board hide it, using the headset's depth map.</summary>
        public bool occlusion = true;
        /// <summary>Real surfaces lower than this above the table the board rests on never hide it, in meters.</summary>
        public float occlusionMargin = 0.015f;

        // Buzz (controller vibration)
        /// <summary>Vibration strength from 0 to 1, scaled up or down per event.</summary>
        public float buzzStrength = 0.6f;
        /// <summary>Length of a move's vibration in seconds. Other events scale from it.</summary>
        public float buzzLength = 0.05f;
        /// <summary>Which events vibrate, one bit per Buzz.</summary>
        public int buzzOn = 1 << (int)Buzz.Move | 1 << (int)Buzz.Capture | 1 << (int)Buzz.GameOver
                          | 1 << (int)Buzz.Aim | 1 << (int)Buzz.Refused | 1 << (int)Buzz.Premove;

        public bool Buzzes(Buzz kind) => (buzzOn & 1 << (int)kind) != 0;
        public void ToggleBuzz(Buzz kind) => buzzOn ^= 1 << (int)kind;

        public static Tuning Load()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, "");
                if (!string.IsNullOrEmpty(json)) return JsonUtility.FromJson<Tuning>(json) ?? new Tuning();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not load tuning, using defaults: " + e.Message);
            }
            return new Tuning();
        }

        public void Save()
        {
            try
            {
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(this));
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not save tuning: " + e.Message);
            }
        }

        public void CopyFrom(Tuning o) => JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(o), this);

        public void ApplyPreset(string name)
        {
            switch (name)
            {
                case "Tight": reachRadius = 0.022f; reachBelow = 0.010f; reachAbove = 0.030f; snapRadius = 0.70f; break;
                case "Loose": reachRadius = 0.040f; reachBelow = 0.025f; reachAbove = 0.070f; snapRadius = 1.00f; break;
                default: reachRadius = 0.030f; reachBelow = 0.015f; reachAbove = 0.045f; snapRadius = 0.85f; break;
            }
        }

        /// <summary>One line of key=value pairs, written to the log by the Log values button.</summary>
        public string Describe()
        {
            string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
            string B(bool v) => v ? "1" : "0";
            var buzzes = string.Join("+", Array.FindAll((Buzz[])Enum.GetValues(typeof(Buzz)), Buzzes));
            return $"squareSize={F(squareSize)} pieceDiameter={F(pieceDiameter)} pieceHeight={F(pieceHeight)} boardThickness={F(boardThickness)} "
                 + $"reachRadius={F(reachRadius)} reachBelow={F(reachBelow)} reachAbove={F(reachAbove)} "
                 + $"controllerGrabOffset={F(controllerGrabOffset)} snapRadius={F(snapRadius)} voteWindow={F(voteWindow)} "
                 + $"showRay={B(showRay)} rayWidth={F(rayWidth)} reticleSize={F(reticleSize)} "
                 + $"showTip={B(showTip)} tipSize={F(tipSize)} hideControllers={B(hideControllers)} debugView={B(debugView)} "
                 + $"occlusion={B(occlusion)} occlusionMargin={F(occlusionMargin)} "
                 + $"buzzStrength={F(buzzStrength)} buzzLength={F(buzzLength)} buzzOn={buzzes}";
        }
    }
}
