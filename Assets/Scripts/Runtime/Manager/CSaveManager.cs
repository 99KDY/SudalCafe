using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

[Serializable, JsonObject(ItemRequired = Required.Always)]
public class CSaveData
{
    public int version;
    public int completedDays;
    public int balance;
    public Dictionary<ECafeUpgrade, int> upgrades;
    public bool waterPlaced;
    public bool milkPlaced;
    public int acknowledgedUnlockDay;
    public List<MachineSaveData> machines;
    public List<CustomerSaveData> customers;
}

[Serializable, JsonObject(ItemRequired = Required.Always)]
public class MachineSaveData
{
    public string slotId;
    public int machineId;
    public bool upgraded;
    public bool enhancedOutput;
}

[Serializable, JsonObject(ItemRequired = Required.Always)]
public class CustomerSaveData
{
    public int customerId;
    public int affinity;
    public bool firstDialogueSeen;
}

public static class CSaveManager
{
    public const int Version = 1;
    public const int SlotCount = 3;
    private const string LastSlotKey = "SudalCafe.LastStartedSaveSlot";

    public static bool IsValidSlot(int slot) => slot >= 1 && slot <= SlotCount;

    public static int LastStartedSlot
    {
        get
        {
            int slot = PlayerPrefs.GetInt(LastSlotKey, 1);
            return IsValidSlot(slot) ? slot : 1;
        }
    }

    public static void RememberStartedSlot(int slot)
    {
        if (!IsValidSlot(slot)) return;
        try
        {
            PlayerPrefs.SetInt(LastSlotKey, slot);
            PlayerPrefs.Save();
        }
        catch (PlayerPrefsException e)
        {
            Debug.LogWarning($"마지막 세이브 슬롯을 기록하지 못했습니다. {e.Message}");
        }
    }

    public static string GetSavePath(int slot)
    {
        if (!IsValidSlot(slot)) throw new ArgumentOutOfRangeException(nameof(slot));
        string filename = slot == 1 ? "SudalCafe.json" : $"SudalCafe-{slot}.json";
        return Path.Combine(Application.persistentDataPath, filename);
    }

    // 파일이 없는 첫 실행만 data가 null인 상태로 성공한다.
    public static bool TryLoad(string path, out CSaveData data, bool logFailure = true)
    {
        data = null;
        try
        {
            string json = File.ReadAllText(path);
            CSaveData loaded = JsonConvert.DeserializeObject<CSaveData>(json);
            if (loaded == null || loaded.version != Version)
                throw new InvalidDataException($"지원하지 않는 저장 버전입니다. {loaded?.version}");

            data = loaded;
            return true;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception e)
        {
            if (logFailure) Debug.LogWarning($"수달카페 저장 파일을 읽지 못했습니다. {e.Message}");
            return false;
        }
    }

    public static bool HasSave(int slot) => IsValidSlot(slot) && File.Exists(GetSavePath(slot));

    public static bool TryDeleteSlot(int slot)
    {
        return IsValidSlot(slot) && TryDeleteSaveFiles(GetSavePath(slot));
    }

    private static bool TryDeleteSaveFiles(string path)
    {
        try
        {
            // Delete the temporary write first so a failure does not hide the original save.
            File.Delete(path + ".tmp");
            File.Delete(path);
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"Could not delete the save slot: {e.Message}");
            return false;
        }
    }

    public static bool TrySave(string path, CSaveData data, bool replaceExisting = true)
    {
        string temp = path + ".tmp";
        try
        {
            string json = JsonConvert.SerializeObject(data, Formatting.Indented);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, json);
            if (replaceExisting && File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"수달카페 저장 실패. {e.Message}");
            return false;
        }
    }
}
