using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boundary between the cafe's day loop / UI and the challenge system.
/// Implemented and registered by the challenge system, not by the UI.
/// </summary>
public interface ITrickCafeIntegration
{
    bool IsUnlocked { get; }
    IReadOnlyList<CTrickCafeStageView> Stages { get; }

    // A locked, unknown, or currently unavailable stage must return false.
    bool CanSelectStage(string stageId);

    // One call per confirmed challenge day; never called for ordinary business.
    void BeginDay(string stageId);

    // Remove all day-local effects. Must be safe when called repeatedly.
    void EndDay();
}

/// <summary>Read-only, localized view data for the stage selection UI.</summary>
public sealed class CTrickCafeStageView
{
    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public bool IsUnlocked { get; }
    public Sprite Icon { get; }
    public Sprite Preview { get; }
    public bool IsCleared { get; }
    public string GoalDescription { get; }
    public string UnlockDescription { get; }

    public CTrickCafeStageView(string id, string name, string description, bool isUnlocked,
        Sprite icon = null, Sprite preview = null, bool isCleared = false,
        string goalDescription = null, string unlockDescription = null)
    {
        Id = id;
        Name = name;
        Description = description;
        IsUnlocked = isUnlocked;
        Icon = icon;
        Preview = preview;
        IsCleared = isCleared;
        GoalDescription = goalDescription;
        UnlockDescription = unlockDescription;
    }
}
