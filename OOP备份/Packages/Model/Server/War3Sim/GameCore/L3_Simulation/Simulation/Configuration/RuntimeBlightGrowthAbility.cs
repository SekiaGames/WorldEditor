using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Abli: undead building blight growth.  Object data supplies the radial growth
/// step (DataA), growth interval (Dur), and final radius (Area).  The normalized
/// classic data exposes DataB as the create-blight flag, not the timer.
/// </summary>


public sealed class RuntimeBlightGrowthAbility : Ability
{
    float _currentRadius;
    float _timer;

    public float GrowthStep { get; private set; }
    public float GrowthInterval { get; private set; }
    public float MaximumRadius { get; private set; }
    public bool CreatesBlight { get; private set; }

    public void RefreshBlightGrowthData()
    {
        int level=Math.Max(1,Level);
        // 物编 Abgs/Abgl 实测(一等级, 非零): DataA=64 / Dur=0.08 / DataB=1。
        // -> 改中性值, 行为不变; 物编缺字段时退化为"不生长" + [物编缺字段] 日志。
        GrowthStep=Math.Max(TerrainGridCellSize,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        GrowthInterval=Math.Max(World.TickSeconds,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        CreatesBlight=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0)!=0;
        MaximumRadius=Math.Max(GrowthStep,ConfiguredAreaOfEffect>0
            ?ConfiguredAreaOfEffect:HardcodedFinalRadius());
    }

    // ★ 纠正旧注释"SLK 的 Blight Growth 变体不带 Area, Game.dll 硬编码最终半径":
    //   实测 Static/MpqOut/War3Patch/Units/AbilityData.slk
    //     Abgs(小型枯萎藤)Area1~4 = 768
    //     Abgl(大型枯萎藤)Area1~4 = 960
    //   字段**存在**且与这里的硬编码值一致。原注释(以及据此写的 768/960 硬编码)
    //   把"读不到"误判成"物编没有" —— 实际上游读不到, 是因为 Area 走
    //   ConfiguredAreaOfEffect 这条链, 与 Data 列命名无关。
    //   现在保留这个 switch 作为**最终兜底**(Area 缺失时仍能给出正确半径),
    //   但它排在 ConfiguredAreaOfEffect 之后, 不再是"唯一真相"。
    float HardcodedFinalRadius()=>Rawcode.ToLowerInvariant() switch
    {
        "abgs"=>768f,
        "abgl"=>960f,
        _=>0f,
    };

    const float TerrainGridCellSize=32f;

    public override void OnSpawn()
    {
        _currentRadius=Math.Min(MaximumRadius,GrowthStep);
        _timer=GrowthInterval;
        ApplyBlight();
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(Owner?.Alive!=true||Owner.Removed)return;
        if(_currentRadius>=MaximumRadius)return;
        _timer-=Math.Max(0,dt);
        if(_timer>0)return;
        do
        {
            _timer+=GrowthInterval;
            _currentRadius=Math.Min(MaximumRadius,_currentRadius+GrowthStep);
        }
        while(_timer<=0&&_currentRadius<MaximumRadius);
        ApplyBlight();
    }

    public override void OnLevelUp()=>RefreshBlightGrowthData();
    public override void OnLevelDown()=>RefreshBlightGrowthData();

    void ApplyBlight()=>Owner?.World?.Terrain?.SetBlightArea(
        Owner.Pos.X,Owner.Pos.Y,_currentRadius,CreatesBlight,Owner.PlayerId);
}
