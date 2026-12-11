using System;
namespace ET.StandalonePathing.Abilities;

using Orders;
using Combat;


[EnableClass]
public partial class CAbilityAttack
{
    public FloatMini Data240, Data248;

    public NativeAttackDataTiming.Values NormalizeCombatWeaponData(
        NativeAttackDataTiming.Values data,int sourceField38)
        => NativeAttackDataTiming.Normalize(data,sourceField38,Data240.Value);

    // 47f3ab..47f41c, after descriptor decoding. RefreshCombatData composes
    // this header with the two weapon slots and target reevaluation.
    public void ApplyCombatDataHeader(Func<int,float> readDataFloat,Func<float> readGuardDistance)
    {
        Data240.Value=readDataFloat(0x20);
        Data248.Value=readDataFloat(0x2c);
        GuardDistance278.Value=readGuardDistance();
        // Native re-reads the data source after the configuration lookup.
        if(readDataFloat(0x2c)!=0f)Field20|=0x8000;
        else Field20&=~0x8000;
    }
}
