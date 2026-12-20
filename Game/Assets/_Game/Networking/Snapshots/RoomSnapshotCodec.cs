using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Arena.Core;
using Arena.Developer;
using Arena.Gameplay;
using Arena.Session;

namespace Arena.Networking
{
    public readonly struct SyncedProjectileState
    {
        public uint Id { get; }
        public int OwnerSlot { get; }
        public byte Kind { get; }
        public float X { get; }
        public float Z { get; }
        public float DirX { get; }
        public float DirZ { get; }
        public float Radius { get; }

        public SyncedProjectileState(uint id, int ownerSlot, byte kind, float x, float z, float dirX, float dirZ, float radius)
        {
            Id = id;
            OwnerSlot = ownerSlot;
            Kind = kind;
            X = x;
            Z = z;
            DirX = dirX;
            DirZ = dirZ;
            Radius = radius;
        }
    }

    public readonly struct SyncedSlotState
    {
        public int SlotIndex { get; }
        public PlayerId PlayerId { get; }
        public string DisplayName { get; }
        public ConnectionState ConnectionState { get; }
        public bool IsHost { get; }
        public bool IsBot { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public string CharacterId { get; }
        public bool IsReady { get; }
        public float AimX { get; }
        public float AimZ { get; }
        public float CurrentHp { get; }
        public float MaxHp { get; }
        public byte LifeState { get; }
        public bool IsInvulnerable { get; }
        public int Kills { get; }
        public float TotalPlayerDamageDealt { get; }
        public int Level { get; }
        public int CurrentExp { get; }
        public int ExpToNextLevel { get; }
        public int PendingUpgradeCount { get; }
        public float K1Cooldown { get; }
        public float K2Cooldown { get; }
        public int K2SkillCount { get; }
        public byte K2DominantElement { get; }
        public float ShieldAmount { get; }
        public bool IsStealthed { get; }
        public int RerollCharges { get; }
        public int HeartsCollected { get; }
        public float AltarProgressSeconds { get; }
        public bool UsedAltarRevive { get; }
        public float AreaSize { get; }

        public SyncedSlotState(
            int slotIndex,
            PlayerId playerId,
            string displayName,
            ConnectionState connectionState,
            bool isHost,
            bool isBot,
            float posX,
            float posZ,
            string characterId = CharacterCatalog.DefaultCharacterId,
            bool isReady = false,
            float aimX = 1f,
            float aimZ = 0f,
            float currentHp = 100f,
            float maxHp = 100f,
            byte lifeState = 0,
            bool isInvulnerable = false,
            int kills = 0,
            float totalPlayerDamageDealt = 0f,
            int level = 1,
            int currentExp = 0,
            int expToNextLevel = 40,
            int pendingUpgradeCount = 0,
            float k1Cooldown = 0f,
            float k2Cooldown = 0f,
            int k2SkillCount = 0,
            byte k2DominantElement = 0,
            float shieldAmount = 0f,
            bool isStealthed = false,
            int rerollCharges = 0,
            int heartsCollected = 0,
            float altarProgressSeconds = 0f,
            bool usedAltarRevive = false,
            float areaSize = 1f)
        {
            SlotIndex = slotIndex;
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            ConnectionState = connectionState;
            IsHost = isHost;
            IsBot = isBot;
            PosX = posX;
            PosZ = posZ;
            CharacterId = string.IsNullOrEmpty(characterId) ? CharacterCatalog.DefaultCharacterId : characterId;
            IsReady = isReady;
            AimX = aimX;
            AimZ = aimZ;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            LifeState = lifeState;
            IsInvulnerable = isInvulnerable;
            Kills = kills;
            TotalPlayerDamageDealt = totalPlayerDamageDealt;
            Level = Math.Max(1, level);
            CurrentExp = Math.Max(0, currentExp);
            ExpToNextLevel = Math.Max(1, expToNextLevel);
            PendingUpgradeCount = Math.Max(0, pendingUpgradeCount);
            K1Cooldown = Math.Max(0f, k1Cooldown);
            K2Cooldown = Math.Max(0f, k2Cooldown);
            K2SkillCount = Math.Max(0, k2SkillCount);
            K2DominantElement = k2DominantElement;
            ShieldAmount = Math.Max(0f, shieldAmount);
            IsStealthed = isStealthed;
            RerollCharges = Math.Max(0, rerollCharges);
            HeartsCollected = Math.Max(0, heartsCollected);
            AltarProgressSeconds = Math.Max(0f, altarProgressSeconds);
            UsedAltarRevive = usedAltarRevive;
            AreaSize = (areaSize > 0f && !float.IsNaN(areaSize) && !float.IsInfinity(areaSize)) ? areaSize : 1f;
        }
    }

    public readonly struct RoomSnapshotMessage
    {
        public string RoomId { get; }
        public string RoomName { get; }
        public RoomState State { get; }
        public int MaxPlayers { get; }
        public string ProtocolVersion { get; }
        public IReadOnlyList<SyncedSlotState> Slots { get; }
        public IReadOnlyList<SyncedProjectileState> Projectiles { get; }
        public float CountdownRemainingSeconds { get; }

        public RoomSnapshotMessage(
            string roomId,
            string roomName,
            RoomState state,
            int maxPlayers,
            string protocolVersion,
            IReadOnlyList<SyncedSlotState> slots,
            IReadOnlyList<SyncedProjectileState> projectiles = null,
            float countdownRemainingSeconds = 0f)
        {
            RoomId = roomId ?? string.Empty;
            RoomName = roomName ?? string.Empty;
            State = state;
            MaxPlayers = maxPlayers;
            ProtocolVersion = protocolVersion ?? string.Empty;
            Slots = slots ?? Array.Empty<SyncedSlotState>();
            Projectiles = projectiles ?? Array.Empty<SyncedProjectileState>();
            CountdownRemainingSeconds = (countdownRemainingSeconds > 0f && !float.IsNaN(countdownRemainingSeconds) && !float.IsInfinity(countdownRemainingSeconds))
                ? countdownRemainingSeconds
                : 0f;
        }
    }

    public readonly struct SessionTokenMessage
    {
        public PlayerId PlayerId { get; }
        public int SlotIndex { get; }
        public string ReconnectToken { get; }
        public uint LastProcessedK2Seq { get; }

        public SessionTokenMessage(PlayerId playerId, int slotIndex, string reconnectToken, uint lastProcessedK2Seq = 0u)
        {
            PlayerId = playerId;
            SlotIndex = slotIndex;
            ReconnectToken = reconnectToken ?? string.Empty;
            LastProcessedK2Seq = lastProcessedK2Seq;
        }
    }

    public readonly struct SyncedCardOfferItem
    {
        public string CardId { get; }
        public byte K2Preview { get; }
        public bool AlreadyPicked { get; }

        public SyncedCardOfferItem(string cardId, byte k2Preview, bool alreadyPicked)
        {
            CardId = cardId ?? string.Empty;
            K2Preview = k2Preview;
            AlreadyPicked = alreadyPicked;
        }
    }

    public readonly struct SyncedCardOfferMessage
    {
        public uint OfferId { get; }
        public int PicksRequired { get; }
        public int PicksMade { get; }
        public bool IsClosed { get; }
        public IReadOnlyList<SyncedCardOfferItem> Items { get; }

        public SyncedCardOfferMessage(uint offerId, int picksRequired, int picksMade, bool isClosed, IReadOnlyList<SyncedCardOfferItem> items)
        {
            OfferId = offerId;
            PicksRequired = picksRequired;
            PicksMade = picksMade;
            IsClosed = isClosed;
            Items = items ?? Array.Empty<SyncedCardOfferItem>();
        }
    }

    public static class RoomSnapshotCodec
    {
        public const int MaxUnreliableSnapshotBytes = 1200;
        public const int MaxRoomNameChars = 24;
        public const int MaxDisplayNameChars = 16;
        private const int MaxProjectilesInSnapshot = 64;
        private const int ProjectileEncodedBytes = 16;

        public static byte[] Encode(RoomSnapshotMessage message)
        {
            using var stream = new MemoryStream(512);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(TruncateUtf8(message.RoomId, 32));
            writer.Write(TruncateUtf8(message.RoomName, MaxRoomNameChars));
            writer.Write((byte)message.State);
            writer.Write((byte)Math.Clamp(message.MaxPlayers, 0, 255));
            writer.Write(TruncateUtf8(message.ProtocolVersion, 12));
            writer.Write((byte)Math.Clamp(message.Slots.Count, 0, 32));

            int slotCount = Math.Min(message.Slots.Count, 32);
            for (int i = 0; i < slotCount; i++)
            {
                SyncedSlotState slot = message.Slots[i];
                byte flags = 0;
                if (slot.IsHost) flags |= 1 << 0;
                if (slot.IsBot) flags |= 1 << 1;
                if (slot.IsReady) flags |= 1 << 2;
                if (slot.IsInvulnerable) flags |= 1 << 3;
                if (slot.IsStealthed) flags |= 1 << 4;

                writer.Write((byte)Math.Clamp(slot.SlotIndex, 0, 255));
                writer.Write(slot.PlayerId.Value.ToByteArray());
                writer.Write(TruncateUtf8(slot.DisplayName, MaxDisplayNameChars));
                writer.Write((byte)slot.ConnectionState);
                writer.Write(flags);
                writer.Write(QuantizePosition(slot.PosX));
                writer.Write(QuantizePosition(slot.PosZ));
                writer.Write(slot.CharacterId ?? CharacterCatalog.DefaultCharacterId);
                writer.Write(QuantizeUnitAxis(slot.AimX));
                writer.Write(QuantizeUnitAxis(slot.AimZ));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.CurrentHp), 0, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.MaxHp), 0, ushort.MaxValue));
                writer.Write(slot.LifeState);
                writer.Write((ushort)Math.Clamp(slot.Kills, 0, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.TotalPlayerDamageDealt), 0, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp(slot.Level, 1, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp(slot.CurrentExp, 0, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp(slot.ExpToNextLevel, 1, ushort.MaxValue));
                writer.Write((byte)Math.Clamp(slot.PendingUpgradeCount, 0, 255));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.K1Cooldown * 100f), 0, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.K2Cooldown * 100f), 0, ushort.MaxValue));
                writer.Write((byte)Math.Clamp(slot.K2SkillCount, 0, 255));
                writer.Write(slot.K2DominantElement);
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.ShieldAmount), 0, ushort.MaxValue));
                writer.Write((byte)Math.Clamp(slot.RerollCharges, 0, 255));
                writer.Write((byte)Math.Clamp(slot.HeartsCollected, 0, 255));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.AltarProgressSeconds * 100f), 0, ushort.MaxValue));
                writer.Write(slot.UsedAltarRevive);
                writer.Write((ushort)Math.Clamp((int)MathF.Round(slot.AreaSize * 100f), 10, ushort.MaxValue));
            }

            writer.Flush();
            int remainingBudget = Math.Max(0, MaxUnreliableSnapshotBytes - (int)stream.Position - 4);
            int maxByBudget = remainingBudget / ProjectileEncodedBytes;
            int projCount = Math.Min(Math.Min(message.Projectiles.Count, MaxProjectilesInSnapshot), maxByBudget);
            writer.Write((ushort)projCount);
            for (int i = 0; i < projCount; i++)
            {
                SyncedProjectileState p = message.Projectiles[i];
                writer.Write(p.Id);
                writer.Write((byte)Math.Clamp(p.OwnerSlot, 0, 255));
                writer.Write(p.Kind);
                writer.Write(QuantizePosition(p.X));
                writer.Write(QuantizePosition(p.Z));
                writer.Write(QuantizeUnitAxis(p.DirX));
                writer.Write(QuantizeUnitAxis(p.DirZ));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(p.Radius * 100f), 0, ushort.MaxValue));
            }

            writer.Write((ushort)Math.Clamp((int)MathF.Round(message.CountdownRemainingSeconds * 1000f), 0, ushort.MaxValue));
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out RoomSnapshotMessage message)
            => TryDecode(payload, out message, expectedProtocolVersion: null, out _);

        public static bool TryDecode(byte[] payload, out RoomSnapshotMessage message, string expectedProtocolVersion, out string errorCode)
        {
            message = default;
            errorCode = string.Empty;
            if (payload == null || payload.Length == 0)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                string roomId = reader.ReadString();
                string roomName = reader.ReadString();
                byte rawState = reader.ReadByte();
                if (!Enum.IsDefined(typeof(RoomState), (int)rawState)) return false;

                int maxPlayers = reader.ReadByte();
                string version = reader.ReadString();
                if (!string.IsNullOrEmpty(expectedProtocolVersion) &&
                    !string.Equals(version, expectedProtocolVersion, StringComparison.Ordinal))
                {
                    errorCode = SessionErrorCode.VersionMismatch.ToCodeString();
                    return false;
                }
                int count = reader.ReadByte();
                if (count < 0 || count > 32) return false;

                var slots = new List<SyncedSlotState>(count);
                for (int i = 0; i < count; i++)
                {
                    int slotIndex = reader.ReadByte();
                    byte[] guidBytes = reader.ReadBytes(16);
                    if (guidBytes.Length != 16) return false;
                    var guid = new Guid(guidBytes);
                    if (guid == Guid.Empty) return false;
                    var pid = new PlayerId(guid);

                    string displayName = reader.ReadString();
                    byte rawConn = reader.ReadByte();
                    if (!Enum.IsDefined(typeof(ConnectionState), (int)rawConn)) return false;

                    byte flags = reader.ReadByte();
                    bool isHost = (flags & (1 << 0)) != 0;
                    bool isBot = (flags & (1 << 1)) != 0;
                    bool isReady = (flags & (1 << 2)) != 0;
                    bool isInvuln = (flags & (1 << 3)) != 0;
                    bool stealthed = (flags & (1 << 4)) != 0;

                    float posX = DequantizePosition(reader.ReadInt16());
                    float posZ = DequantizePosition(reader.ReadInt16());
                    string characterId = reader.ReadString();
                    float aimX = DequantizeUnitAxis(reader.ReadSByte());
                    float aimZ = DequantizeUnitAxis(reader.ReadSByte());
                    float currentHp = reader.ReadUInt16();
                    float maxHp = reader.ReadUInt16();
                    byte lifeState = reader.ReadByte();
                    int kills = reader.ReadUInt16();
                    float dmgDealt = reader.ReadUInt16();
                    int level = reader.ReadUInt16();
                    int currentExp = reader.ReadUInt16();
                    int expToNext = reader.ReadUInt16();
                    int pendingUpgrades = reader.ReadByte();
                    float k1Cd = reader.ReadUInt16() / 100f;
                    float k2Cd = reader.ReadUInt16() / 100f;
                    int k2Count = reader.ReadByte();
                    byte k2Dom = reader.ReadByte();
                    float shield = reader.ReadUInt16();
                    int rerolls = reader.ReadByte();
                    int hearts = reader.ReadByte();
                    float altarProgress = reader.ReadUInt16() / 100f;
                    bool usedAltarRevive = reader.ReadBoolean();
                    float areaSize = reader.ReadUInt16() / 100f;

                    slots.Add(new SyncedSlotState(
                        slotIndex, pid, displayName, (ConnectionState)rawConn, isHost, isBot, posX, posZ,
                        characterId, isReady, aimX, aimZ, currentHp, maxHp, lifeState, isInvuln, kills, dmgDealt,
                        level, currentExp, expToNext, pendingUpgrades, k1Cd, k2Cd, k2Count, k2Dom, shield, stealthed,
                        rerolls, hearts, altarProgress, usedAltarRevive, areaSize));
                }

                var projectiles = new List<SyncedProjectileState>();
                if (stream.Position + 2 <= stream.Length)
                {
                    int projCount = reader.ReadUInt16();
                    if (projCount < 0 || projCount > MaxProjectilesInSnapshot) return false;

                    for (int i = 0; i < projCount; i++)
                    {
                        projectiles.Add(new SyncedProjectileState(
                            reader.ReadUInt32(),
                            reader.ReadByte(),
                            reader.ReadByte(),
                            DequantizePosition(reader.ReadInt16()),
                            DequantizePosition(reader.ReadInt16()),
                            DequantizeUnitAxis(reader.ReadSByte()),
                            DequantizeUnitAxis(reader.ReadSByte()),
                            reader.ReadUInt16() / 100f));
                    }
                }

                float countdownRemainingSeconds = 0f;
                if (stream.Position + 2 <= stream.Length)
                {
                    countdownRemainingSeconds = reader.ReadUInt16() / 1000f;
                }

                message = new RoomSnapshotMessage(roomId, roomName, (RoomState)rawState, maxPlayers, version, slots, projectiles, countdownRemainingSeconds);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        private static short QuantizePosition(float v) => (short)Math.Clamp((int)MathF.Round(v * 100f), short.MinValue, short.MaxValue);
        private static float DequantizePosition(short v) => v / 100f;
        private static sbyte QuantizeUnitAxis(float v) => (sbyte)Math.Clamp((int)MathF.Round(v * 127f), -127, 127);
        private static float DequantizeUnitAxis(sbyte v) => v / 127f;

        private static string TruncateUtf8(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= maxChars ? value : value.Substring(0, maxChars);
        }
    }

    public static class SessionTokenCodec
    {
        public static byte[] Encode(SessionTokenMessage message)
        {
            using var stream = new MemoryStream(128);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(message.PlayerId.ToString());
            writer.Write(message.SlotIndex);
            writer.Write(message.ReconnectToken ?? string.Empty);
            writer.Write(message.LastProcessedK2Seq);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out SessionTokenMessage message)
        {
            message = default;
            if (payload == null || payload.Length == 0) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                if (!PlayerId.TryParse(reader.ReadString(), out PlayerId pid)) return false;

                int slotIndex = reader.ReadInt32();
                string token = reader.ReadString();
                uint lastK2Seq = stream.Position + 4 <= stream.Length ? reader.ReadUInt32() : 0u;
                message = new SessionTokenMessage(pid, slotIndex, token, lastK2Seq);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class MovementInputCodec
    {
        public static byte[] Encode(CharacterCommandDto dto)
        {
            using var stream = new MemoryStream(32);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(dto.Seq);
            writer.Write(dto.MoveX);
            writer.Write(dto.MoveY);
            writer.Write(dto.AimX);
            writer.Write(dto.AimY);
            writer.Write(dto.AimTap);
            writer.Write(dto.PressK1);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out CharacterCommandDto dto)
        {
            dto = default;
            if (payload == null || payload.Length < 22) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                dto = new CharacterCommandDto(
                    reader.ReadUInt32(),
                    reader.ReadSingle(),
                    reader.ReadSingle(),
                    reader.ReadSingle(),
                    reader.ReadSingle(),
                    reader.ReadBoolean(),
                    reader.ReadBoolean());
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class K2CastCodec
    {
        public static byte[] Encode(K2CastDto dto)
        {
            using var stream = new MemoryStream(16);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(dto.K2CommandSeq);
            writer.Write(dto.AimX);
            writer.Write(dto.AimY);
            writer.Write(dto.TargetDistanceRatio);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out K2CastDto dto)
        {
            dto = default;
            if (payload == null || payload.Length < 12) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                uint seq = reader.ReadUInt32();
                float aimX = reader.ReadSingle();
                float aimY = reader.ReadSingle();
                if (float.IsNaN(aimX) || float.IsInfinity(aimX) || float.IsNaN(aimY) || float.IsInfinity(aimY))
                {
                    return false;
                }

                if (payload.Length < 16)
                {
                    dto = new K2CastDto(seq, aimX, aimY, K2CastDto.UnspecifiedDistanceRatio, hasTargetDistanceRatio: false);
                    return true;
                }

                float distRatio = reader.ReadSingle();
                if (float.IsNaN(distRatio) || float.IsInfinity(distRatio))
                {
                    return false;
                }

                if (distRatio == K2CastDto.UnspecifiedDistanceRatio)
                {
                    dto = new K2CastDto(seq, aimX, aimY, K2CastDto.UnspecifiedDistanceRatio, hasTargetDistanceRatio: false);
                    return true;
                }

                if (distRatio < 0f)
                {
                    return false;
                }

                dto = new K2CastDto(seq, aimX, aimY, distRatio, hasTargetDistanceRatio: true);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class CardSyncCodec
    {
        public static byte[] EncodeOffer(CardOffer offer)
        {
            using var stream = new MemoryStream(128);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            if (offer == null)
            {
                writer.Write(0u);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write(true);
                writer.Write((byte)0);
                writer.Flush();
                return stream.ToArray();
            }

            writer.Write(offer.OfferId);
            writer.Write((byte)offer.PicksRequired);
            writer.Write((byte)offer.PicksMade);
            writer.Write(offer.IsClosed);
            writer.Write((byte)offer.Items.Count);
            for (int i = 0; i < offer.Items.Count; i++)
            {
                writer.Write(offer.Items[i].Card.Id);
                writer.Write((byte)offer.Items[i].K2Preview);
                writer.Write(offer.Items[i].AlreadyPicked);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeOffer(byte[] payload, out SyncedCardOfferMessage message)
        {
            message = default;
            if (payload == null || payload.Length < 8) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                uint offerId = reader.ReadUInt32();
                int req = reader.ReadByte();
                int made = reader.ReadByte();
                bool closed = reader.ReadBoolean();
                int count = reader.ReadByte();
                if (count > 8) return false;

                var items = new List<SyncedCardOfferItem>(count);
                for (int i = 0; i < count; i++)
                {
                    items.Add(new SyncedCardOfferItem(reader.ReadString(), reader.ReadByte(), reader.ReadBoolean()));
                }

                message = new SyncedCardOfferMessage(offerId, req, made, closed, items);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        public static byte[] EncodeSelect(CardSelectDto dto)
        {
            using var stream = new MemoryStream(12);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(dto.OfferId);
            writer.Write((sbyte)Math.Clamp(dto.SelectedIndex, -1, 10));
            writer.Write(dto.IsReroll);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeSelect(byte[] payload, out CardSelectDto dto)
        {
            dto = default;
            if (payload == null || payload.Length < 6) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                dto = new CardSelectDto(reader.ReadUInt32(), reader.ReadSByte(), reader.ReadBoolean());
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class ExpOrbSyncCodec
    {
        public static byte[] Encode(IReadOnlyList<ExpOrbRecord> orbs)
        {
            int count = orbs != null ? Math.Min(orbs.Count, 512) : 0;
            using var stream = new MemoryStream(4 + (count * 14));
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(count);
            for (int i = 0; i < count; i++)
            {
                ExpOrbRecord o = orbs[i];
                writer.Write(o.OrbId);
                writer.Write(o.PosX);
                writer.Write(o.PosZ);
                writer.Write((ushort)Math.Clamp(o.Value, 1, ushort.MaxValue));
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out List<ExpOrbRecord> orbs)
        {
            orbs = new List<ExpOrbRecord>();
            if (payload == null || payload.Length < 4) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                int count = reader.ReadInt32();
                if (count < 0 || count > 512) return false;

                for (int i = 0; i < count; i++)
                {
                    orbs.Add(new ExpOrbRecord(reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadUInt16()));
                }

                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class CombatVisualEventCodec
    {
        public const int MaxEventsPerBatch = 32;

        public static byte[] EncodeBatch(IReadOnlyList<CombatVisualEvent> events)
        {
            int count = events != null ? Math.Min(events.Count, MaxEventsPerBatch) : 0;
            using var stream = new MemoryStream(4 + (count * 32));
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(count);
            for (int i = 0; i < count; i++)
            {
                CombatVisualEvent e = events[i];
                writer.Write((byte)e.Kind);
                writer.Write((byte)Math.Clamp(e.ActorSlot, 0, 255));
                writer.Write(e.X);
                writer.Write(e.Z);
                writer.Write(e.DirX);
                writer.Write(e.DirZ);
                writer.Write(e.Radius);
                writer.Write(e.AngleDeg);
                writer.Write(e.Value);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeBatch(byte[] payload, out List<CombatVisualEvent> events)
        {
            events = new List<CombatVisualEvent>();
            if (payload == null || payload.Length < 4) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                int count = reader.ReadInt32();
                if (count < 0 || count > 64) return false;

                for (int i = 0; i < count; i++)
                {
                    events.Add(new CombatVisualEvent(
                        (CombatVisualEventKind)reader.ReadByte(),
                        reader.ReadByte(),
                        reader.ReadSingle(),
                        reader.ReadSingle(),
                        reader.ReadSingle(),
                        reader.ReadSingle(),
                        reader.ReadSingle(),
                        reader.ReadSingle(),
                        reader.ReadInt32()));
                }

                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class ExpOrbDeltaCodec
    {
        public static byte[] EncodeDelta(IReadOnlyList<uint> removedIds, IReadOnlyList<ExpOrbRecord> addedOrbs)
        {
            int removedCount = removedIds != null ? Math.Min(removedIds.Count, 512) : 0;
            int addedCount = addedOrbs != null ? Math.Min(addedOrbs.Count, 512) : 0;
            using var stream = new MemoryStream(8 + (removedCount * 4) + (addedCount * 14));
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(removedCount);
            for (int i = 0; i < removedCount; i++)
            {
                writer.Write(removedIds[i]);
            }

            writer.Write(addedCount);
            for (int i = 0; i < addedCount; i++)
            {
                ExpOrbRecord o = addedOrbs[i];
                writer.Write(o.OrbId);
                writer.Write(o.PosX);
                writer.Write(o.PosZ);
                writer.Write((ushort)Math.Clamp(o.Value, 1, ushort.MaxValue));
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeDelta(byte[] payload, out List<uint> removedIds, out List<ExpOrbRecord> addedOrbs)
        {
            removedIds = new List<uint>();
            addedOrbs = new List<ExpOrbRecord>();
            if (payload == null || payload.Length < 8) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                int removedCount = reader.ReadInt32();
                if (removedCount < 0 || removedCount > 512) return false;
                for (int i = 0; i < removedCount; i++)
                {
                    removedIds.Add(reader.ReadUInt32());
                }

                int addedCount = reader.ReadInt32();
                if (addedCount < 0 || addedCount > 512) return false;
                for (int i = 0; i < addedCount; i++)
                {
                    addedOrbs.Add(new ExpOrbRecord(reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadUInt16()));
                }

                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public readonly struct SyncedBossState
    {
        public bool Spawned { get; }
        public bool Alive { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public float CurrentHp { get; }
        public float MaxHp { get; }

        public SyncedBossState(bool spawned, bool alive, float posX, float posZ, float currentHp, float maxHp)
        {
            Spawned = spawned;
            Alive = alive;
            PosX = posX;
            PosZ = posZ;
            CurrentHp = currentHp;
            MaxHp = maxHp;
        }
    }

    public readonly struct SyncedHeartState
    {
        public uint HeartId { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public bool IsCollected { get; }

        public SyncedHeartState(uint heartId, float posX, float posZ, bool isCollected)
        {
            HeartId = heartId;
            PosX = posX;
            PosZ = posZ;
            IsCollected = isCollected;
        }
    }

    public readonly struct SyncedAltarState
    {
        public uint AltarId { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public float Radius { get; }
        public bool IsActive { get; }

        public SyncedAltarState(uint altarId, float posX, float posZ, float radius, bool isActive)
        {
            AltarId = altarId;
            PosX = posX;
            PosZ = posZ;
            Radius = radius;
            IsActive = isActive;
        }
    }

    public readonly struct SyncedWorldPropsMessage
    {
        public bool RevivesLocked { get; }
        public SyncedBossState Boss { get; }
        public IReadOnlyList<SyncedHeartState> Hearts { get; }
        public IReadOnlyList<SyncedAltarState> Altars { get; }
        public IReadOnlyList<MatchRankingEntry> Rankings { get; }

        public SyncedWorldPropsMessage(
            bool revivesLocked,
            SyncedBossState boss,
            IReadOnlyList<SyncedHeartState> hearts,
            IReadOnlyList<SyncedAltarState> altars,
            IReadOnlyList<MatchRankingEntry> rankings)
        {
            RevivesLocked = revivesLocked;
            Boss = boss;
            Hearts = hearts ?? Array.Empty<SyncedHeartState>();
            Altars = altars ?? Array.Empty<SyncedAltarState>();
            Rankings = rankings ?? Array.Empty<MatchRankingEntry>();
        }
    }

    public static class WorldPropsSyncCodec
    {
        public static byte[] Encode(SyncedWorldPropsMessage msg)
        {
            using var stream = new MemoryStream(256);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(msg.RevivesLocked);
            writer.Write(msg.Boss.Spawned);
            writer.Write(msg.Boss.Alive);
            writer.Write(msg.Boss.PosX);
            writer.Write(msg.Boss.PosZ);
            writer.Write(msg.Boss.CurrentHp);
            writer.Write(msg.Boss.MaxHp);

            writer.Write((byte)Math.Clamp(msg.Hearts.Count, 0, 64));
            for (int i = 0; i < Math.Min(msg.Hearts.Count, 64); i++)
            {
                SyncedHeartState h = msg.Hearts[i];
                writer.Write(h.HeartId);
                writer.Write(h.PosX);
                writer.Write(h.PosZ);
                writer.Write(h.IsCollected);
            }

            writer.Write((byte)Math.Clamp(msg.Altars.Count, 0, 16));
            for (int i = 0; i < Math.Min(msg.Altars.Count, 16); i++)
            {
                SyncedAltarState a = msg.Altars[i];
                writer.Write(a.AltarId);
                writer.Write(a.PosX);
                writer.Write(a.PosZ);
                writer.Write(a.Radius);
                writer.Write(a.IsActive);
            }

            writer.Write((byte)Math.Clamp(msg.Rankings.Count, 0, 16));
            for (int i = 0; i < Math.Min(msg.Rankings.Count, 16); i++)
            {
                MatchRankingEntry r = msg.Rankings[i];
                writer.Write((byte)Math.Clamp(r.Rank, 0, 255));
                writer.Write(r.IsSharedRank);
                writer.Write(r.PlayerId.Value.ToByteArray());
                writer.Write(r.DisplayName ?? string.Empty);
                writer.Write((byte)Math.Clamp(r.SlotIndex, 0, 255));
                writer.Write((ushort)Math.Clamp(r.Kills, 0, ushort.MaxValue));
                writer.Write((ushort)Math.Clamp(r.Level, 1, ushort.MaxValue));
                writer.Write(r.TotalPlayerDamageDealt);
                writer.Write(r.KilledBoss);
                writer.Write(r.IsSurvivor);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out SyncedWorldPropsMessage msg)
        {
            msg = default;
            if (payload == null || payload.Length < 19) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                bool locked = reader.ReadBoolean();
                var boss = new SyncedBossState(
                    reader.ReadBoolean(),
                    reader.ReadBoolean(),
                    reader.ReadSingle(),
                    reader.ReadSingle(),
                    reader.ReadSingle(),
                    reader.ReadSingle());

                int heartCount = reader.ReadByte();
                var hearts = new List<SyncedHeartState>(heartCount);
                for (int i = 0; i < heartCount; i++)
                {
                    hearts.Add(new SyncedHeartState(reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadBoolean()));
                }

                int altarCount = reader.ReadByte();
                var altars = new List<SyncedAltarState>(altarCount);
                for (int i = 0; i < altarCount; i++)
                {
                    altars.Add(new SyncedAltarState(reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadBoolean()));
                }

                int rankCount = reader.ReadByte();
                var ranks = new List<MatchRankingEntry>(rankCount);
                for (int i = 0; i < rankCount; i++)
                {
                    byte rank = reader.ReadByte();
                    bool shared = reader.ReadBoolean();
                    byte[] gBytes = reader.ReadBytes(16);
                    var pid = gBytes.Length == 16 && new Guid(gBytes) != Guid.Empty ? new PlayerId(new Guid(gBytes)) : PlayerId.Empty;
                    ranks.Add(new MatchRankingEntry(
                        rank,
                        shared,
                        pid,
                        reader.ReadString(),
                        reader.ReadByte(),
                        reader.ReadUInt16(),
                        reader.ReadUInt16(),
                        reader.ReadSingle(),
                        reader.ReadBoolean(),
                        reader.ReadBoolean()));
                }

                msg = new SyncedWorldPropsMessage(locked, boss, hearts, altars, ranks);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public readonly struct SyncedPrivateHeartsMessage
    {
        public PlayerId OwnerPlayerId { get; }
        public int HeartsCollected { get; }
        public int HeartsRequired { get; }
        public IReadOnlyList<SyncedHeartState> Hearts { get; }

        public SyncedPrivateHeartsMessage(
            PlayerId ownerPlayerId,
            int heartsCollected,
            int heartsRequired,
            IReadOnlyList<SyncedHeartState> hearts)
        {
            OwnerPlayerId = ownerPlayerId;
            HeartsCollected = Math.Max(0, heartsCollected);
            HeartsRequired = Math.Max(1, heartsRequired);
            Hearts = hearts ?? Array.Empty<SyncedHeartState>();
        }
    }

    public static class PrivateHeartsSyncCodec
    {
        public const int MaxPrivateHearts = 16;

        public static byte[] Encode(SyncedPrivateHeartsMessage msg)
        {
            int count = Math.Min(msg.Hearts.Count, MaxPrivateHearts);
            using var stream = new MemoryStream(19 + (count * 13));
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(msg.OwnerPlayerId.Value.ToByteArray());
            writer.Write((byte)Math.Clamp(msg.HeartsCollected, 0, 255));
            writer.Write((byte)Math.Clamp(msg.HeartsRequired, 1, 255));
            writer.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                SyncedHeartState h = msg.Hearts[i];
                writer.Write(h.HeartId);
                writer.Write(h.PosX);
                writer.Write(h.PosZ);
                writer.Write(h.IsCollected);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out SyncedPrivateHeartsMessage msg)
        {
            msg = default;
            if (payload == null || payload.Length < 19) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                byte[] guidBytes = reader.ReadBytes(16);
                if (guidBytes.Length != 16) return false;
                var guid = new Guid(guidBytes);
                PlayerId ownerId = guid == Guid.Empty ? PlayerId.Empty : new PlayerId(guid);
                int collected = reader.ReadByte();
                int required = reader.ReadByte();
                int count = reader.ReadByte();
                if (count > MaxPrivateHearts) return false;

                var hearts = new List<SyncedHeartState>(count);
                for (int i = 0; i < count; i++)
                {
                    hearts.Add(new SyncedHeartState(reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadBoolean()));
                }

                msg = new SyncedPrivateHeartsMessage(ownerId, collected, Math.Max(1, required), hearts);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class DevCommandCodec
    {
        public static byte[] Encode(DeveloperCommand cmd)
        {
            using var stream = new MemoryStream(64);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write((byte)cmd.Kind);
            writer.Write(cmd.TargetPlayerId.Value.ToByteArray());
            writer.Write(cmd.IntValue);
            writer.Write(cmd.FloatValue);
            writer.Write(cmd.StringValue ?? string.Empty);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out DeveloperCommand cmd)
        {
            cmd = default;
            if (payload == null || payload.Length < 25) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                byte rawKind = reader.ReadByte();
                if (!Enum.IsDefined(typeof(DevCommandKind), (int)rawKind)) return false;

                byte[] guidBytes = reader.ReadBytes(16);
                if (guidBytes.Length != 16) return false;
                var guid = new Guid(guidBytes);
                PlayerId targetId = guid == Guid.Empty ? PlayerId.Empty : new PlayerId(guid);
                cmd = new DeveloperCommand(
                    (DevCommandKind)rawKind,
                    targetId,
                    reader.ReadInt32(),
                    reader.ReadSingle(),
                    reader.ReadString());
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }

    public static class LobbyActionCodec
    {
        public static byte[] EncodeCharacterId(string characterId)
        {
            using var stream = new MemoryStream(32);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(characterId ?? CharacterCatalog.DefaultCharacterId);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeCharacterId(byte[] payload, out string characterId)
        {
            characterId = CharacterCatalog.DefaultCharacterId;
            if (payload == null || payload.Length == 0) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                characterId = reader.ReadString();
                return !string.IsNullOrWhiteSpace(characterId);
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        public static byte[] EncodeReady(bool isReady) => new[] { isReady ? (byte)1 : (byte)0 };

        public static bool TryDecodeReady(byte[] payload, out bool isReady)
        {
            isReady = false;
            if (payload == null || payload.Length < 1) return false;
            isReady = payload[0] != 0;
            return true;
        }
    }

    public readonly struct SyncedK2ChainEntry
    {
        public uint EntryId { get; }
        public string CardId { get; }
        public bool IsPlayerChosen { get; }

        public SyncedK2ChainEntry(uint entryId, string cardId, bool isPlayerChosen)
        {
            EntryId = entryId;
            CardId = cardId ?? string.Empty;
            IsPlayerChosen = isPlayerChosen;
        }
    }

    public sealed class SyncedK2ChainMessage
    {
        public PlayerId OwnerPlayerId { get; }
        public uint SyncVersion { get; }
        public IReadOnlyList<SyncedK2ChainEntry> Entries { get; }

        public SyncedK2ChainMessage(PlayerId ownerPlayerId, IReadOnlyList<SyncedK2ChainEntry> entries, uint syncVersion = 0u)
        {
            OwnerPlayerId = ownerPlayerId;
            SyncVersion = syncVersion;
            Entries = entries ?? Array.Empty<SyncedK2ChainEntry>();
        }
    }

    public static class K2ChainSyncCodec
    {
        public static bool TryAcceptInOrder(SyncedK2ChainMessage msg, ref uint lastAcceptedVersion)
        {
            if (msg == null) return false;
            if (msg.SyncVersion != 0u && msg.SyncVersion <= lastAcceptedVersion)
            {
                return false;
            }

            if (msg.SyncVersion != 0u)
            {
                lastAcceptedVersion = msg.SyncVersion;
            }

            return true;
        }

        public static byte[] Encode(SyncedK2ChainMessage msg)
        {
            int count = msg?.Entries != null ? msg.Entries.Count : 0;
            using var stream = new MemoryStream(44 + (count * 20));
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(msg != null ? msg.OwnerPlayerId.ToString() : string.Empty);
            writer.Write(msg != null ? msg.SyncVersion : 0u);
            writer.Write(count);
            for (int i = 0; i < count; i++)
            {
                SyncedK2ChainEntry e = msg.Entries[i];
                writer.Write(e.EntryId);
                writer.Write(e.CardId ?? string.Empty);
                writer.Write(e.IsPlayerChosen);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out SyncedK2ChainMessage msg)
        {
            msg = null;
            if (payload == null || payload.Length < 9) return false;

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                string rawId = reader.ReadString();
                if (!PlayerId.TryParse(rawId, out PlayerId ownerId)) return false;
                uint syncVersion = reader.ReadUInt32();
                int count = reader.ReadInt32();
                if (count < 0 || count > 100000) return false;
                var entries = new List<SyncedK2ChainEntry>(count);
                for (int i = 0; i < count; i++)
                {
                    uint entryId = reader.ReadUInt32();
                    string cardId = reader.ReadString();
                    bool isPlayerChosen = reader.ReadBoolean();
                    entries.Add(new SyncedK2ChainEntry(entryId, cardId, isPlayerChosen));
                }

                msg = new SyncedK2ChainMessage(ownerId, entries, syncVersion);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }
    }
}
