public enum UpgradeCategory
{
    Weapon,
    Ordnance,
    Mobility,
    Defense,
    Utility
}

public enum UpgradeId
{
    // Weapon
    RapidFire,          // +firerate
    HeavyCaliber,       // +dmg & knockback
    MultiShot,          // +1 projectile
    PiercingRounds,     // +1 piece
    Ricochet,           // +1 bounce

    // Ordnance
    Wingman,            // small drone
    Orbitals,           // rotating energy orbs
    HomingMissiles,     // homing missile
    ShockwavePulse,     // periodic AoE push & damage

    // Mobility
    Thruster,           // +movespeed
    Capacitor,          // reduce dash cooldown
    Booster,            // increase dash force
    Afterburner,        // add fire attack at behind of ship

    // Defense
    HullPlating,        // +4 Max HP & heal
    AutoRepair,         // +1 HP regen over time
    EnergyShield,       // block 1 hit, recharges over time

    // Utility
    MagnetCore,         // +pickupRadius
    DataSiphon          // +EXP gain
}