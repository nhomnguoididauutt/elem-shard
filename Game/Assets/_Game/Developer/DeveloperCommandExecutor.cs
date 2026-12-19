using System;
using System.Linq;
using Arena.Core;
using Arena.Gameplay;
using Arena.Session;

namespace Arena.Developer
{
    public enum DevCommandKind : byte
    {
        AddExp = 0,
        LevelUp = 1,
        GrantCard = 2,
        AddK2Skill = 3,
        RemoveK2Skill = 4,
        SpawnBoss = 5,
        KillActor = 6,
        ReviveActor = 7,
        AddBot = 8,
        SetCooldownScale = 9
    }

    public readonly struct DeveloperCommand
    {
        public DevCommandKind Kind { get; }
        public PlayerId TargetPlayerId { get; }
        public int IntValue { get; }
        public float FloatValue { get; }
        public string StringValue { get; }

        public DeveloperCommand(
            DevCommandKind kind,
            PlayerId targetPlayerId,
            int intValue = 0,
            float floatValue = 1f,
            string stringValue = "")
        {
            Kind = kind;
            TargetPlayerId = targetPlayerId;
            IntValue = intValue;
            FloatValue = floatValue;
            StringValue = stringValue ?? string.Empty;
        }
    }

    public readonly struct DevCommandResult
    {
        public bool Accepted { get; }
        public string ErrorCode { get; }
        public string Message { get; }

        private DevCommandResult(bool accepted, string errorCode, string message)
        {
            Accepted = accepted;
            ErrorCode = errorCode ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public static DevCommandResult Ok(string message = "") => new DevCommandResult(true, string.Empty, message);
        public static DevCommandResult Reject(GameplayErrorCode code, string message = "") => new DevCommandResult(false, code.ToCodeString(), message);
    }

    public sealed class DeveloperCommandExecutor
    {
        private readonly RoomSession _session;
        private readonly CombatSystem _combat;
        private readonly GameConfig _config;

        public DeveloperCommandExecutor(RoomSession session, CombatSystem combat, GameConfig config)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public DevCommandResult Execute(PlayerId requesterId, DeveloperCommand command)
        {
            if (requesterId != _session.HostPlayerId)
            {
                return DevCommandResult.Reject(GameplayErrorCode.DevCmdUnauthorized, "Only Host may execute developer commands.");
            }

            switch (command.Kind)
            {
                case DevCommandKind.AddExp:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target))
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target not found.");
                    }

                    int amount = command.IntValue > 0 ? command.IntValue : 100;
                    ExpOrbTable.GrantExp(target, amount, _config);
                    return DevCommandResult.Ok($"Granted {amount} EXP.");
                }

                case DevCommandKind.LevelUp:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target))
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target not found.");
                    }

                    ExpOrbTable.GrantDirectLevelKeepPercent(target, _config);
                    return DevCommandResult.Ok($"Leveled up to {target.Level}.");
                }

                case DevCommandKind.GrantCard:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target))
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target not found.");
                    }

                    CardDefinition card = CardCatalog.GetById(command.StringValue);
                    if (card == null)
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.DevInvalidCardId, $"Invalid card ID '{command.StringValue}'.");
                    }

                    _combat.Cards.ApplyCardToCombatant(target, card);
                    return DevCommandResult.Ok($"Granted card {card.Id}.");
                }

                case DevCommandKind.AddK2Skill:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target))
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target not found.");
                    }

                    CardDefinition card = CardCatalog.GetById(command.StringValue);
                    if (card == null || card.Type != CardType.ActiveK2)
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.DevInvalidCardId, $"Invalid K2 card ID '{command.StringValue}'.");
                    }

                    target.K2Chain.Append(card);
                    return DevCommandResult.Ok($"Added K2 {card.Id}.");
                }

                case DevCommandKind.RemoveK2Skill:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target))
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target not found.");
                    }

                    if (string.IsNullOrEmpty(command.StringValue))
                    {
                        if (target.K2Chain.Entries.Count > 0)
                        {
                            target.K2Chain.RemoveAt(target.K2Chain.Entries.Count - 1);
                            return DevCommandResult.Ok("Removed last K2 skill.");
                        }

                        return DevCommandResult.Reject(GameplayErrorCode.K2ChainEmpty, "K2 chain is empty.");
                    }

                    for (int i = target.K2Chain.Entries.Count - 1; i >= 0; i--)
                    {
                        if (string.Equals(target.K2Chain.Entries[i].Card.Id, command.StringValue, StringComparison.OrdinalIgnoreCase))
                        {
                            target.K2Chain.RemoveAt(i);
                            return DevCommandResult.Ok($"Removed K2 {command.StringValue}.");
                        }
                    }

                    return DevCommandResult.Reject(GameplayErrorCode.DevInvalidCardId, $"K2 '{command.StringValue}' not in chain.");
                }

                case DevCommandKind.SpawnBoss:
                {
                    string err = _combat.Boss.TryForceSpawn(_combat.ExpOrbs, Math.Max(_config.MinRoomPlayers, _session.Slots.Count));
                    return string.IsNullOrEmpty(err)
                        ? DevCommandResult.Ok("Boss spawned.")
                        : DevCommandResult.Reject(GameplayErrorCode.BossAlreadySpawned, err);
                }

                case DevCommandKind.KillActor:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target) || !target.IsAlive)
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target is not alive.");
                    }

                    _combat.KillForTest(command.TargetPlayerId, PlayerId.Empty);
                    return DevCommandResult.Ok("Simulated death.");
                }

                case DevCommandKind.ReviveActor:
                {
                    if (!_combat.TryGetCombatant(command.TargetPlayerId, out CombatantState target))
                    {
                        return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Target not found.");
                    }

                    _combat.ForceReviveForDev(command.TargetPlayerId);
                    return DevCommandResult.Ok("Actor revived.");
                }

                case DevCommandKind.AddBot:
                {
                    int currentBots = _session.Slots.Count(s => s.IsBot);
                    int addCount = command.IntValue == 0 ? 1 : command.IntValue;
                    SessionResult botRes = _session.ConfigureBots(requesterId, Math.Max(0, currentBots + addCount), _session.AutoFillEmptySlots);
                    return botRes.Success
                        ? DevCommandResult.Ok($"Bots updated to {currentBots + addCount}.")
                        : DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, botRes.Message);
                }

                case DevCommandKind.SetCooldownScale:
                {
                    float scale = Math.Clamp(command.FloatValue, 0f, 5f);
                    _combat.DevCooldownScale = scale;
                    return DevCommandResult.Ok($"Cooldown scale = {scale:F2}x");
                }

                default:
                    return DevCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState, "Unsupported dev command.");
            }
        }
    }
}
