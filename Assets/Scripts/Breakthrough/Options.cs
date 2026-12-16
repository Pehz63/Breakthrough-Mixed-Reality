using System;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>The player's game choices, set from the in-headset menus and saved between runs.</summary>
    [Serializable]
    public class Options
    {
        const string PrefsKey = "BreakthroughOptions";

        public bool aiEnabled = true;
        public AiStrength strength = AiStrength.Normal;
        /// <summary>How many recommended moves to draw as arrows. 0 turns them off.</summary>
        public int arrows;
        public bool timer = true;
        public bool moveList = true;

        public static Options Load()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, "");
                if (!string.IsNullOrEmpty(json)) return JsonUtility.FromJson<Options>(json) ?? new Options();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not load options, using defaults: " + e.Message);
            }
            return new Options();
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
                Debug.LogWarning("Could not save options: " + e.Message);
            }
        }
    }
}
