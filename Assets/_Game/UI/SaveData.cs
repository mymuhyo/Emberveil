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
        public float music = 0.6f, effects = 0.9f, cameraDistance = 0.4f;
        public bool showFps = true, shake = true, tutorialDone;
        public int[] heroMatches = new int[5], heroWins = new int[5];

        static SaveData _current;
        public static SaveData Current => _current ??= Load();
        static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

        static SaveData Load()
        {
            try { if (File.Exists(FilePath)) return Check(JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath))); }
            catch (Exception e) { Debug.LogWarning("Save could not be read, starting fresh: " + e.Message); }
            return new SaveData();
        }

        /// <summary>Repairs values that an older or damaged file could hold.</summary>
        static SaveData Check(SaveData s)
        {
            if (s == null) return new SaveData();
            s.quality = Mathf.Clamp(s.quality, 0, 2);
            s.difficulty = Mathf.Clamp(s.difficulty, 0, 2);
            s.lastHero = Mathf.Clamp(s.lastHero, 0, 4);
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
