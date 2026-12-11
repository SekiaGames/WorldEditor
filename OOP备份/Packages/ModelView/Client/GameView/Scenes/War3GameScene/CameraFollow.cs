using Godot;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    public void ResetCameraPanUnlockTimer() => State.Visual.CameraFollow.Entity?.ResetCameraPanUnlockTimer(State);

    void UpdateCameraFollow(float deltaTime) => State.Visual.CameraFollow.Entity?.UpdateCameraFollow(State, deltaTime);

    public void BeginPortraitFollow(Unit unit) => State.Visual.CameraFollow.Entity?.BeginPortraitFollow(State, unit);

    public void EndPortraitFollow() => State.Visual.CameraFollow.Entity?.EndPortraitFollow(State);

    public void ToggleCameraFollowLock() => State.Visual.CameraFollow.Entity?.ToggleCameraFollowLock(State);

    public void ToggleCameraFollowTrack() => State.Visual.CameraFollow.Entity?.ToggleCameraFollowTrack(State);

    public void ToggleCameraFollowMarked() => State.Visual.CameraFollow.Entity?.ToggleCameraFollowMarked(State);

    public void SetCameraFollowTrackFilter(bool allowBuildings, bool allowEnemy, bool allowNeutral, bool allowAlly)
        => State.Visual.CameraFollow.Entity?.SetCameraFollowTrackFilter(State, allowBuildings, allowEnemy, allowNeutral, allowAlly);
}
