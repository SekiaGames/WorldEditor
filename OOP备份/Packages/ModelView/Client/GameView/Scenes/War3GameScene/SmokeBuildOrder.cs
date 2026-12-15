using Godot;

namespace ET.WorldEditor.Game;

[EnableClass]
sealed class SmokeBuildOrder
{
    public string Rawcode;
    public Unit Worker;
    public Vector3[] Points;
    public int Attempt;
    public int Cycle;
    public float Radius;
    public float Degrees;
    public double LastSend;
    public double LastResume = double.NegativeInfinity;
    public float LastRemaining = -1f;
}
