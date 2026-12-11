namespace ET.OpenWC3
{
    public interface IExternalUnitStateSource
    {
        bool TryGetState(int simulationId, out Vec2 position, out float facing);
    }
}