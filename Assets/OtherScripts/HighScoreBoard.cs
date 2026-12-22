using System.Text;
using TMPro;
using UnityEngine;

// used for displaying highscore on the screen
public class HighScoreBoard : MonoBehaviour
{
    [SerializeField] TMP_Text listText;

    void OnEnable() => Refresh();

    public void Refresh()
    {
        if (!listText) return;

        var entries = HighScores.Load();
        if (entries.Count == 0) { listText.text = "No scores yet"; return; }

        var sb = new StringBuilder();
        for (int i = 0; i < entries.Count; i++)
        {
            HighScores.Entry e = entries[i];
            sb.AppendLine($"{i + 1}.  {e.score:N0}   {e.canyons} canyons, {e.sheep} sheep   {e.date}");
        }
        listText.text = sb.ToString();
    }
}