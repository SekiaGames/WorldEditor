﻿using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ET.Tables;
using ET.OpenWC3.War3Formats.Text;

namespace ET.OpenWC3.Game;

// 对标 Java StandardObjectData.getStandardUnits：全量读取 6 族 *UnitFunc.txt/*UnitStrings.txt
// + UnitAbilities/UnitBalance/UnitData/UnitUI/UnitWeapons.slk，按 typeId 合并到 UnitTypeData。
// Game.dll 1.27: resolve each SLK/TXT file from the mounted archive stack,
// then query map/campaign custom modifications above those database values.

[EnableClass]
public sealed class War3ObjectData
{
    // war3map.w3i editor build, not its format version or the running client version.
    // Unknown metadata must not opt a map into pre-6000 compatibility.
    public uint? MapEditorBuild => Compatibility.EditorBuild;
    public War3MapCompatibility Compatibility { get; private set; } = War3MapCompatibility.Default;

    // SLK 文件 → id 列名
    [StaticField]
    static readonly (string file, string idCol)[] SlkTables =
    {
        (@"Units\UnitData.slk", "unitID"),
        (@"Units\UnitBalance.slk", "unitBalanceID"),
        (@"Units\UnitWeapons.slk", "unitWeapID"),
        (@"Units\UnitAbilities.slk", "unitAbilID"),
        (@"Units\UnitUI.slk", "unitUIID"),
    };
    // 6 族 TXT（UnitFunc + UnitStrings）
    [StaticField]
    static readonly string[] TxtRaces = { "Campaign", "Human", "Neutral", "NightElf", "Orc", "Undead" };

    readonly Dictionary<string, UnitTypeData> _units = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _unitIdAliases = new(StringComparer.OrdinalIgnoreCase);
    // UnitUI.slk's internal name is used by JASS ("marketplace"). UnitStrings
    // later overwrites the case-insensitive Name field with a localized label.
    readonly Dictionary<string,string> _unitScriptNames = new(StringComparer.OrdinalIgnoreCase);

    public string ResolveUnitScriptName(string name)
        => name!=null&&_unitScriptNames.TryGetValue(name,out string id)?id:null;
    readonly Dictionary<string, string> _triggerStrings = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, AbilityTypeData> _abilities = new(StringComparer.Ordinal);
    readonly Dictionary<string, BuffTypeData> _buffs = new(StringComparer.Ordinal);
    readonly Dictionary<string, ItemTypeData> _items = new(StringComparer.Ordinal);
    readonly Dictionary<string, DestructableTypeData> _destructables = new(StringComparer.Ordinal);
    readonly Dictionary<string, UpgradeTypeData> _upgrades = new(StringComparer.Ordinal);
    readonly Dictionary<string, War3TypeData> _commands = new(StringComparer.Ordinal);
    /// <summary>地图物体表里没能解析出字段名的 4 字符代码(去重, 仅用于日志)。
    /// 未解析 = 该条覆盖被丢弃, 必须可观测, 否则表现为"地图改了没效果"。</summary>
    [StaticField]
    static readonly HashSet<string> _unresolvedFieldCodes = new(StringComparer.Ordinal);

    public EntityRef<War3GameDataSource> Source { get; private set; }

