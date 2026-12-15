using System.Collections.Generic;
namespace ET.StandalonePathing.Core;

[EnableClass]
internal sealed class NativeAgentSpatialQueryContext
{
    public readonly List<NativeAgentSpatialQuery.Entry> Entries = new(64);
    public bool Active;
}
