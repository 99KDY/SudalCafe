using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CFurnitureSaveData
{
    public string id;
    public bool placed;
    public int x, z, rotation;
}

internal enum EFurnitureCategory { Instrument, Special, Decoration }

internal sealed class CCafeFurnitureItem
{
    public readonly string Id, Name, Asset;
    public string DisplayName => CLocale.Get($"furniture.{Id}.name", Name);
    public readonly int Price, Width, Depth;
    public readonly EFurnitureCategory Category;
    public readonly bool RewardOnly;
    public CCafeFurnitureItem(string id, string name, string asset, int price, int width, int depth, EFurnitureCategory category, bool rewardOnly = false)
    {
        Id = id; Name = name; Asset = asset; Price = price;
        Width = width; Depth = depth; Category = category; RewardOnly = rewardOnly;
    }
}

internal static class CCafeFurnitureRules
{
    public const float Cell = .5f;
    public const string GramophoneId = "gramophone";
    public const string GoldenCupId = "reward-golden-cup";
    public const string HonorSignId = "reward-honor-sign";
    public const string FriendPhotoId = "reward-friend-photo";
    public const string ChallengeTrophyId = "reward-challenge-trophy";
    public static readonly CCafeFurnitureItem[] Items =
    {
        new CCafeFurnitureItem("piano", "피아노", "Piano", 240, 3, 2, EFurnitureCategory.Instrument),
        new CCafeFurnitureItem("violin", "바이올린", "Violin", 240, 2, 1, EFurnitureCategory.Instrument),
        new CCafeFurnitureItem("bass-guitar", "베이스", "BassGuitar", 240, 2, 1, EFurnitureCategory.Instrument),
        new CCafeFurnitureItem("saxophone", "색소폰", "Saxophone", 240, 2, 1, EFurnitureCategory.Instrument),
        new CCafeFurnitureItem("bookshelf", "책장", "Bookshelf", 180, 2, 1, EFurnitureCategory.Special),
        new CCafeFurnitureItem("chess-table", "체스 테이블", "ChessTable", 240, 2, 2, EFurnitureCategory.Special),
        new CCafeFurnitureItem("flower-vase", "꽃병", "FlowerVase", 80, 1, 1, EFurnitureCategory.Special),
        new CCafeFurnitureItem(GramophoneId, "축음기", "Gramophone", 220, 2, 1, EFurnitureCategory.Special),
        new CCafeFurnitureItem("yeoul-statue", "여울이 금동상", "YeoulGoldStatue", 500, 2, 2, EFurnitureCategory.Decoration),
        new CCafeFurnitureItem(GoldenCupId, "황금 커피잔", "GoldenCoffeeCup", 0, 1, 1, EFurnitureCategory.Decoration, true),
        new CCafeFurnitureItem(HonorSignId, "명예의 간판", "HonorSign", 0, 2, 1, EFurnitureCategory.Decoration, true),
        new CCafeFurnitureItem(FriendPhotoId, "친구들의 기념사진", "FriendsPhoto", 0, 2, 1, EFurnitureCategory.Decoration, true),
        new CCafeFurnitureItem(ChallengeTrophyId, "묘기 챔피언 트로피", "ChallengeTrophy", 0, 1, 1, EFurnitureCategory.Decoration, true)
    };

    // Pooltest4 decoration bands, in 0.5 m cells. Leave the counter route clear.
    public static readonly RectInt[] FloorZones =
    {
        new RectInt(-31, -14, 18, 4), // South wall
        new RectInt(-31, 8, 18, 4),   // North wall
        new RectInt(-31, -10, 5, 18), // West wall, between the seating groups
        new RectInt(-26, 0, 7, 5)    // Open space between the groups
    };

    // Pooltest4 entrance: x -9.5 to -7.5 m, z 4 to 6 m inside the north door.
    public static readonly RectInt EntranceClearance = new RectInt(-19, 8, 4, 4);

    public static CCafeFurnitureItem Find(string id) => Array.Find(Items, item => item.Id == id);
    public static RectInt Footprint(CCafeFurnitureItem item, CFurnitureSaveData slot)
        => slot.rotation % 2 == 0
            ? new RectInt(slot.x, slot.z, item.Width, item.Depth)
            : new RectInt(slot.x, slot.z, item.Depth, item.Width);

