using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hall da Fama: melhores tempos de conclusão (menor tempo primeiro), com nome, data e NPCs.
/// Guardado em PlayerPrefs (JSON), no próprio headset.
/// </summary>
public static class HallOfFame
{
    const string Key = "ps1cave.halloffame";
    const string LastNameKey = "ps1cave.halloffame.lastName";
    public const int MaxEntries = 10;
    public const int MaxNameLength = 14;

    [Serializable]
    public class Entry
    {
        public string name;
        public int seconds;
        public int npcs;
        public string date; // dd/MM/yyyy HH:mm (hora local)
        public long ticks;  // para desempate (mais antigo primeiro)
    }

    [Serializable]
    class Data { public List<Entry> entries = new List<Entry>(); }

    static Data cache;

    public static IReadOnlyList<Entry> Entries => Load().entries;

    public static string LastName
    {
        get => PlayerPrefs.GetString(LastNameKey, "");
        set { PlayerPrefs.SetString(LastNameKey, value ?? ""); PlayerPrefs.Save(); }
    }

    static Data Load()
    {
        if (cache != null) return cache;
        string json = PlayerPrefs.GetString(Key, "");
        try { cache = string.IsNullOrEmpty(json) ? new Data() : JsonUtility.FromJson<Data>(json); }
        catch { cache = null; }
        if (cache == null) cache = new Data();
        if (cache.entries == null) cache.entries = new List<Entry>();
        return cache;
    }

    static void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Load()));
        PlayerPrefs.Save();
    }

    /// <summary>Posição (1 = melhor) que esse tempo teria; 0 se não entra no top.</summary>
    public static int RankFor(int seconds)
    {
        var list = Load().entries;
        int rank = 1;
        foreach (Entry e in list)
            if (e.seconds <= seconds) rank++;
        return rank <= MaxEntries ? rank : 0;
    }

    /// <summary>Adiciona o resultado. Retorna a entrada criada (ou null se ficou fora do top).</summary>
    public static Entry Add(string name, int seconds, int npcs)
    {
        name = string.IsNullOrWhiteSpace(name) ? "Jogador" : name.Trim();
        if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);

        DateTime now = DateTime.Now;
        var entry = new Entry
        {
            name = name,
            seconds = Mathf.Max(0, seconds),
            npcs = npcs,
            date = now.ToString("dd/MM/yyyy HH:mm"),
            ticks = now.Ticks
        };

        var list = Load().entries;
        list.Add(entry);
        list.Sort((a, b) => a.seconds != b.seconds ? a.seconds.CompareTo(b.seconds) : a.ticks.CompareTo(b.ticks));
        if (list.Count > MaxEntries) list.RemoveRange(MaxEntries, list.Count - MaxEntries);
        Save();
        LastName = name;
        return list.Contains(entry) ? entry : null;
    }

    public static void Clear()
    {
        Load().entries.Clear();
        Save();
    }

    /// <summary>Texto da tabela (rich text TMP), destacando a entrada indicada.</summary>
    public static string BuildTable(Entry highlight = null)
    {
        var list = Load().entries;
        if (list.Count == 0)
            return "<color=#aab4d0><i>Nenhuma vitória registrada ainda.\nVença o dragão para entrar no Hall da Fama!</i></color>";

        var sb = new System.Text.StringBuilder();
        sb.Append("<color=#ffd24d><b><mspace=0.55em>#  </mspace>Nome<pos=48%>Tempo<pos=63%>NPCs<pos=75%>Data</b></color>\n");
        for (int i = 0; i < list.Count; i++)
        {
            Entry e = list[i];
            string row = $"<mspace=0.55em>{i + 1,2} </mspace>{Escape(e.name)}<pos=48%>{VRUI.FormatTime(e.seconds)}<pos=63%>{e.npcs}<pos=75%>{e.date}";
            if (e == highlight) row = $"<color=#80ff80><b>{row}</b></color>";
            sb.Append(row).Append('\n');
        }
        return sb.ToString();
    }

    static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");
}
