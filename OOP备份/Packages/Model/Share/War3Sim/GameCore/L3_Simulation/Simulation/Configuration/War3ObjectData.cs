﻿using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ET.Tables;
using ET.OpenWC3.War3Formats.Text;

namespace ET.OpenWC3.Game;


[EnableClass]
public sealed class War3ObjectData
{
    // war3map.w3i editor build, not its format version or the running client version.
    // Unknown metadata must not opt a map into pre-6000 compatibility.
    public uint? MapEditorBuild => Compatibility.EditorBuild;
    public War3MapCompatibility Compatibility { get; private set; } = War3MapCompatibility.Default;

    // SLK 文件 → id 列名
    [StaticField]
    internal static readonly (string file, string idCol)[] SlkTables =
    {
        (@"Units\UnitData.slk", "unitID"),
        (@"Units\UnitBalance.slk", "unitBalanceID"),
        (@"Units\UnitWeapons.slk", "unitWeapID"),
        (@"Units\UnitAbilities.slk", "unitAbilID"),
        (@"Units\UnitUI.slk", "unitUIID"),
    };
    // 6 族 TXT（UnitFunc + UnitStrings）
    [StaticField]
    internal static readonly string[] TxtRaces = { "Campaign", "Human", "Neutral", "NightElf", "Orc", "Undead" };

    internal readonly Dictionary<string, UnitTypeData> _units = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, string> _unitIdAliases = new(StringComparer.OrdinalIgnoreCase);
    // UnitUI.slk's internal name is used by JASS ("marketplace"). UnitStrings
    // later overwrites the case-insensitive Name field with a localized label.
    internal readonly Dictionary<string,string> _unitScriptNames = new(StringComparer.OrdinalIgnoreCase);

    internal War3ObjectData(War3GameDataSource source)
    {
        Source = source;
        Compatibility = source.Compatibility;
    }

    internal readonly Dictionary<string, string> _triggerStrings = new(StringComparer.OrdinalIgnoreCase);
    internal readonly Dictionary<string, AbilityTypeData> _abilities = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, BuffTypeData> _buffs = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, ItemTypeData> _items = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, DestructableTypeData> _destructables = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, UpgradeTypeData> _upgrades = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, War3TypeData> _commands = new(StringComparer.Ordinal);
    /// <summary>地图物体表里没能解析出字段名的 4 字符代码(去重, 仅用于日志)。
    /// 未解析 = 该条覆盖被丢弃, 必须可观测, 否则表现为"地图改了没效果"。</summary>
    [StaticField]

    public EntityRef<War3GameDataSource> Source { get; private set; }

    internal static string TruncateForDiag(string value) =>
        value.Length <= 24 ? value : value[..24] + "…";


    public bool TryGet(string typeId, out UnitTypeData data)
    {
        if (_units.TryGetValue(typeId ?? "", out data)) return true;
        return typeId != null && _unitIdAliases.TryGetValue(typeId, out string canonical)
            && _units.TryGetValue(canonical, out data);
    }
    public UnitTypeData Get(string typeId) => TryGet(typeId, out var d) ? d : null;
    public IReadOnlyCollection<UnitTypeData> Units => _units.Values;

    public IReadOnlyCollection<AbilityTypeData> Abilities => _abilities.Values;
    public IReadOnlyCollection<BuffTypeData> Buffs => _buffs.Values;
    public bool TryGetAbility(string typeId, out AbilityTypeData data) => _abilities.TryGetValue(typeId ?? "", out data);
    public AbilityTypeData GetAbility(string typeId) => TryGetAbility(typeId, out var data) ? data : null;
    public bool TryGetBuff(string typeId, out BuffTypeData data) => _buffs.TryGetValue(typeId ?? "", out data);
    public BuffTypeData GetBuff(string typeId) => TryGetBuff(typeId, out var data) ? data : null;
    public ItemTypeData GetItem(string typeId) => _items.TryGetValue(typeId??"",out var data)?data:null;
    public DestructableTypeData GetDestructable(string typeId) =>
        _destructables.TryGetValue(typeId??"",out var data)?data:null;
    public UpgradeTypeData GetUpgrade(string typeId) =>
        _upgrades.TryGetValue(typeId??"",out var data)?data:null;
    public War3TypeData GetCommand(string typeId) =>
        _commands.TryGetValue(typeId??"",out var data)?data:null;
    public IReadOnlyCollection<ItemTypeData> Items => _items.Values;
    public IReadOnlyCollection<DestructableTypeData> Destructables => _destructables.Values;
    public IReadOnlyCollection<UpgradeTypeData> Upgrades => _upgrades.Values;
    internal readonly struct FieldMetadata
    {
        public readonly string Field;
        public readonly int Index;
        public readonly int DataPointer;

        public FieldMetadata(string Field, int Index, int DataPointer = 0)
        {
            this.Field = Field;
            this.Index = Index;
            this.DataPointer = DataPointer;
        }
    }

    internal readonly Dictionary<string,Dictionary<string,FieldMetadata>> _runtimeMetadata = new();
}

public sealed class UnitTypeData : War3TypeData
{
    public float GetFloat(string field, float fallback)
        => Fields.TryGetValue(field, out string v)
            ? RuntimeObjectNumbers.ReadFloat(v, fallback) : fallback;

    public int GetInt(string field, int fallback)
        => Fields.TryGetValue(field, out string v)
            ? RuntimeObjectNumbers.ReadInt(v, fallback) : fallback;

    // 单位 soundset 名 (UnitData.slk usnd 列): 解析 UnitAckSounds.slk 行 key。列名历史上有 usnd/unitSound, 都试。
    public string SoundSet =>
        Fields.TryGetValue("usnd", out string v) && !string.IsNullOrWhiteSpace(v) ? v
        : Fields.TryGetValue("unitSound", out string v2) ? v2 : null;

    // 声音护甲材质 (UnitData.slk uarm 列, 值如 Flesh/Wood/Metal/Stone/Ethereal): 战斗命中音 key 后缀。
    // 基线 SLK 多无此列, 仅地图 mod 设置; 为空时由调用方按 IsBuilding 推导默认。
    public string ArmorType
    {
        get
        {
            if (Fields.TryGetValue("uarm", out string v) && !string.IsNullOrWhiteSpace(v) && v != "_") return v;
            if (Fields.TryGetValue("armor", out string v2) && !string.IsNullOrWhiteSpace(v2) && v2 != "_") return v2;
            return null;
        }
    }

    // 单位移动循环音标签 (UnitData.slk movementSoundLabel 列): 移动时播循环音(脚步/引擎)。
    public string MovementSoundLabel =>
        Fields.TryGetValue("movementSoundLabel", out string v) && !string.IsNullOrWhiteSpace(v) && v != "_" ? v : null;

    // 建筑循环音标签 (UnitData.slk buildingSoundLabel 列): 建筑存在时持续播(如熔炉)。
    public string BuildingSoundLabel =>
        Fields.TryGetValue("buildingSoundLabel", out string v) && !string.IsNullOrWhiteSpace(v) && v != "_" ? v : null;
}