    public static Vector3 Position(CCafeFurnitureItem item, CFurnitureSaveData slot)
    {
        return Floor(Footprint(item, slot).center);
    }

    public static Vector3 Floor(Vector2 point) => new Vector3(point.x * Cell, 0, point.y * Cell);
    public static Quaternion Facing(CFurnitureSaveData slot) => Quaternion.Euler(0, slot.rotation * 90f, 0);

    public static Pose FriendPose(CCafeFurnitureItem item, CFurnitureSaveData slot)
    {
        Quaternion facing = Facing(slot);
        // 실제 모델의 +Z가 정면이다. 회전 전 깊이를 쓰면 네 방향 모두 앞쪽 중앙에 선다.
        Vector3 front = facing * Vector3.forward;
        Vector3 standing = Position(item, slot) + front * ((item.Depth + 1) * Cell * .5f);
        return new Pose(standing, Quaternion.LookRotation(-front));
    }

    public static Vector2Int FriendCell(CCafeFurnitureItem item, CFurnitureSaveData slot)
    {
        RectInt r = Footprint(item, slot);
        return slot.rotation switch
        {
            0 => new Vector2Int(r.xMin + (r.width - 1) / 2, r.yMax),
            1 => new Vector2Int(r.xMax, r.yMin + (r.height - 1) / 2),
            2 => new Vector2Int(r.xMin + (r.width - 1) / 2, r.yMin - 1),
            _ => new Vector2Int(r.xMin - 1, r.yMin + (r.height - 1) / 2)
        };
    }

    public static bool IsFloorCell(Vector2Int cell)
    {
        foreach (RectInt zone in FloorZones)
            if (zone.Contains(cell)) return true;
        return false;
    }

    public static bool BlocksEntrance(CCafeFurnitureItem item, CFurnitureSaveData slot)
        => item != null && slot != null
            && (EntranceClearance.Overlaps(Footprint(item, slot)) || EntranceClearance.Contains(FriendCell(item, slot)));

    public static bool Fits(CCafeFurnitureItem item, CFurnitureSaveData next, IReadOnlyList<CFurnitureSaveData> slots)
        => FitsLayout(item, next, slots) && !BlocksEntrance(item, next);

    private static bool FitsLayout(CCafeFurnitureItem item, CFurnitureSaveData next, IReadOnlyList<CFurnitureSaveData> slots)
    {
        if (item == null || next == null || next.rotation < 0 || next.rotation > 3) return false;
        if (next.x < -32 || next.x > -12 || next.z < -16 || next.z > 12) return false;
        RectInt footprint = Footprint(item, next);
        foreach (Vector2Int cell in footprint.allPositionsWithin)
            if (!IsFloorCell(cell)) return false;

        Vector2Int standing = FriendCell(item, next);
        if (standing.x < -31 || standing.x >= -13 || standing.y < -14 || standing.y >= 12) return false;
        foreach (CFurnitureSaveData old in slots)
        {
            if (old == null || !old.placed || old.id == item.Id) continue;
            CCafeFurnitureItem other = Find(old.id);
            if (other == null) continue;
            RectInt rect = Footprint(other, old);
            if (rect.Overlaps(footprint)) return false;
            Vector2Int otherStanding = FriendCell(other, old);
            if (rect.Contains(standing) || standing == otherStanding || footprint.Contains(otherStanding))
                return false;
        }
        return true;
    }

    public static bool Validate(IReadOnlyList<CFurnitureSaveData> slots)
    {
        if (slots == null || slots.Count > Items.Length) return false;
        var ids = new HashSet<string>();
        foreach (CFurnitureSaveData slot in slots)
        {
            if (slot == null || Find(slot.id) == null || !ids.Add(slot.id)) return false;
            // Older saves can contain furniture in the entrance; restore it to storage instead of rejecting the save.
            if (slot.placed && !FitsLayout(Find(slot.id), slot, slots)) return false;
        }
        return true;
    }
}
