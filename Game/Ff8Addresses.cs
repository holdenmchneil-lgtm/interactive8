namespace Interactive8.Game;

/// <summary>
/// Memory map for the Steam (2013) build of FF8_EN.exe.
/// All offsets are relative to the live module base (add ProcessMemory.ModuleBase).
///
/// Sources:
///   - https://github.com/ff8-speedruns/ff8-memory           (module-relative offsets, EN/FR)
///   - https://hobbitdur.github.io/FF8ModdingWiki/            (struct layouts, runtime notes)
///   - Cross-checked against the code in FF8_EN.exe itself.
///
/// Anything marked UNVERIFIED was derived or only lightly documented. Use "Probe game" on the
/// Dashboard in a save to sanity-check these before trusting them.
/// </summary>
public static class Ff8Addresses
{
    public const string ProcessName = "FF8_EN";

    // ---- Savemap (field) ----
    public const int Gil = 0x18FE764;               // u32, current gil
    public const int PartyStructBase = 0x18FE0E8;   // 8 characters (Squall..Edea), stride 0x98
    public const int PlayTimeSeconds = 0x18FE928;   // u32, in-game time in seconds (savemap +0xCE0)
    public const int LastAreaVar = 0x18FEA0C;       // u16, field variable 84 "last area visited" (savemap +0xD64); area-name index (verify with Probe)

    public const int PlaceId = 0x18FDC5C;           // u16, id last stored by the field script SETPLACE (name = areames entry PlaceId+1); unverified, check with Probe

    // Area candidates (probe only, until we know which one the menu uses).
    public const int SavemapBase = 0x18FDC48;
    public const int PreviewLocationId = 0x18FDC4C;   // u16, savemap +0x04 "Preview: Location ID"
    public const int CurrentFieldId = 0x18FE99A;      // u16, savemap +0xD52 "Current field"
    public const int PreviousFieldId = 0x18FE99C;     // u16, savemap +0xD54
    public const int FieldNameString = 0x18D2DB0;     // C string, e.g. "bghall1"

    // Offsets inside a character struct (from the savemap layout; verify with Probe game).
    public const int CharExp = 0x04;
    public const int CharWeapon = 0x09;
    public const int PartyStructStride = 0x98;      //   +0x00 u16 current HP
    // Party order: 3 character ordinals + 0xFF terminator.  Verified in the exe (code writes e.g.
    // {0,1,2,0xFF} here and indexes it with a slot number).
    public const int PartyOrder = 0x18FE74C;

    // ---- Battle ----
    // 11 slots: 0-2 party, 3-7 enemies, 8-10 GF runtime slots.
    public const int BattleSlotBase = 0x1927B10;
    public const int BattleSlotStride = 0xD0;
    public const int SlotCurrentHp = 0x18;          // u32
    public const int SlotMaxHp = 0x1C;              // u32
    public const int SlotStatus1 = 0x80;            // u16, bit 0 = KO
    public const int SlotComFileId = 0xBB;          // u8, character ordinal (0xFF = empty)

    // Module dispatch value. In FF8_EN.exe states 3 and 4 share one handler that processes the battle
    // result byte (REASON_BYTE, 0x18FF6E7), so both are treated as "in battle".  (Checked in the exe.)
    public const int ModuleState = 0x18D8FC6;       // u16
    public const int ModuleBattle = 3;
    public const int ModuleBattleAlt = 4;

    // ---- Encounters ----
    // Ability flag byte: 0x04 = Enc-Half, 0x08 = Enc-None.
    public const int EncounterFlags = 0x18FF6D8;    // u8
    public const byte EncHalfBit = 0x04;
    public const byte EncNoneBit = 0x08;
    public const byte EncMask = 0x0C;
    // Pointer (absolute VA) to the current field's encounter-rate byte.  Field only.
    public const int FieldEncRatePtr = 0x18F3D48;   // u32

    // World map (EN only). From ff8-memory: WM_ENC_METER is a fast accumulator that gains +16 per tick
    // while moving (16>>shift under Enc-Half), so the ability flag above also works there.
    // We boost it while a "more encounters" effect is active.  EXPERIMENTAL / UNVERIFIED.
    public const int WmEncMeter = 0x1C40A5C;        // u16
    public const int WmDangerValue = 0x1C40A5E;     // u8 (shared with vehicle id)
    public const int WmDangerLimit = 0x1C3FD3C;     // u8

    public const int MaxGil = 99_999_999;

    public static readonly string[] MemberNames =
        { "Squall", "Zell", "Irvine", "Quistis", "Rinoa", "Selphie", "Seifer", "Edea" };
}