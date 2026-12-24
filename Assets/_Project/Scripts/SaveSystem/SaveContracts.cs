using System;
using System.IO;
using UnityEngine;

namespace Dustland.SaveSystem
{
    [Serializable]
    public class ProgressSaveData
    {
        public int highestUnlockedLevelIndex = 0;
        public string lastLevelCode = string.Empty;
        public int totalScore = 0;
        public string lastPlayedUtc = string.Empty;
    }

    public interface ISaveService
    {
        ProgressSaveData Load();
        void Save(ProgressSaveData data);
        void Reset();
    }

    /// <summary>
    /// JSON file-backed save service using Application.persistentDataPath (Android, iOS, Windows compatible).
    /// </summary>
    public class LocalSaveService : ISaveService
    {
        private readonly string _saveFilePath;

        public LocalSaveService(string fileName = "dustland_progress.json")
        {
            _saveFilePath = Path.Combine(Application.persistentDataPath, fileName);
        }

        public ProgressSaveData Load()
        {
            try
            {
                if (File.Exists(_saveFilePath))
                {
                    string json = File.ReadAllText(_saveFilePath);
                    ProgressSaveData loaded = JsonUtility.FromJson<ProgressSaveData>(json);
                    if (loaded != null) return loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalSaveService] Failed to read save file: {ex.Message}");
            }
            return new ProgressSaveData();
        }

        public void Save(ProgressSaveData data)
        {
            if (data == null) return;
            try
            {
                data.lastPlayedUtc = DateTime.UtcNow.ToString("O");
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(_saveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalSaveService] Failed to write save file: {ex.Message}");
            }
        }

        public void Reset()
        {
            try
            {
                if (File.Exists(_saveFilePath))
                {
                    File.Delete(_saveFilePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalSaveService] Failed to delete save file: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Contract for Phase 2 level-code generation and validation ("Reprendre à un niveau").
    /// Players will receive a code at the end of each run to resume from a specific level.
    /// </summary>
    public interface ILevelCodeService
    {
        bool IsImplemented { get; }
        bool TryResolveLevelIndex(string code, out int levelIndex);
        string GenerateCodeForLevel(int levelIndex);
    }

    /// <summary>
    /// Active level-code service using non-sequential, non-guessable retro-style codes (case & hyphen insensitive).
    /// Avoids ambiguous characters (0/O, 1/I) for comfortable mobile keyboard entry.
    /// </summary>
    public class DustlandLevelCodeService : ILevelCodeService
    {
        private static readonly string[] LevelCodes =
        {
            "K7M4P2", // Level 1
            "R9X3Q8", // Level 2
            "V4N8W6", // Level 3
            "T2H9C5", // Level 4
            "B6J3Z7", // Level 5
            "M8F5D2", // Level 6
            "P3S7Y9", // Level 7
            "W5K2X4", // Level 8
            "C9Q6R3", // Level 9
            "G4V8N7"  // Level 10
        };

        public bool IsImplemented => true;

        public bool TryResolveLevelIndex(string code, out int levelIndex)
        {
            levelIndex = -1;
            if (string.IsNullOrWhiteSpace(code)) return false;

            string norm = code.Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
            for (int i = 0; i < LevelCodes.Length; i++)
            {
                if (norm == LevelCodes[i])
                {
                    levelIndex = i + 1;
                    return true;
                }
            }
            return false;
        }

        public string GenerateCodeForLevel(int levelIndex)
        {
            int idx = levelIndex - 1;
            if (idx >= 0 && idx < LevelCodes.Length)
            {
                return LevelCodes[idx];
            }
            return string.Empty;
        }
    }

    /// <summary>
    /// Phase 1 placeholder implementation for the Resume Level modal UI.
    /// </summary>
    public class PlaceholderLevelCodeService : ILevelCodeService
    {
        public bool IsImplemented => false;

        public bool TryResolveLevelIndex(string code, out int levelIndex)
        {
            levelIndex = -1;
            return false;
        }

        public string GenerateCodeForLevel(int levelIndex)
        {
            return string.Empty;
        }
    }
}