    public static War3ObjectData Load(War3GameDataSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var data = new War3ObjectData { Source = source };
        data.Compatibility = source.Compatibility;
        foreach (var (file, idCol) in SlkTables)
        {
            if (source.TryGetDatabaseBinaryTable(file, out BinaryTable table))
            {
                data.MergeBinarySlk(table, idCol);
            }
            else
            {
                string text = ReadDatabaseText(source, file, out bool custom);
                data.MergeSlk(text, idCol, authoritative: custom);
            }
        }
        foreach (string race in TxtRaces)
        foreach (string kind in new[] { "UnitFunc", "UnitStrings" })
        {
            string path = $@"Units\{race}{kind}.txt";
            if (source.TryGetDatabaseBinaryTable(path, out BinaryTable table))
            {
                data.MergeBinaryTxt(table);
            }
            else
            {
                string text = ReadDatabaseText(source, path, out bool custom);
                data.MergeTxt(text, authoritative: custom);
            }
        }
        data.LoadStandardTypedData(source);
        data._runtimeMetadata["UnitLegacy"] = LoadMetadata(source, @"Units\UnitMetaData.slk");
        data._runtimeMetadata["Ability"] = LoadMetadata(source, @"Units\AbilityMetaData.slk");
        data._runtimeMetadata["Item"] = LoadItemFieldCodes(source);
        data.MergeMapObjectData(source);
        data.CloseStockResearchLists();
        data.CloseStructureAbilityLists();
        {}
        // ★ 商店售卖字段的落地情况(诊断 D-STOCK, 2026-10-06)。
        //   症状"所有商店什么都不卖"时, 光看上面的总数完全看不出问题 ——
        //   单位数正常、单位表也读到了, 但售卖清单可能已在合并中被清空。
        //   这里按 rawcode 列出真正带售卖数据的对象及其来源层级, 一眼能区分:
        //     · 一个都没有        ⇒ 售卖被整体清空(合并逻辑问题)
        //     · 有但数量远少于地图声明 ⇒ 部分被清(段间互相清空)
        //     · 数量与地图一致     ⇒ 合并没问题, 症结在商店/库存消费侧
        //   [D-STOCK] 与其它 [xxx] 诊断同走 RuntimeDiagnostics 的条件编译通道,
        //   不额外加门控(该类型没有 Enabled 属性, 用 [Conditional("DEBUG")] 控制)。
        {
            int withUnits = 0, withItems = 0;
            var sample = new List<string>();
            foreach (var pair in data._units)
            {
                string sellUnits = pair.Value.GetString("Sellunits", "");
                string sellItems = pair.Value.GetString("Sellitems", "");
                string makeItems = pair.Value.GetString("Makeitems", "");
                if (sellUnits.Length == 0 && sellItems.Length == 0 && makeItems.Length == 0)
                    continue;
                if (sellUnits.Length > 0) withUnits++;
                if (sellItems.Length > 0 || makeItems.Length > 0) withItems++;
                if (sample.Count < 12)
                    sample.Add($"{pair.Key}(u:{TruncateForDiag(sellUnits)} i:{TruncateForDiag(
                        sellItems.Length > 0 ? sellItems : makeItems)})");
            }
            {}
        }
        return data;
    }

    static string TruncateForDiag(string value) =>
        value.Length <= 24 ? value : value[..24] + "…";

    void CloseStockResearchLists()
    {
        // The 1.27 data exposes Banshee training as upgrade Ruba and both
        // Banshee spells require it, but utod's Researches field omits it.
        // Game.dll still presents and accepts this caster-training research.
        // Restore that derived stock entry centrally so player UI and AI use
        // the same legal research list.
        AddDerivedStockResearch("utod","uban","Ruba");

        // The same flattened 1.27 tables omit Destroyer Form from the
        // Slaughterhouse research list. Game.dll derives the button from the
        // Obsidian Statue/Destroyer tech family; without that closure AMAI can
        // request Rusp forever but no owned building can accept it.
        AddDerivedStockResearch("uslh","uobs","Rusp");
    }

    void CloseStructureAbilityLists()
    {
        // 1.27 的 UnitAbilities.slk 把城镇大厅写成 Abdl,Argl，主城/城堡才是
        // Abdl,Amic,Argl。客户端的城镇大厅从落地起就带战斗号召按钮
        // (HumanAbilityFunc.txt: Buttonpos=1,2 / Unbuttonpos=2,2)，缺了它
        // 一级人族叫不动民兵 —— Sim 侧 CanUseHall 也要求大厅持有 Amic。
        // 同族的死灵城(unpl)同样只有一级没 Afr2，但死灵城本身没有武器，
        // 霜冻攻击对它是无效条目，不要一起补。
        AddDerivedStructureAbility("htow","Amic");
    }

    void AddDerivedStructureAbility(string buildingRawcode,string abilityRawcode)
    {
        UnitTypeData building=Get(buildingRawcode);
        if(building==null||GetAbility(abilityRawcode)==null)return;
        string[] abilities=SplitRawcodes(building.GetString("abilList","")).ToArray();
        if(abilities.Contains(abilityRawcode,StringComparer.OrdinalIgnoreCase))return;
        building.Fields["abilList"]=string.Join(',',abilities.Append(abilityRawcode));
    }

    void AddDerivedStockResearch(string buildingRawcode,string trainedRawcode,
        string upgradeRawcode)
    {
        UnitTypeData building=Get(buildingRawcode);
        if(building==null||GetUpgrade(upgradeRawcode)==null
            ||!SplitRawcodes(building.GetString("Trains","")).Contains(trainedRawcode,
                StringComparer.OrdinalIgnoreCase))return;
        string[] researches=SplitRawcodes(building.GetString("Researches","")).ToArray();
        if(researches.Contains(upgradeRawcode,StringComparer.OrdinalIgnoreCase))return;
        building.Fields["Researches"]=string.Join(',',researches.Append(upgradeRawcode));
    }

    static IEnumerable<string> SplitRawcodes(string value)=>
        (value??"").Split(',',StringSplitOptions.RemoveEmptyEntries
            |StringSplitOptions.TrimEntries);

    public bool TryGet(string typeId, out UnitTypeData data)
    {
        if (_units.TryGetValue(typeId ?? "", out data)) return true;
        return typeId != null && _unitIdAliases.TryGetValue(typeId, out string canonical)
            && _units.TryGetValue(canonical, out data);
    }
    public UnitTypeData Get(string typeId) => TryGet(typeId, out var d) ? d : null;
    public IReadOnlyCollection<UnitTypeData> Units => _units.Values;

    // 物编字段引用: <对象原始码,字段名>。例 "<Aplp,Dur1>" = 能力 Aplp 的 Dur1(持续时间),
    // "<Aplp,DataB1>" = 其等级1 的数据B1(恢复魔法值)。原版会把它就地替换成被引用
    // 对象里那个字段的实际值; 此前完全不解析, 标记被原样显示在提示框里(表现为
    // "技能数值读取不到")。引用可以嵌在文本中间, 所以必须全局替换而非整串匹配。
    [StaticField]
    static readonly System.Text.RegularExpressions.Regex FieldReference =
        new(@"<(?<id>[^,<>\s]{1,4}),(?<field>[^<>\s]+)>",
            System.Text.RegularExpressions.RegexOptions.Compiled
                | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public string ResolveString(string value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? "";
        if (value.StartsWith("TRIGSTR_", StringComparison.OrdinalIgnoreCase)
            && _triggerStrings.TryGetValue(value, out string resolved))
            return resolved;
        if (value.IndexOf('<') < 0) return value;
        // 解析不到就保留原样, 绝不吞掉文本。
        return FieldReference.Replace(value, match =>
            LookupFieldValue(match.Groups["id"].Value, match.Groups["field"].Value)
                ?? match.Value);
    }

    // 同一个 4 字母原始码可能落在不同表(能力/物品/buff/升级/单位), 依次查。
    string LookupFieldValue(string rawcode,string field)
    {
        if (GetAbility(rawcode)?.Fields.TryGetValue(field, out string value) == true) return value;
        if (GetItem(rawcode)?.Fields.TryGetValue(field, out value) == true) return value;
        if (GetBuff(rawcode)?.Fields.TryGetValue(field, out value) == true) return value;
        if (GetUpgrade(rawcode)?.Fields.TryGetValue(field, out value) == true) return value;
        if (Get(rawcode)?.Fields.TryGetValue(field, out value) == true) return value;
        return null;
    }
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
    public ObjectDataBuff CreateBuff(string typeId, int level, UnitLegacy caster = null,
        Ability sourceAbility = null, float? duration = null)
    {
        var data = GetBuff(typeId);
        if (data == null) return null;
        var buff = new ObjectDataBuff();
        buff.BindBuffObjectData(typeId, data, level, caster, sourceAbility);
        if (duration.HasValue) buff.Duration = Math.Max(0f, duration.Value);
        return buff;
    }

    UnitTypeData GetOrCreate(string typeId)
    {
        if (!_units.TryGetValue(typeId, out var d))
        {
            d = new UnitTypeData { Id = typeId, BaseId = typeId };
            _units[typeId] = d;
            _unitIdAliases.TryAdd(typeId, typeId);
        }
        return d;
    }

    void MergeBinarySlk(BinaryTable table, string idColName)
    {
        if (table == null) return;
        int idCol = BinaryHeader(table, idColName, "unitID");
        if (idCol < 0) return;
        int nameCol = idColName == "unitUIID" ? table.ColumnIndex("name") : -1;
        for (int r = 0; r < table.RowCount; r++)
        {
            string typeId = table.GetCell(r, idCol);
            if (string.IsNullOrWhiteSpace(typeId) || typeId == "_") continue;
            var ud = GetOrCreate(typeId);
            if (nameCol >= 0)
            {
                string scriptName = table.GetCell(r, nameCol);
                if (!string.IsNullOrWhiteSpace(scriptName) && scriptName != "_")
                    _unitScriptNames.TryAdd(scriptName, typeId);
            }
            for (int c = 0; c < table.ColumnCount; c++)
            {
                string val = table.GetCell(r, c);
                MergeField(ud, table.ColumnHeaders[c], val, false);
            }
        }
    }

    static int BinaryHeader(BinaryTable table, params string[] names)
    {
        foreach (string name in names)
        {
            int idx = table.ColumnIndex(name);
            if (idx >= 0) return idx;
        }
        return -1;
    }

    void MergeBinaryTxt(BinaryTable table)
    {
        if (table == null) return;
        if (table.DimensionCount == 2)
        {
            for (int r = 0; r < table.RowCount; r++)
            {
                string typeId = table.RowKey0(r);
                if (string.IsNullOrWhiteSpace(typeId)) continue;
                var ud = GetOrCreate(typeId);
                var row = table.Rows[r];
                for (int c = 0; c < table.ColumnCount; c++)
                {
                    int poolIdx = row.CellIndices[c];
                    if (poolIdx < 0) continue;
                    MergeField(ud, table.ColumnHeaders[c], table.PoolString(poolIdx), false);
                }
            }
            return;
        }
        foreach (KeyValuePair<string, string> pair in table.EnumerateFlatPairs())
        {
            int dot = pair.Key.LastIndexOf('.');
            if (dot <= 0) continue;
            string typeId = pair.Key[..dot];
            if (string.IsNullOrWhiteSpace(typeId)) continue;
            var ud = GetOrCreate(typeId);
            MergeField(ud, pair.Key[(dot + 1)..], pair.Value, false);
        }
    }

    void MergeSlk(string text, string idColName, bool authoritative = false)
    {
        var cells = War3SlkReader.ParseSylk(text);
        var headers = War3SlkReader.Headers(cells);
        int idCol = War3SlkReader.Header(headers, idColName, "unitID");
        if (idCol == 0) return;
        foreach (var pair in cells.Where(p => p.Key.x == idCol && p.Key.y > 1))
        {
            string typeId = pair.Value;
            if (string.IsNullOrWhiteSpace(typeId) || typeId == "_") continue;
            var ud = GetOrCreate(typeId);
            if(idColName=="unitUIID")
            {
                string scriptName=War3SlkReader.Read(cells,headers,pair.Key.y,"name");
                if(!string.IsNullOrWhiteSpace(scriptName)&&scriptName!="_")
                    _unitScriptNames.TryAdd(scriptName,typeId);
            }
            foreach (var h in headers)
            {
                string val = War3SlkReader.Read(cells, headers, pair.Key.y, h.Key);
                MergeField(ud, h.Key, val, authoritative);
            }
        }
    }

    void MergeTxt(string text, bool authoritative = false)
    {
        MergeTxtCore(text, authoritative);
    }

    /// <summary>
    /// 供诊断回归直接驱动合并层的入口(不碰 MPQ/W3U 解析)。
    /// 存在意义: "UnitFunc 段写 Sellunits / UnitStrings 段路过不清空" 这类
    /// 顺序敏感行为无法用成品地图稳定复现, 必须在合并层直接断言。
    /// </summary>
    internal void MergeTxtForTest(string text, bool authoritative = false)
        => MergeTxtCore(text, authoritative);

    void MergeTxtCore(string text, bool authoritative)
    {
        var segs = War3SlkReader.ParseTxt(text);
        foreach (var seg in segs)
        {
            string typeId = seg.Key;
            if (string.IsNullOrWhiteSpace(typeId)) continue;
            var ud = GetOrCreate(typeId);

            // Each profile field is independent (Game.dll 1.27: 0x6f338a20,
            // Makeitems +0x204, Sellunits +0x1d4, Sellitems +0x1ec).
            // Another file/section may provide the other lists for this rawcode.
            // Only an explicitly authored blank clears a field via MergeField;
            // declaring one stock list must never erase its sibling lists.
            foreach (var f in seg.Value)
                MergeField(ud, f.Key, f.Value, authoritative);
        }
    }

    // Different database files contribute different columns. Same-name files
    // have already been resolved to one archive. Map-local flattened tables are
    // authoritative for authored fields: a blank or '_' means the field has no
    // value and must clear standard-object data left under the same rawcode.
    static void MergeField(War3TypeData data, string field, string value,
        bool authoritative)
    {
        if (!string.IsNullOrEmpty(value) && value != "_")
            data.SetField(field, value);
        else if (authoritative)
            data.SetField(field, "");
    }

    static string ReadDatabaseText(War3GameDataSource source, string path, out bool custom)
        => source.TryReadDatabaseText(path, out byte[] data, out custom)
            ? War3TextEncoding.DecodeProfile(data) : "";

    void LoadStandardTypedData(War3GameDataSource source)
    {
        void Slk<T>(string path, Dictionary<string,T> target) where T:War3TypeData,new()
        {
            if (source.TryGetDatabaseBinaryTable(path, out BinaryTable table))
            {
                MergeBinaryTypedSlk(table, target);
                return;
            }
            string text=ReadDatabaseText(source,path,out bool custom);
            MergeTypedSlk(text,target,authoritative:custom);
        }
        void Txt<T>(string path, Dictionary<string,T> target) where T:War3TypeData,new()
        {
            if (source.TryGetDatabaseBinaryTable(path, out BinaryTable table))
            {
                MergeBinaryTypedTxt(table, target);
                return;
            }
            string text=ReadDatabaseText(source,path,out bool custom);
            MergeTypedTxt(text,target,authoritative:custom);
        }
        Slk(@"Units\AbilityData.slk",_abilities);
        Slk(@"Units\AbilityBuffData.slk",_buffs);
        Slk(@"Units\ItemData.slk",_items);
        Slk(@"Units\DestructableData.slk",_destructables);
        Slk(@"Units\UpgradeData.slk",_upgrades);
        Txt(@"Units\ItemFunc.txt",_items);
        Txt(@"Units\ItemStrings.txt",_items);
        Txt(@"Units\CommandFunc.txt",_commands);
        Txt(@"Units\CommandStrings.txt",_commands);
        foreach(string race in TxtRaces)
        foreach(string kind in new[]{"UpgradeFunc","UpgradeStrings"})
            Txt($@"Units\{race}{kind}.txt",_upgrades);
        // Native variant inheritance: a variant row (Abu5, code=Abur) reads
        // uncovered fields through its code base row. The variant's own SLK
        // row only carries the fields it overrides (Dur1=1.45); without this
        // backfill UnitID/DataA are missing and Burrow morphs nowhere (item 09).
        // "_" cells never merge, so absent keys are the inherited ones; explicit
        // authoritative empty strings stay untouched (ContainsKey keeps them).
        BackfillCodeVariants(_abilities);
        BackfillCodeVariants(_buffs);
        BackfillCodeVariants(_upgrades);
        BackfillCodeVariants(_items);
        BackfillCodeVariants(_destructables);
        foreach (string race in TxtRaces.Prepend("Common").Append("Item"))
        foreach (string kind in new[] { "AbilityFunc", "AbilityStrings" })
        {
            string path = $@"Units\{race}{kind}.txt";
            if (source.TryGetDatabaseBinaryTable(path, out BinaryTable table))
            {
                MergeBinaryAbilityText(table);
            }
            else
            {
                string text=ReadDatabaseText(source,path,out bool custom);
                MergeAbilityText(text,authoritative:custom);
            }
        }
    }

    static void MergeBinaryTypedSlk<T>(BinaryTable table, Dictionary<string, T> target) where T : War3TypeData, new()
    {
        if (table == null) return;
        int idColumn = BinaryHeader(table, "alias", "Alias", "buffID", "abilityID",
            "itemID", "DestructableID", "destructableID", "upgradeid", "upgradeID", "ID");
        if (idColumn < 0) return;
        for (int r = 0; r < table.RowCount; r++)
        {
            string id = table.GetCell(r, idColumn);
            if (string.IsNullOrWhiteSpace(id) || id == "_") continue;
            if (!target.TryGetValue(id, out var data))
            {
                data = new T { Id = id, BaseId = id };
                target[id] = data;
            }
            for (int c = 0; c < table.ColumnCount; c++)
            {
                MergeField(data, table.ColumnHeaders[c], table.GetCell(r, c), false);
            }
        }
    }

    static void MergeBinaryTypedTxt<T>(BinaryTable table, Dictionary<string, T> target) where T : War3TypeData, new()
    {
        if (table == null) return;
        if (table.DimensionCount == 2)
        {
            for (int r = 0; r < table.RowCount; r++)
            {
                string section = table.RowKey0(r);
                if (string.IsNullOrWhiteSpace(section)) continue;
                if (!target.TryGetValue(section, out T data))
                    target[section] = data = new T { Id = section, BaseId = section };
                var row = table.Rows[r];
                for (int c = 0; c < table.ColumnCount; c++)
                {
                    int poolIdx = row.CellIndices[c];
                    if (poolIdx < 0) continue;
                    MergeField(data, table.ColumnHeaders[c], table.PoolString(poolIdx), false);
                }
            }
            return;
        }
        foreach (KeyValuePair<string, string> pair in table.EnumerateFlatPairs())
        {
            int dot = pair.Key.LastIndexOf('.');
            if (dot <= 0) continue;
            string section = pair.Key[..dot];
            if (string.IsNullOrWhiteSpace(section)) continue;
            if (!target.TryGetValue(section, out T data))
                target[section] = data = new T { Id = section, BaseId = section };
            MergeField(data, pair.Key[(dot + 1)..], pair.Value, false);
        }
    }

    void MergeBinaryAbilityText(BinaryTable table)
    {
        if (table == null) return;
        if (table.DimensionCount == 2)
        {
            for (int r = 0; r < table.RowCount; r++)
            {
                string section = table.RowKey0(r);
                if (string.IsNullOrWhiteSpace(section)) continue;
                War3TypeData target = ResolveAbilityOrBuffTarget(section);
                var row = table.Rows[r];
                for (int c = 0; c < table.ColumnCount; c++)
                {
                    int poolIdx = row.CellIndices[c];
                    if (poolIdx < 0) continue;
                    MergeField(target, table.ColumnHeaders[c], table.PoolString(poolIdx), false);
                }
            }
            return;
        }
        foreach (KeyValuePair<string, string> pair in table.EnumerateFlatPairs())
        {
            int dot = pair.Key.LastIndexOf('.');
            if (dot <= 0) continue;
            string section = pair.Key[..dot];
            if (string.IsNullOrWhiteSpace(section)) continue;
            MergeField(ResolveAbilityOrBuffTarget(section), pair.Key[(dot + 1)..], pair.Value, false);
        }
    }

    War3TypeData ResolveAbilityOrBuffTarget(string id)
    {
        if (_buffs.TryGetValue(id, out BuffTypeData buff))
            return buff;
        if (!_abilities.TryGetValue(id, out AbilityTypeData ability))
        {
            ability = new AbilityTypeData { Id = id, BaseId = id };
            _abilities[id] = ability;
        }
        return ability;
    }

    static void MergeTypedSlk<T>(string text, Dictionary<string, T> target,
        bool authoritative = false) where T : War3TypeData, new()
    {
        if (string.IsNullOrEmpty(text)) return;
        var cells = War3SlkReader.ParseSylk(text);
        var headers = War3SlkReader.Headers(cells);
        int idColumn = War3SlkReader.Header(headers, "alias", "Alias", "buffID", "abilityID",
            "itemID", "DestructableID", "destructableID", "upgradeid", "upgradeID", "ID");
        if (idColumn == 0) return;
        foreach (var pair in cells.Where(item => item.Key.x == idColumn && item.Key.y > 1))
        {
            string id = pair.Value;
            if (string.IsNullOrWhiteSpace(id) || id == "_") continue;
            if (!target.TryGetValue(id, out var data))
            {
                data = new T { Id = id, BaseId = id };
                target[id] = data;
            }
            foreach (var header in headers)
            {
                string value = War3SlkReader.Read(cells, headers, pair.Key.y, header.Key);
                MergeField(data, header.Key, value, authoritative);
            }
        }
    }

    static void MergeTypedTxt<T>(string text,Dictionary<string,T> target,
        bool authoritative=false) where T:War3TypeData,new()
    {
        if(string.IsNullOrEmpty(text))return;
        foreach(var section in War3SlkReader.ParseTxt(text))
        {
            if(!target.TryGetValue(section.Key,out T data))
                target[section.Key]=data=new T { Id=section.Key,BaseId=section.Key };
            foreach(var field in section.Value)
                MergeField(data,field.Key,field.Value,authoritative);
        }
    }

    void MergeMapObjectData(War3GameDataSource source, string objectPrefix="war3map")
    {
        if (objectPrefix == "war3map" && source.MapFileExists("war3campaign.w3f"))
            objectPrefix = "war3campaign";
        // Resolved SLK/profiles are the database baseline; custom binary fields
        // sit above it even when the chosen text file came from the inner map.
        var wts = ReadWts(source.ReadMapFile(objectPrefix+".wts"));
        foreach ((string key, string value) in wts)
            _triggerStrings[key] = value;
        MergeMapTable(source.ReadMapFile(objectPrefix+".w3u"), objectPrefix+".w3u", false, _units, _runtimeMetadata["UnitLegacy"], wts);
        MergeMapTable(source.ReadMapFile(objectPrefix+".w3a"), objectPrefix+".w3a", true, _abilities, _runtimeMetadata["Ability"], wts);
        var buffMetadata = LoadMetadata(source, @"Units\AbilityBuffMetaData.slk");
        if (buffMetadata.Count == 0) buffMetadata = LoadMetadata(source, @"Units\BuffMetaData.slk");
        MergeMapTable(source.ReadMapFile(objectPrefix+".w3h"), objectPrefix+".w3h", false, _buffs, buffMetadata, wts);
        MergeMapTable(source.ReadMapFile(objectPrefix+".w3t"), objectPrefix+".w3t",false,_items,
            _runtimeMetadata["Item"],wts);
        MergeMapTable(source.ReadMapFile(objectPrefix+".w3b"), objectPrefix+".w3b",false,_destructables,
            LoadMetadata(source,@"Units\DestructableMetaData.slk"),wts);
        MergeMapTable(source.ReadMapFile(objectPrefix+".w3q"), objectPrefix+".w3q",true,_upgrades,
            LoadMetadata(source,@"Units\UpgradeMetaData.slk"),wts);
    }

    // *AbilityFunc/String.txt 同时承载 [Axxx] 技能段和 [Bxxx] Buff/Effect 段。
    // 必须按 AbilityBuffData.slk 中已经声明的 ID 分流，否则 Buffart/Bufftip 会被
    // 错塞进 ability 表，表现层只能得到空白 Buff 图标。
    void MergeAbilityText(string text, bool authoritative = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (var section in War3SlkReader.ParseTxt(text))
        {
            War3TypeData target;
            if (_buffs.TryGetValue(section.Key, out BuffTypeData buff))
                target = buff;
            else
            {
                if (!_abilities.TryGetValue(section.Key, out AbilityTypeData ability))
                {
                    ability = new AbilityTypeData { Id = section.Key, BaseId = section.Key };
                    _abilities[section.Key] = ability;
                }
                target = ability;
            }
            foreach (var field in section.Value)
                MergeField(target, field.Key, field.Value, authoritative);
        }
    }

    static Dictionary<string, string> ReadWts(byte[] data)
    {
        if (data == null || data.Length == 0) return new(StringComparer.OrdinalIgnoreCase);
        var parsed = ParseWts(data);
        return new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase);
    }

    static Dictionary<string, string> ParseWts(byte[] data)
    {
        var result = new Dictionary<string, string>();
        if (data == null) return result;
        string text = War3TextEncoding.Decode(data);
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        int state = 0;
        int id = 0;
        var value = new StringBuilder();
        foreach (string line in lines)
        {
            if (state == 0)
            {
                if (line.StartsWith("STRING ", StringComparison.Ordinal)
                    && int.TryParse(line[7..].Trim(), out id))
                    state = 1;
            }
            else if (state == 1)
            {
                if (line.StartsWith('{')) state = 2;
            }
            else if (line.StartsWith('}'))
            {
                result["TRIGSTR_" + id.ToString("D3", CultureInfo.InvariantCulture)] =
                    value.ToString();
                value.Clear();
                state = 0;
            }
            else
            {
                if (value.Length > 0) value.Append('\n');
                value.Append(line);
            }
        }
        return result;
    }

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

    readonly Dictionary<string,Dictionary<string,FieldMetadata>> _runtimeMetadata = new();
    internal FieldMetadata? RuntimeField(string family,string code)
    {
        if(Source==null)return null;
        if(!_runtimeMetadata.TryGetValue(family,out var fields))
        {
            fields=family=="Item"?LoadItemFieldCodes(Source):LoadMetadata(
                Source,family=="Ability"?@"Units\AbilityMetaData.slk":@"Units\UnitMetaData.slk");
            _runtimeMetadata[family]=fields;
        }
        return fields.GetValueOrDefault(code);
    }

    static Dictionary<string, FieldMetadata> LoadMetadata(War3GameDataSource source, string path)
    {
        if (source.TryGetDatabaseBinaryTable(path, out BinaryTable table))
        {
            return LoadBinaryMetadata(table);
        }
        string text = ReadDatabaseText(source, path, out _);
        var result = new Dictionary<string, FieldMetadata>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(text)) return result;
        var cells = War3SlkReader.ParseSylk(text);
        var headers = War3SlkReader.Headers(cells);
        int idColumn = War3SlkReader.Header(headers, "ID", "id");
        int fieldColumn = War3SlkReader.Header(headers, "field", "Field");
        if (idColumn == 0 || fieldColumn == 0) return result;
        foreach (var pair in cells.Where(item => item.Key.x == idColumn && item.Key.y > 1))
        {
            string field = cells.TryGetValue((fieldColumn, pair.Key.y), out string value) ? value : "";
            if (!string.IsNullOrWhiteSpace(pair.Value) && !string.IsNullOrWhiteSpace(field))
                result[pair.Value] = new(field, War3SlkReader.ReadInt(cells, headers, pair.Key.y, "index", -1),
                    War3SlkReader.ReadInt(cells, headers, pair.Key.y, "data", 0));
        }
        return result;
    }

    static Dictionary<string, FieldMetadata> LoadBinaryMetadata(BinaryTable table)
    {
        var result = new Dictionary<string, FieldMetadata>(StringComparer.Ordinal);
        if (table == null) return result;
        int idColumn = BinaryHeader(table, "ID", "id");
        int fieldColumn = BinaryHeader(table, "field", "Field");
        if (idColumn < 0 || fieldColumn < 0) return result;
        int indexColumn = table.ColumnIndex("index");
        int dataColumn = table.ColumnIndex("data");
        for (int r = 0; r < table.RowCount; r++)
        {
            string id = table.GetCell(r, idColumn);
            string field = table.GetCell(r, fieldColumn);
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(field)) continue;
            int index = indexColumn >= 0 && int.TryParse(table.GetCell(r, indexColumn), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedIndex)
                ? parsedIndex : -1;
            int data = dataColumn >= 0 && int.TryParse(table.GetCell(r, dataColumn), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedData)
                ? parsedData : 0;
            result[id] = new(field, index, data);
        }
        return result;
    }

    /// <summary>
    /// 物品字段代码表。**war3map.w3t 里存的是 4 字符编辑器代码**(igol/ilum/ides/...),
    /// 必须映射成ItemData.slk 的列名(goldcost/lumbercost/Description/...) 才会生效。
    ///
    /// 坑: `Units\ItemMetaData.slk` 在**三个游戏 MPQ 里都不存在**
    /// (War3Patch / war3 / War3x 用 MpqArchive.FileExists 实测确认, 而
    ///  UnitMetaData / AbilityMetaData / AbilityBuffMetaData / DestructableMetaData /
    ///  UpgradeMetaData / MiscMetaData 全部存在)。缺了它, MergeMapTable 的
    ///  `metadata.TryGetValue(rawField)` 全部落空 -> 自定义物品的**每一个**字段覆盖
    ///  都被静默丢弃(售价/描述/图标/库存/可购买性... 全部退回原版值)。
    ///
    /// 物品与单位的字段代码是**同一套全局代码空间**(igol 就是 goldcost, 见
    /// UnitMetaData.slk 同时收录 igol/ugol 两个码), 所以退回 UnitMetaData.slk 即可:
    /// 对 18 张真实地图统计出的 41 个物品字段代码, UnitMetaData 命中 40 个
    /// (唯一未命中的 ista 保持未解析, 与修复前一致, 不引入新风险)。
    ///
    /// 仍优先用 ItemMetaData.slk: 万一将来某个版本真的带了这个文件, 以它为准。
    /// </summary>
    static Dictionary<string, FieldMetadata> LoadItemFieldCodes(War3GameDataSource source)
    {
        var item=LoadMetadata(source,@"Units\ItemMetaData.slk");
        if(item.Count>0)return item;
        return LoadMetadata(source,@"Units\UnitMetaData.slk");
    }

    static void MergeMapTable<T>(byte[] source, string path, bool extended,
        Dictionary<string, T> target, Dictionary<string, FieldMetadata> metadata,
        Dictionary<string, string> wts) where T : War3TypeData, new()
    {
        if (source is { Length: > 0 })
        {
            var table = War3CustomObjectData.Parse(source, extended);
            foreach (var entry in table.Objects)
            {
                string id = entry.Id;
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (!target.TryGetValue(id, out var data))
                {
                    data = CloneBase(entry.BaseId, id, target);
                    target[id] = data;
                }
                foreach (var modification in entry.Modifications)
                {
                    string rawField = modification.Key.FieldId;
                    bool hasMetadata = metadata.TryGetValue(rawField, out FieldMetadata resolved);
                    if (!hasMetadata)
                    {
                        // 未解析的字段代码 = 该覆盖会被**静默丢弃**。必须留痕,
                        // 否则"地图设了10000金币、商店显示原版价"这类问题无从追查。
                        if (_unresolvedFieldCodes.Add(rawField))
                            {}
                    }
                    string field = hasMetadata ? resolved.Field : rawField;
                    string value = ResolveWts(modification.AsString(), wts);
                    // Upgrade profile index 0 describes the TXT level list. W3Q already
                    // carries the target level, so keep its text as a scalar override.
                    string mergedValue = data is UpgradeTypeData && modification.Key.Level > 0
                        && UpgradeTypeData.IsLevelText(field) ? value
                        : MergeIndexedField(data, field, hasMetadata ? resolved.Index : -1, value,
                            modification.Key.Level, modification.Key.DataPointer);
                    var key = new War3ObjectFieldKey(field, modification.Key.Level, modification.Key.DataPointer);
                    data.SetLevelField(key, mergedValue);
                    data.LevelFields[new(rawField, modification.Key.Level, modification.Key.DataPointer)] = value;
                    if (modification.Key.Level == 0)
                    {
                        // 直接写值(与原实现一致)。
                        //
                        // ★ 撤回上一版"空值就 Remove 两个 key"的改动 —— 那个根因判断
                        //   是错的。实机解析 (1)神之墓地3.4.26.w3x 证明:
                        //     · 该地图**没有 war3map.w3u**, 自定义单位压平到
                        //       map-local `units\unitdata.slk` + 6 族 `*UnitStrings.txt`;
                        //     · `units\unitdata.slk` 只有 24 列表现属性(buffRadius/
                        //       turnRate/propWin/race...), **根本没有 Sellunits 列**;
                        //     · `CampaignUnitStrings.txt` 的 [ndrk] 段只写了 Sellitems,
                        //       **没有 Sellunits**。
                        //   而 [ndrk] 是原版 "Dragon Roost"(中立商店), 原版 UnitFunc.txt
                        //   里 Sellunits='nbdr,nbdk,nbwm'。**售卖清单是"添加制": 地图只声明
                        //   自己额外卖什么, 没声明就继承基线。**
                        //   所以"地图里没有该字段"= 保留原版, 而不是"清空"。
                        //   真正的清空必须由地图显式写空值 —— 那时走 MergeField 的
                        //   authoritative 语义即可, 不该在这里无条件 Remove。
                        data.Fields[field] = mergedValue;
                        data.Fields[rawField] = value;
                    }
                }

                // Original-object entries encode newId as zero, so the binary table only
                // exposes BaseId == Id. Protected maps may instead declare the real native
                // base through a `code` modification (for example A136 -> AHbz). Resolve it
                // after applying modifications, then only backfill fields the map omitted.
                string inheritedBaseId = entry.BaseId;
                if (string.IsNullOrWhiteSpace(inheritedBaseId)
                    || inheritedBaseId.Equals(id, StringComparison.Ordinal))
                {
                    string flattenedBaseId = data.GetString("code", "");
                    if (!string.IsNullOrWhiteSpace(flattenedBaseId)
                        && !flattenedBaseId.Equals(id, StringComparison.Ordinal))
                        inheritedBaseId = flattenedBaseId;
                }
                if (!string.IsNullOrWhiteSpace(inheritedBaseId)
                    && !inheritedBaseId.Equals(id, StringComparison.Ordinal)
                    && target.TryGetValue(inheritedBaseId, out T basis))
                {
                    BackfillCommandCardPositions(data, basis);
                }
            }

        }

        // Some protected maps flatten abilities into map-local SLK/TXT but omit them
        // entirely from war3map.w3a. Their `code` still identifies the native base.
        // Backfill after the whole table is merged so this also covers those entries.
        foreach (T data in target.Values)
        {
            string inheritedBaseId = data.GetString("code", "");
            if (string.IsNullOrWhiteSpace(inheritedBaseId)
                || inheritedBaseId.Equals(data.Id, StringComparison.Ordinal)
                || !target.TryGetValue(inheritedBaseId, out T basis))
                continue;
            BackfillCommandCardPositions(data, basis);
        }
    }

    static void BackfillCommandCardPositions(War3TypeData data, War3TypeData basis)
    {
        foreach (var field in basis.Fields)
            if (IsCommandCardPositionField(field.Key))
                data.Fields.TryAdd(field.Key, field.Value);
        foreach (var field in basis.LevelFields)
            if (IsCommandCardPositionField(field.Key.FieldId))
                data.LevelFields.TryAdd(field.Key, field.Value);
    }

    static bool IsCommandCardPositionField(string field) =>
        field.Equals("Buttonpos", StringComparison.OrdinalIgnoreCase)
        || field.Equals("Unbuttonpos", StringComparison.OrdinalIgnoreCase)
        || field.Equals("Researchbuttonpos", StringComparison.OrdinalIgnoreCase);

    static string MergeIndexedField(War3TypeData data, string field, int index,
        string value, int level, int dataPointer)
    {
        if (index < 0) return value;
        string previous = data.GetString(field, level, dataPointer,
            data.GetString(field, ""));
        var components = previous.Split(',').ToList();
        while (components.Count <= index) components.Add("");
        components[index] = value;
        return string.Join(',', components);
    }

    // Native variant inheritance for stock SLK rows: variant rows carry their
    // `code` column (Abu5 -> Abur) and only override the fields they author.
    // Backfill the keys the variant never set from its code base row.
    static void BackfillCodeVariants<T>(Dictionary<string, T> target)
        where T : War3TypeData, new()
    {
        foreach (T data in target.Values)
        {
            string code = data.GetString("code", "");
            if (string.IsNullOrWhiteSpace(code)
                || code.Equals(data.Id, StringComparison.Ordinal)) continue;
            if (!target.TryGetValue(code, out T basis)) continue;
            foreach (var field in basis.Fields)
                if (!data.Fields.ContainsKey(field.Key))
                    data.Fields[field.Key] = field.Value;
            foreach (var field in basis.LevelFields)
                if (!data.LevelFields.ContainsKey(field.Key))
                    data.LevelFields[field.Key] = field.Value;
        }
    }

    static T CloneBase<T>(string baseId, string id, Dictionary<string, T> target)
        where T : War3TypeData, new()
    {
        var clone = new T { Id = id, BaseId = baseId };
        if (!string.IsNullOrWhiteSpace(baseId) && target.TryGetValue(baseId, out var basis))
        {
            foreach (var field in basis.Fields) clone.Fields[field.Key] = field.Value;
            foreach (var field in basis.LevelFields) clone.LevelFields[field.Key] = field.Value;
            if (clone is AbilityTypeData)
            {
                // Custom abilities have their own technology profile. Copying the
                // native profile's requirements locks Absk-based trigger buttons
                // (e.g. backpack switching) behind the melee Berserker upgrade.
                // Explicit custom areq/arqa modifications are applied afterwards.
                foreach (string field in new[] { "Requires", "Requiresamount", "areq", "arqa" })
                {
                    clone.Fields.Remove(field);
                    foreach (var key in clone.LevelFields.Keys.Where(key =>
                        key.FieldId.Equals(field, StringComparison.OrdinalIgnoreCase)).ToArray())
                        clone.LevelFields.Remove(key);
                }
            }
        }
        return clone;
    }

    static string ResolveWts(string value, Dictionary<string, string> wts) =>
        value != null && value.StartsWith("TRIGSTR_", StringComparison.OrdinalIgnoreCase)
            && wts.TryGetValue(value, out string resolved) ? resolved : value;
}

// 单位类型全部字段的原始字符串包，按字段名取值（跨表合并）。对标 Java MutableGameObject。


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
