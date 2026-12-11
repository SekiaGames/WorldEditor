using System;
namespace ET.OpenWC3;


[EnableClass]
public sealed partial class UnitLegacy
{
    // A spatial detach/reattach boundary, not a rollback transaction.
    // Keep the captured World; refresh the final shape before reattaching it.
    internal readonly struct TypeUpdateScope : IDisposable
    {
        readonly UnitLegacy _unit;
        readonly bool _detached;


        internal TypeUpdateScope(UnitLegacy unit)
        {
            _unit = unit;
            _detached = false;
        }

        internal void RefreshSpatialShape() { }
        public void Dispose() {}
    }
}
