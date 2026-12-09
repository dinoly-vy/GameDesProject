using System;
using System.IO;
using UnityEngine;

// One save slot on disk (save.json in Application.persistentDataPath): the rest spot it was made at, level, XP and powers.
// A rest spot's Save writes it; Load() puts the player back at that rest spot with that progress.
public static class SaveGame
{
    [Serializable]
    private class Data
    {
        public string scene;
        public string entryId;
        public int level;
        public int xp;
        public bool doubleJump;
        public string savedAt;
    }

    private static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool Exists => File.Exists(FilePath);

    // Write the player's progress; loading puts him at the SceneEntry with this id in this scene
    public static bool Save(string scene, string entryId, GameObject player)
    {
        var data = new Data { scene = scene, entryId = entryId, savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
        if (player.TryGetComponent(out PlayerExperience experience))
        {
            data.level = experience.Level;
            data.xp = experience.Xp;
        }
        if (player.TryGetComponent(out PlayerController controller)) data.doubleJump = controller.HasDoubleJump;

        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            Debug.Log($"SaveGame: saved {scene} / {entryId}, level {data.level} ({FilePath})");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveGame: could not write {FilePath}: {e.Message}");
            return false;
        }
    }

    // Fade out and load the saved scene, arriving at the saved rest spot with the saved progress; false if there's no save
    public static bool Load()
    {
        Data data;
        try { data = Exists ? JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)) : null; }
        catch (Exception e) { Debug.LogWarning($"SaveGame: could not read {FilePath}: {e.Message}"); return false; }
        if (data == null || string.IsNullOrEmpty(data.scene) || !Application.CanStreamedLevelBeLoaded(data.scene)) return false;

        Time.timeScale = 1f;
        PlayerCarry.Clear();
        PlayerExperience.CarryIn(data.level, data.xp);
        if (data.doubleJump) PlayerController.RestoreDoubleJump();
        SceneEntry.Use(data.entryId);
        SceneFader.LoadScene(data.scene);
        return true;
    }

    public static void Delete()
    {
        if (Exists) File.Delete(FilePath);
    }
}
