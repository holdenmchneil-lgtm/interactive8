using System.Text;

namespace Interactive8.Game;

public enum TargetKind { All, Member, Slot }

/// <summary>Who a heal/damage command applies to: everybody, a named character, or a party position (1-3).</summary>
public readonly record struct Target(TargetKind Kind, int Index)
{
    public static Target Everyone => new(TargetKind.All, 0);

    public static bool TryParse(string? text, out Target target)
    {
        target = Everyone;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var t = text.Trim().ToLowerInvariant();
        if (t is "all" or "party" or "everyone" or "team") return true;

        if (int.TryParse(t, out var pos))
        {
            if (pos < 1 || pos > 3) return false;
            target = new Target(TargetKind.Slot, pos - 1);
            return true;
        }

        for (var i = 0; i < Ff8Addresses.MemberNames.Length; i++)
        {
            var name = Ff8Addresses.MemberNames[i].ToLowerInvariant();
            if (name == t || (t.Length >= 3 && name.StartsWith(t)))
            {
                target = new Target(TargetKind.Member, i);
                return true;
            }
        }
        return false;
    }
}

public enum EncounterMode { Normal, Half, None, Double }

public readonly record struct GameResult(bool Ok, string Message);

public sealed record PartyMemberView(string Name, int Hp, int MaxHp, int Id, int Level, int Slot);

public sealed record GameSnapshot(
    bool Attached, bool InBattle, long Gil, List<PartyMemberView> Party, string? Effect, int EffectSecondsLeft,
    long PlayTimeSeconds = 0, int AreaId = -1);

/// <summary>All game-facing actions. Thread-safe; every public method takes the same lock.</summary>
public sealed class Ff8Game
{
    private readonly object _lock = new();
    private ProcessMemory? _mem;

    // Max HP per character ordinal, learned whenever we see them in battle.
    // The field struct only stores an "HP modifier", not max HP, so this is our only source.
    private readonly uint[] _maxHp = new uint[8];

    // Active encounter effect state.
    private DateTime _encExpiryUtc = DateTime.MinValue;
    private bool _flagEffect;
    private byte _origFlagMask;
    private bool _rateEffect;
    private long _ratePtr;
    private byte _origRate;
    private bool _wmEffect;
    private ushort _wmLast;
    private string? _effectLabel;
    private string? _effectDesc;

    /// <summary>Raised (outside the lock) when a timed encounter effect expires on its own. Arg: short description.</summary>
    public event Action<string>? EffectEnded;

    // ---------- attach ----------

    /// <summary>Path of the running FF8_EN.exe, or null when not attached.</summary>
    public string? ExePath { get { lock (_lock) return _mem?.ExePath; } }

    public bool Attach()
    {
        lock (_lock) return AttachLocked();
    }

    private bool AttachLocked()
    {
        if (_mem is { IsAlive: true }) return true;
        if (_mem != null)
        {
            _mem.Dispose();
            _mem = null;
            ClearEffectState();
        }
        _mem = ProcessMemory.TryAttach(Ff8Addresses.ProcessName);
        return _mem != null;
    }

    private void ClearEffectState()
    {
        _flagEffect = false;
        _rateEffect = false;
        _wmEffect = false;
        _effectLabel = null;
        _effectDesc = null;
        _encExpiryUtc = DateTime.MinValue;
    }

    private GameResult Guard(Func<ProcessMemory, GameResult> action)
    {
        lock (_lock)
        {
            if (!AttachLocked()) return new GameResult(false, "FF8 isn't running.");
            try
            {
                return action(_mem!);
            }
            catch (MemoryAccessException ex)
            {
                // Drop the handle so the next attach re-validates the module base; effects only reset if the game died.
                var dead = !_mem!.IsAlive;
                _mem.Dispose();
                _mem = null;
                if (dead) ClearEffectState();
                return new GameResult(false, ex.Message + " Re-attaching, please try again in a moment.");
            }
        }
    }

