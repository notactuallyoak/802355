using UnityEngine;

[CreateAssetMenu(fileName = "Upgrade_", menuName = "Game/Upgrade Data")]
public class UpgradeData : ScriptableObject
{
    public UpgradeId id;
    public UpgradeCategory category;
    public string displayName;
    [TextArea(2, 3)] public string description;
    public Sprite icon;

    [Header("Leveling")]
    public int maxLevel = 5;
    [Tooltip("Base weight before owned bonus")]
    public float baseWeight = 1f;
}