using System;
using UnityEngine;

[Serializable]
internal sealed class AsylumSave
{
    private const string Slot = "Asylum.Checkpoint.v1";
    public int keyMask;
    public Vector3 position;
    public float yaw;
    public float elapsed;
    public bool practice;
    public bool flashlight;

    public int Count
    {
        get
        {
            int total = 0;
            for (int mask = keyMask; mask > 0; mask >>= 1) total += mask & 1;
            return total;
        }
    }

    public static AsylumSave Read()
    {
        if (!PlayerPrefs.HasKey(Slot)) return null;
        try
        {
            var data = JsonUtility.FromJson<AsylumSave>(PlayerPrefs.GetString(Slot));
            if (data != null && data.keyMask > 0 && data.keyMask <= 15 &&
                data.position.sqrMagnitude < 2500 && data.elapsed >= 0 && data.elapsed < float.MaxValue)
                return data;
        }
        catch (ArgumentException) { Debug.LogWarning("Не удалось прочитать сохранение."); }
        return null;
    }

    public void Write()
    {
        PlayerPrefs.SetString(Slot, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(Slot);
        PlayerPrefs.Save();
    }
}

[Serializable]
internal sealed class AsylumSettings
{
    private const string Slot = "Asylum.Options.v1";
    public float volume = .8f;
    public float ambience = .6f;
    public float sensitivity = 1f;
    public float brightness = 1f;
    public float movement = .75f;
    public bool shadows = true;

    public static AsylumSettings Read()
    {
        var options = new AsylumSettings();
        if (PlayerPrefs.HasKey(Slot))
        {
            try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Slot), options); }
            catch (ArgumentException) { return new AsylumSettings(); }
        }
        return options;
    }

    public void Save()
    {
        PlayerPrefs.SetString(Slot, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }
}