    private static string NameOf(int ordinal) =>
        ordinal >= 0 && ordinal < Ff8Addresses.MemberNames.Length ? Ff8Addresses.MemberNames[ordinal] : $"#{ordinal}";

    private static bool InBattle(ProcessMemory m)
    {
        var state = m.ReadU16(Ff8Addresses.ModuleState);
        return state == Ff8Addresses.ModuleBattle || state == Ff8Addresses.ModuleBattleAlt;
    }

    /// <summary>The three menu slots in order; -1 = empty slot (so a lone character keeps its slot).</summary>
    private static int[] FieldSlots(ProcessMemory m)
    {
        var bytes = m.ReadBytesAbs(m.ModuleBase + Ff8Addresses.PartyOrder, 3);
        return bytes.Select(b => b < 8 ? (int)b : -1).ToArray();
    }

    private static List<int> FieldParty(ProcessMemory m)
    {
        var bytes = m.ReadBytesAbs(m.ModuleBase + Ff8Addresses.PartyOrder, 4);
        var list = new List<int>();
        foreach (var b in bytes)
        {
            if (b >= 8) continue;
            if (!list.Contains(b)) list.Add(b);
            if (list.Count == 3) break;
        }
        return list;
    }

    // ---------- gil ----------

    public GameResult ChangeGil(int delta) => Guard(m =>
    {
        long current = m.ReadU32(Ff8Addresses.Gil);
        var next = Math.Clamp(current + delta, 0L, (long)Ff8Addresses.MaxGil);
        var actual = Math.Abs(next - current);

        if (delta > 0)
        {
            if (actual == 0) return new GameResult(false, $"The party already has the maximum {Ff8Addresses.MaxGil:N0} gil!");
            m.WriteU32(Ff8Addresses.Gil, (uint)next);
            var note = actual < delta ? " (that hit the gil cap!)" : "";
            return new GameResult(true, $"Gave the party {actual:N0} gil{note}. They now have {next:N0}.");
        }

        if (actual == 0) return new GameResult(false, "The party has no gil to take.");
        m.WriteU32(Ff8Addresses.Gil, (uint)next);
        var shortNote = actual < Math.Abs((long)delta) ? " (all they had)" : "";
        return new GameResult(true, $"Took {actual:N0} gil{shortNote}. The party has {next:N0} left.");
    });

    // ---------- HP ----------

    /// <summary>Heal or damage by a percentage of max HP. Damage never kills (stops at 1 HP); heal never revives.</summary>
    public GameResult ChangeHp(Target target, bool heal, int percent)
    {
        percent = Math.Clamp(percent, 1, 100);
        return Guard(m => InBattle(m) ? HpBattle(m, target, heal, percent) : HpField(m, target, heal, percent));
    }

    private static uint Apply(uint hp, uint basis, uint max, bool heal, int percent)
    {
        var amount = Math.Max(1u, (uint)((ulong)basis * (uint)percent / 100));
        if (heal) return Math.Min(max, hp + amount);
        return hp > amount ? hp - amount : 1u;
    }

    private GameResult HpBattle(ProcessMemory m, Target target, bool heal, int percent)
    {
        var slots = new List<int>();
        switch (target.Kind)
        {
            case TargetKind.All: slots.AddRange(new[] { 0, 1, 2 }); break;
            case TargetKind.Slot: slots.Add(target.Index); break;
            case TargetKind.Member:
                for (var s = 0; s < 3; s++)
                    if (m.ReadU8(SlotAddr(s) + Ff8Addresses.SlotComFileId) == target.Index) slots.Add(s);
                break;
        }

        var touched = new List<string>();
        foreach (var s in slots)
        {
            var a = SlotAddr(s);
            var ordinal = m.ReadU8(a + Ff8Addresses.SlotComFileId);
            if (ordinal >= 8) continue;

            var max = m.ReadU32(a + Ff8Addresses.SlotMaxHp);
            var hp = m.ReadU32(a + Ff8Addresses.SlotCurrentHp);
            if (max == 0 || max > 9999) continue; // sanity: not a live party slot
            _maxHp[ordinal] = max;

            var ko = (m.ReadU16(a + Ff8Addresses.SlotStatus1) & 1) != 0;
            if (hp == 0 || ko) continue;

            m.WriteU32(a + Ff8Addresses.SlotCurrentHp, Apply(hp, max, max, heal, percent));
            touched.Add(NameOf(ordinal));
        }
        return Summarize(touched, heal, percent);
    }

