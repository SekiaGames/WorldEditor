
namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    internal void HandleServerNotice(ET.M2C_War3Notice message)
    {
        int kind = message.Kind;
        string text = message.Text;
        string payload = message.Payload;
        long subjectId = message.SubjectId;
        int level = message.Level;
        switch ((ET.War3NoticeKind)kind)
        {
            case ET.War3NoticeKind.Sound:
                PlayUiSound(text);
                break;
            case ET.War3NoticeKind.ScriptPanels:
                ApplyServerScriptPanels(message);
                UpdateScriptPanels();
                break;
            case ET.War3NoticeKind.ResourceFloating:
            {
                Unit unit = PresentationById(subjectId);
                if (unit != null) State.Visual.FloatingTexts.Entity?.ShowResource(unit, message.Amount, message.Lumber);
                break;
            }
            case ET.War3NoticeKind.ResearchCompleted:
                PlayUiSound($"ResearchComplete{RaceSoundSuffix((int)message.SubjectId)}");
                RefreshHud();
                UpdateCommandCard();
                break;
            case ET.War3NoticeKind.BuildingUpgraded:
            {
                ReplacePresentationBuilding((int)subjectId, (int)message.TargetId, text);
                break;
            }
            case ET.War3NoticeKind.MeleeEnded:
                int version = IsReignOfChaos ? 0 : 1;
                State.Visual.Audio.Entity.GetComponent<War3MusicPlayer>()?.PlayEnding(RaceMusicName(State.Sim.ViewPlayer), version, level != 0);
                State.Visual.World.Entity.Hud?.SetHint($"对局结束，胜者：{text}");
                break;
            case ET.War3NoticeKind.GameEnded:
                Back();
                break;
            case ET.War3NoticeKind.Purchase:
                Unit shop = PresentationById(subjectId);
                if (shop?.Type != null)
                {
                    ShowPurchaseResult(shop, payload, text);
                    break;
                }
                State.Visual.World.Entity.Hud?.SetHint(string.IsNullOrEmpty(text) ? "购买成功" : text);
                break;
            default:
                State.Visual.World.Entity.Hud?.SetHint(text);
                break;
        }
    }
}
