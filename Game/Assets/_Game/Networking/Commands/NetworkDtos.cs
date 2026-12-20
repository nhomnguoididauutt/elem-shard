using System.Collections.Generic;
using System.IO;
using System.Text;
using Arena.Core;
using Arena.Session;

namespace Arena.Networking
{
    public readonly struct CharacterCommandDto
    {
        public uint Seq { get; }
        public float MoveX { get; }
        public float MoveY { get; }
        public float AimX { get; }
        public float AimY { get; }
        public bool AimTap { get; }
        public bool PressK1 { get; }

        public CharacterCommandDto(uint seq, float moveX, float moveY, float aimX, float aimY, bool aimTap, bool pressK1)
        {
            Seq = seq;
            MoveX = moveX;
            MoveY = moveY;
            AimX = aimX;
            AimY = aimY;
            AimTap = aimTap;
            PressK1 = pressK1;
        }
    }

    public readonly struct K2CastDto
    {
        public const float UnspecifiedDistanceRatio = -1f;

        public uint K2CommandSeq { get; }
        public float AimX { get; }
        public float AimY { get; }
        public float TargetDistanceRatio { get; }
        public bool HasTargetDistanceRatio { get; }

        public K2CastDto(uint k2CommandSeq, float aimX, float aimY, float targetDistanceRatio = UnspecifiedDistanceRatio, bool? hasTargetDistanceRatio = null)
        {
            K2CommandSeq = k2CommandSeq;
            AimX = aimX;
            AimY = aimY;
            TargetDistanceRatio = targetDistanceRatio;
            HasTargetDistanceRatio = hasTargetDistanceRatio ?? (targetDistanceRatio >= 0f && !float.IsNaN(targetDistanceRatio) && !float.IsInfinity(targetDistanceRatio));
        }
    }

    public readonly struct CardSelectDto
    {
        public uint OfferId { get; }
        public int SelectedIndex { get; }
        public bool IsReroll { get; }

        public CardSelectDto(uint offerId, int selectedIndex, bool isReroll)
        {
            OfferId = offerId;
            SelectedIndex = selectedIndex;
            IsReroll = isReroll;
        }
    }

    public readonly struct JoinRequestDto
    {
        public PlayerId PlayerId { get; }
        public string DisplayName { get; }
        public string ClientVersion { get; }
        public string PasswordSha256 { get; }
        public string ReconnectToken { get; }

        public JoinRequestDto(
            PlayerId playerId,
            string displayName,
            string clientVersion,
            string passwordSha256,
            string reconnectToken = "")
        {
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            ClientVersion = clientVersion ?? string.Empty;
            PasswordSha256 = passwordSha256 ?? string.Empty;
            ReconnectToken = reconnectToken ?? string.Empty;
        }

        public JoinRequest ToSessionRequest() => new JoinRequest(PlayerId, DisplayName, ClientVersion, PasswordSha256, ReconnectToken);
    }

    public readonly struct FullMatchSnapshotDto
    {
        public MatchId MatchId { get; }
        public double ElapsedSeconds { get; }
        public RoomState RoomState { get; }
        public uint LastProcessedK2Seq { get; }
        public IReadOnlyList<PlayerSlot> Slots { get; }

        public FullMatchSnapshotDto(
            MatchId matchId,
            double elapsedSeconds,
            RoomState roomState,
            uint lastProcessedK2Seq,
            IReadOnlyList<PlayerSlot> slots)
        {
            MatchId = matchId;
            ElapsedSeconds = elapsedSeconds;
            RoomState = roomState;
            LastProcessedK2Seq = lastProcessedK2Seq;
            Slots = slots;
        }
    }

    public static class JoinPayloadCodec
    {
        public static byte[] Encode(JoinRequestDto dto)
        {
            using var stream = new MemoryStream(128);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(dto.PlayerId.ToString());
            writer.Write(dto.DisplayName ?? string.Empty);
            writer.Write(dto.ClientVersion ?? string.Empty);
            writer.Write(dto.PasswordSha256 ?? string.Empty);
            writer.Write(dto.ReconnectToken ?? string.Empty);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out JoinRequestDto dto)
        {
            dto = default;
            if (payload == null || payload.Length == 0)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                string rawPlayerId = reader.ReadString();
                if (!PlayerId.TryParse(rawPlayerId, out PlayerId playerId))
                {
                    return false;
                }

                string displayName = reader.ReadString();
                string clientVersion = reader.ReadString();
                string passwordHash = reader.ReadString();
                string reconnectToken = stream.Position < stream.Length ? reader.ReadString() : string.Empty;
                dto = new JoinRequestDto(playerId, displayName, clientVersion, passwordHash, reconnectToken);
                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }
}