    private GameResult HpField(ProcessMemory m, Target target, bool heal, int percent)
    {
        var members = new List<int>();
        switch (target.Kind)
        {
            case TargetKind.All: members.AddRange(FieldParty(m)); break;
            case TargetKind.Member: members.Add(target.Index); break;
            case TargetKind.Slot:
                var party = FieldParty(m);
                if (target.Index < party.Count) members.Add(party[target.Index]);
                break;
        }

        var touched = new List<string>();
        var unknownMax = false;
        foreach (var ordinal in members)
        {
            var addr = Ff8Addresses.PartyStructBase + ordinal * Ff8Addresses.PartyStructStride;
            uint hp = m.ReadU16(addr);
            if (hp == 0) continue;

            var max = _maxHp[ordinal];
            if (heal && max == 0) { unknownMax = true; continue; }

            var basis = max != 0 ? max : hp;
            var cap = max != 0 ? max : 9999u;
            var next = Apply(hp, basis, cap, heal, percent);
            m.WriteU16(addr, (ushort)Math.Min(next, 9999u));
            touched.Add(NameOf(ordinal));
        }

        if (touched.Count == 0 && unknownMax)
            return new GameResult(false, "Max HP not known yet - enter a battle once so it can be learned.");
        return Summarize(touched, heal, percent);
    }

    private static int SlotAddr(int slot) => Ff8Addresses.BattleSlotBase + slot * Ff8Addresses.BattleSlotStride;

