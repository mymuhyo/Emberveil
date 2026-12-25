using System;
using System.IO;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Settings and records, kept in one small file on the device.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int quality = 1, frameRate = 60, lastHero = 4, difficulty = 1, matches, wins, bestKills;
        /// <summary>Which kinds of places were already explained, one bit each. See <see cref="Tutorial"/>.</summary>
        public int placesTold;
        public float music = 0.6f, effects = 0.9f, cameraDistance = 0.4f;
        public bool showFps = true, shake = true, tutorialDone;
        public int[] heroMatches = new int[5], heroWins = new int[5];

        static SaveData _current;
        public static SaveData Current => _current ??= Load();
        static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

        static SaveData Load()
        {
            // The temporary file is only left behind when the app stopped between writing it and renaming it.
            foreach (string path in new[] { FilePath, FilePath + ".tmp" })
            {
                try { if (File.Exists(path)) return Read(File.ReadAllText(path)); }
                catch (Exception e) { Debug.LogWarning("Save could not be read: " + e.Message); }
            }
            return new SaveData();
        }

        /// <summary>Reads saved text. Throws when it is not a save; values out of range are repaired.</summary>
        public static SaveData Read(string json) => Check(JsonUtility.FromJson<SaveData>(json));

        static float Portion(float value, float fallback) => float.IsNaN(value) ? fallback : Mathf.Clamp01(value);

        /// <summary>Repairs values that an older or damaged file could hold.</summary>
        static SaveData Check(SaveData s)
        {
            if (s == null) return new SaveData();
            s.quality = Mathf.Clamp(s.quality, 0, 3);
            s.difficulty = Mathf.Clamp(s.difficulty, 0, 2);
            s.lastHero = Mathf.Clamp(s.lastHero, 0, 4);
            if (s.frameRate != 30 && s.frameRate != 60 && s.frameRate != 90 && s.frameRate != 120) s.frameRate = 60;
            s.music = Portion(s.music, 0.6f);
            s.effects = Portion(s.effects, 0.9f);
            s.cameraDistance = Portion(s.cameraDistance, 0.4f);
            s.matches = Mathf.Max(0, s.matches);
            s.placesTold &= 15;
            s.wins = Mathf.Clamp(s.wins, 0, s.matches);
            if (s.heroMatches == null || s.heroMatches.Length != 5) s.heroMatches = new int[5];
            if (s.heroWins == null || s.heroWins.Length != 5) s.heroWins = new int[5];
            return s;
        }

        public void Write()
        {
            try
            {
                // Write to a second file first, so a crash midway cannot destroy the save.
                string temporary = FilePath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(this));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temporary, FilePath);
            }
            catch (Exception e) { Debug.LogWarning("Save could not be written: " + e.Message); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _current = null;
    }
}
