using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Jack Adams to marker: Any script with this warning at the start was taken from a previous unity project
// and repurposed for the sake of me and my team having a playable game
// As the main menu, scoring and sceneloading etc etc isnt part of the goal of the project and we needed more time 
// to work on our respective algorithms I have taken these and adjusted them for this projects needs. Thanks.

// all the top scores are saved as JSON files in Application.persistentDataPath/highscores.json 
public static class HighScores
{
    [Serializable]
    public class Entry
    {
        public int score;
        public int canyons;
        public int sheep;
        public string date;
    }

    [Serializable]
    class Table { public List<Entry> entries = new List<Entry>(); }

    const int MaxEntries = 10;
    static string FilePath => Path.Combine(Application.persistentDataPath, "highscores.json");

    public static List<Entry> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                Table t = JsonUtility.FromJson<Table>(File.ReadAllText(FilePath));
                if (t != null && t.entries != null) return t.entries;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"HighScores: could not read {FilePath}: {e.Message}");
        }
        return new List<Entry>();
    }

    public static int Add(int score, int canyons, int sheep)
    {
        if (score <= 0) return -1;

        List<Entry> list = Load();
        var entry = new Entry
        {
            score = score,
            canyons = canyons,
            sheep = sheep,
            date = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
        list.Add(entry);
        list.Sort((a, b) => b.score.CompareTo(a.score));
        if (list.Count > MaxEntries) list.RemoveRange(MaxEntries, list.Count - MaxEntries);

        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(new Table { entries = list }, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"HighScores: could not write {FilePath}: {e.Message}");
        }

        int rank = list.IndexOf(entry);
        return rank < 0 ? -1 : rank + 1;
    }
}