    private static string JoinNames(List<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} and {names[1]}",
        _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
    };

    private static GameResult Summarize(List<string> touched, bool heal, int percent)
    {
        if (touched.Count == 0) return new GameResult(false, "No one could be affected (KO'd characters are skipped).");
        var who = JoinNames(touched);
        if (heal)
            return new GameResult(true, percent >= 100 ? $"Fully healed {who}!" : $"Healed {who} for {percent}% of max HP.");
        return new GameResult(true, $"{who} took {percent}% of max HP in damage. Ouch!");
    }

    // ---------- encounters ----------

    public GameResult SetEncounters(EncounterMode mode, TimeSpan duration) => Guard(m =>
    {
        var secs = (int)duration.TotalSeconds;

        if (mode == EncounterMode.Normal)
        {
            RestoreEncounters(m);
            return new GameResult(true, "Encounter rate is back to normal.");
        }

        if (mode == EncounterMode.Double)
        {
            if (InBattle(m)) return new GameResult(false, "Can't change the encounter rate during battle.");
            var ptr = (long)m.ReadU32(Ff8Addresses.FieldEncRatePtr);
            if (ptr < m.ModuleBase || ptr > m.ModuleBase + 0x2000000)
            {
                // No valid field pointer: assume the world map and boost its step accumulator (experimental).
                if (_flagEffect) RestoreFlags(m);
                if (_rateEffect) RestoreRate(m);
                _wmLast = m.ReadU16(Ff8Addresses.WmEncMeter);
                _wmEffect = true;
                _encExpiryUtc = DateTime.UtcNow + duration;
                _effectLabel = "More encounters";
                _effectDesc = "increased-encounter";
                return new GameResult(true, $"World map encounters boosted for {secs}s (experimental). Brace yourselves!");
            }
            _wmEffect = false;

            if (_flagEffect) RestoreFlags(m);
            if (!_rateEffect || ptr != _ratePtr)
            {
                var orig = m.ReadU8Abs(ptr);
                if (orig == 0) return new GameResult(false, "This area has no random encounters.");
                _origRate = orig;
                _ratePtr = ptr;
                _rateEffect = true;
            }
            m.WriteU8Abs(_ratePtr, (byte)Math.Min(255, _origRate * 2));
        }
        else
        {
            if (_rateEffect) RestoreRate(m);
            _wmEffect = false;
            var flags = m.ReadU8(Ff8Addresses.EncounterFlags);
            if (!_flagEffect)
            {
                _origFlagMask = (byte)(flags & Ff8Addresses.EncMask);
                _flagEffect = true;
            }
            var bit = mode == EncounterMode.Half ? Ff8Addresses.EncHalfBit : Ff8Addresses.EncNoneBit;
            m.WriteU8(Ff8Addresses.EncounterFlags, (byte)((flags & ~Ff8Addresses.EncMask) | bit));
        }

        _encExpiryUtc = DateTime.UtcNow + duration;
        switch (mode)
        {
            case EncounterMode.Half:
                _effectLabel = "Encounters halved";
                _effectDesc = "reduced-encounter";
                return new GameResult(true, $"Encounter rate halved for {secs}s - fewer fights ahead.");
            case EncounterMode.None:
                _effectLabel = "Encounters disabled";
                _effectDesc = "no-encounter";
                return new GameResult(true, $"Random encounters are off for {secs}s - smooth sailing!");
            default:
                _effectLabel = "Encounters doubled";
                _effectDesc = "increased-encounter";
                return new GameResult(true, $"Encounter rate doubled for {secs}s - brace yourselves!");
        }
    });

    private void RestoreEncounters(ProcessMemory m)
    {
        if (_flagEffect) RestoreFlags(m);
        if (_rateEffect) RestoreRate(m);
        _wmEffect = false;
        _effectLabel = null;
        _effectDesc = null;
        _encExpiryUtc = DateTime.MinValue;
    }

    private void RestoreFlags(ProcessMemory m)
    {
        var flags = m.ReadU8(Ff8Addresses.EncounterFlags);
        m.WriteU8(Ff8Addresses.EncounterFlags, (byte)((flags & ~Ff8Addresses.EncMask) | _origFlagMask));
        _flagEffect = false;
    }

    private void RestoreRate(ProcessMemory m)
    {
        // Only write back if the pointer still targets the same field's byte.
        if (m.ReadU32(Ff8Addresses.FieldEncRatePtr) == (uint)_ratePtr)
            m.WriteU8Abs(_ratePtr, _origRate);
        _rateEffect = false;
    }

    /// <summary>Call about 4x a second: expires timed effects, boosts the world-map meter, drops state if the game closed.</summary>
    public void Tick()
    {
        string? ended = null;
        lock (_lock)
        {
            if (_mem == null) return;
            if (!_mem.IsAlive) { _mem.Dispose(); _mem = null; ClearEffectState(); return; }
            if (!_flagEffect && !_rateEffect && !_wmEffect) return;
            try
            {
                if (DateTime.UtcNow >= _encExpiryUtc)
                {
                    var desc = _effectDesc;
                    RestoreEncounters(_mem);
                    ended = desc ?? "encounter";
                }
                else
                {
                    if (_rateEffect && _mem.ReadU32(Ff8Addresses.FieldEncRatePtr) != (uint)_ratePtr)
                        _rateEffect = false; // field changed; the new field loaded its own rate
                    if (_wmEffect) BoostWorldMap(_mem);
                }
            }
            catch (MemoryAccessException) { /* try again next tick */ }
        }
        if (ended != null) EffectEnded?.Invoke(ended);
    }

    /// <summary>
    /// Doubles the world-map step accumulator: whatever it gained since the last tick is added again.
    /// The game adds 16 per step and triggers its roll once the value passes 0x100.
    /// </summary>
    private void BoostWorldMap(ProcessMemory m)
    {
        var cur = m.ReadU16(Ff8Addresses.WmEncMeter);
        if (cur == _wmLast) return; // standing still
        if (cur > _wmLast && cur - _wmLast <= 1024)
        {
            var boosted = (ushort)Math.Min(0xFFFF, cur + (cur - _wmLast));
            m.WriteU16(Ff8Addresses.WmEncMeter, boosted);
            _wmLast = boosted;
        }
        else
        {
            _wmLast = cur; // reset after a roll, or a jump we shouldn't amplify
        }
    }

    // ---------- overlay snapshot ----------

    /// <summary>
    /// Level from the savemap EXP (u32 at +0x04 of the character struct): 1,000 EXP per level, level 1 at 0 EXP,
    /// level 100 at 99,000 EXP.
    /// </summary>
    private static int LevelOf(ProcessMemory m, int ordinal)
    {
        if (ordinal < 0 || ordinal >= 8) return 0;
        var exp = m.ReadU32(Ff8Addresses.PartyStructBase + ordinal * Ff8Addresses.PartyStructStride + Ff8Addresses.CharExp);
        return (int)Math.Clamp(exp / 1000 + 1, 1, 100);
    }

    public GameSnapshot Snapshot()
    {
        lock (_lock)
        {
            var party = new List<PartyMemberView>();
            if (!AttachLocked()) return new GameSnapshot(false, false, 0, party, null, 0);
            var m = _mem!;
            try
            {
                var battle = InBattle(m);
                var gil = m.ReadU32(Ff8Addresses.Gil);
                if (battle)
                {
                    for (var s = 0; s < 3; s++)
                    {
                        var a = SlotAddr(s);
                        var ordinal = m.ReadU8(a + Ff8Addresses.SlotComFileId);
                        var max = m.ReadU32(a + Ff8Addresses.SlotMaxHp);
                        if (ordinal >= 8 || max == 0 || max > 9999) continue;
                        _maxHp[ordinal] = max;
                        party.Add(new PartyMemberView(NameOf(ordinal), (int)m.ReadU32(a + Ff8Addresses.SlotCurrentHp), (int)max, ordinal, LevelOf(m, ordinal), s));
                    }
                }
                else
                {
                    var slots = FieldSlots(m);
                    for (var slot = 0; slot < slots.Length; slot++)
                    {
                        var ordinal = slots[slot];
                        if (ordinal < 0) continue;
                        var hp = m.ReadU16(Ff8Addresses.PartyStructBase + ordinal * Ff8Addresses.PartyStructStride);
                        party.Add(new PartyMemberView(NameOf(ordinal), hp, (int)_maxHp[ordinal], ordinal, LevelOf(m, ordinal), slot));
                    }
                }

                var left = _effectLabel == null ? 0 : Math.Max(0, (int)Math.Ceiling((_encExpiryUtc - DateTime.UtcNow).TotalSeconds));
                return new GameSnapshot(true, battle, gil, party, left > 0 ? _effectLabel : null, left,
                    m.ReadU32(Ff8Addresses.PlayTimeSeconds), m.ReadU16(Ff8Addresses.PlaceId) + 1);
            }
            catch (MemoryAccessException)
            {
                return new GameSnapshot(true, false, 0, party, null, 0);
            }
        }
    }

    public void Shutdown()
    {
        lock (_lock)
        {
            try { if (_mem != null && _mem.IsAlive) RestoreEncounters(_mem); }
            catch (MemoryAccessException) { }
            _mem?.Dispose();
            _mem = null;
        }
    }

    // ---------- diagnostics ----------

    /// <summary>Dumps what the app sees so the addresses can be sanity-checked against the real game.</summary>
    public string Probe()
    {
        lock (_lock)
        {
            if (!AttachLocked()) return "FF8_EN process not found. Start the game first.";
            var m = _mem!;
            var sb = new StringBuilder();
            try
            {
                sb.AppendLine($"Module base      : 0x{m.ModuleBase:X}");
                sb.AppendLine($"Module state     : {m.ReadU16(Ff8Addresses.ModuleState)} (3 or 4 = battle)");
                sb.AppendLine($"Gil              : {m.ReadU32(Ff8Addresses.Gil):N0}");
                var party = FieldParty(m);
                sb.AppendLine($"Party order      : {string.Join(", ", party.Select(NameOf))}  (raw: {BitConverter.ToString(m.ReadBytesAbs(m.ModuleBase + Ff8Addresses.PartyOrder, 4))})");
                for (var i = 0; i < 8; i++)
                {
                    var addr = Ff8Addresses.PartyStructBase + i * Ff8Addresses.PartyStructStride;
                    var exp = m.ReadU32(addr + Ff8Addresses.CharExp);
                    sb.AppendLine($"  {NameOf(i),-8} field HP: {m.ReadU16(addr)}  EXP: {exp}  Lv~{LevelOf(m, i)}  weapon byte: {m.ReadU8(addr + Ff8Addresses.CharWeapon)}");
                }
                var igt = m.ReadU32(Ff8Addresses.PlayTimeSeconds);
                var area = m.ReadU16(Ff8Addresses.LastAreaVar);
                var place = m.ReadU16(Ff8Addresses.PlaceId);
                sb.AppendLine($"Place id (new)   : {place}  name: {GameAssets.AreaName(place + 1) ?? "(unknown)"}  (expect B-Garden Hall=70, Front Gate=65, Fire Cavern=92)");
                sb.AppendLine($"Play time        : {igt}s = {igt / 3600:00}:{igt / 60 % 60:00}:{igt % 60:00}  (compare with the in-game clock)");
                sb.AppendLine($"Area id          : {area}  name: {GameAssets.AreaName(area) ?? "(unknown / names not loaded)"}  (compare with the menu's location)");
                sb.AppendLine($"Area candidates  : preview loc id {m.ReadU16(Ff8Addresses.PreviewLocationId)}, current field {m.ReadU16(Ff8Addresses.CurrentFieldId)}, previous field {m.ReadU16(Ff8Addresses.PreviousFieldId)}");
                var fieldName = m.ReadBytesAbs(m.ModuleBase + Ff8Addresses.FieldNameString, 12);
                sb.AppendLine($"Field name       : {System.Text.Encoding.ASCII.GetString(fieldName.TakeWhile(b => b >= 0x20 && b < 0x7F).ToArray())}");
                sb.AppendLine($"Area names loaded: {GameAssets.AreaNameCount}");
                sb.AppendLine($"Encounter flags  : 0x{m.ReadU8(Ff8Addresses.EncounterFlags):X2}");
                var ptr = m.ReadU32(Ff8Addresses.FieldEncRatePtr);
                sb.AppendLine($"Enc-rate pointer : 0x{ptr:X}");
                if (ptr >= m.ModuleBase && ptr < m.ModuleBase + 0x2000000)
                    sb.AppendLine($"Enc-rate byte    : {m.ReadU8Abs(ptr)}");
                sb.AppendLine($"WM enc meter     : {m.ReadU16(Ff8Addresses.WmEncMeter)}  (walk on the world map and probe repeatedly: should climb ~16/tick)");
                sb.AppendLine($"WM danger value  : {m.ReadU8(Ff8Addresses.WmDangerValue)}   limit: {m.ReadU8(Ff8Addresses.WmDangerLimit)}");
                for (var s = 0; s < 3; s++)
                {
                    var a = SlotAddr(s);
                    sb.AppendLine($"Battle slot {s}   : id={m.ReadU8(a + Ff8Addresses.SlotComFileId)} hp={m.ReadU32(a + Ff8Addresses.SlotCurrentHp)}/{m.ReadU32(a + Ff8Addresses.SlotMaxHp)}");
                }
            }
            catch (MemoryAccessException ex)
            {
                sb.AppendLine("Read failed: " + ex.Message);
            }
            return sb.ToString();
        }
    }
}