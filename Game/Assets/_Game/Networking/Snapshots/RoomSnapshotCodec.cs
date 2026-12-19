using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Arena.Core;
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
            int rerollCharges = 0)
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

        public RoomSnapshotMessage(
            string roomId,
            string roomName,
            RoomState state,
            int maxPlayers,
            string protocolVersion,
            IReadOnlyList<SyncedSlotState> slots,
            IReadOnlyList<SyncedProjectileState> projectiles = null)
        {
            RoomId = roomId ?? string.Empty;
            RoomName = roomName ?? string.Empty;
            State = state;
            MaxPlayers = maxPlayers;
            ProtocolVersion = protocolVersion ?? string.Empty;
            Slots = slots ?? Array.Empty<SyncedSlotState>();
            Projectiles = projectiles ?? Array.Empty<SyncedProjectileState>();
        }
    }

    public readonly struct SessionTokenMessage
    {
        public PlayerId PlayerId { get; }
        public int SlotIndex { get; }
        public string ReconnectToken { get; }

        public SessionTokenMessage(PlayerId playerId, int slotIndex, string reconnectToken)
        {
            PlayerId = playerId;
            SlotIndex = slotIndex;
            ReconnectToken = reconnectToken ?? string.Empty;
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
        private const int MaxProjectilesInSnapshot = 128;

        public static byte[] Encode(RoomSnapshotMessage message)
        {
            using var stream = new MemoryStream(640);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(message.RoomId ?? string.Empty);
            writer.Write(message.RoomName ?? string.Empty);
            writer.Write((byte)message.State);
            writer.Write(message.MaxPlayers);
            writer.Write(message.ProtocolVersion ?? string.Empty);
            writer.Write(message.Slots.Count);

            for (int i = 0; i < message.Slots.Count; i++)
            {
                SyncedSlotState slot = message.Slots[i];
                writer.Write(slot.SlotIndex);
                writer.Write(slot.PlayerId.ToString());
                writer.Write(slot.DisplayName ?? string.Empty);
                writer.Write((byte)slot.ConnectionState);
                writer.Write(slot.IsHost);
                writer.Write(slot.IsBot);
                writer.Write(slot.PosX);
                writer.Write(slot.PosZ);
                writer.Write(slot.CharacterId ?? CharacterCatalog.DefaultCharacterId);
                writer.Write(slot.IsReady);
                writer.Write(slot.AimX);
                writer.Write(slot.AimZ);
                writer.Write(slot.CurrentHp);
                writer.Write(slot.MaxHp);
                writer.Write(slot.LifeState);
                writer.Write(slot.IsInvulnerable);
                writer.Write(slot.Kills);
                writer.Write(slot.TotalPlayerDamageDealt);
                writer.Write(slot.Level);
                writer.Write(slot.CurrentExp);
                writer.Write(slot.ExpToNextLevel);
                writer.Write(slot.PendingUpgradeCount);
                writer.Write(slot.K1Cooldown);
                writer.Write(slot.K2Cooldown);
                writer.Write((byte)Math.Clamp(slot.K2SkillCount, 0, 255));
                writer.Write(slot.K2DominantElement);
                writer.Write(slot.ShieldAmount);
                writer.Write(slot.IsStealthed);
                writer.Write((byte)Math.Clamp(slot.RerollCharges, 0, 255));
            }

            int projCount = Math.Min(message.Projectiles.Count, MaxProjectilesInSnapshot);
            writer.Write(projCount);
            for (int i = 0; i < projCount; i++)
            {
                SyncedProjectileState p = message.Projectiles[i];
                writer.Write(p.Id);
                writer.Write((byte)Math.Clamp(p.OwnerSlot, 0, 255));
                writer.Write(p.Kind);
                writer.Write(p.X);
                writer.Write(p.Z);
                writer.Write(p.DirX);
                writer.Write(p.DirZ);
                writer.Write(p.Radius);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out RoomSnapshotMessage message)
        {
            message = default;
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

                int maxPlayers = reader.ReadInt32();
                string version = reader.ReadString();
                int count = reader.ReadInt32();
                if (count < 0 || count > 32) return false;

                var slots = new List<SyncedSlotState>(count);
                for (int i = 0; i < count; i++)
                {
                    int slotIndex = reader.ReadInt32();
                    if (!PlayerId.TryParse(reader.ReadString(), out PlayerId pid)) return false;

                    string displayName = reader.ReadString();
                    byte rawConn = reader.ReadByte();
                    if (!Enum.IsDefined(typeof(ConnectionState), (int)rawConn)) return false;

                    bool isHost = reader.ReadBoolean();
                    bool isBot = reader.ReadBoolean();
                    float posX = reader.ReadSingle();
                    float posZ = reader.ReadSingle();
                    string characterId = reader.ReadString();
                    bool isReady = reader.ReadBoolean();
                    float aimX = reader.ReadSingle();
                    float aimZ = reader.ReadSingle();
                    float currentHp = reader.ReadSingle();
                    float maxHp = reader.ReadSingle();
                    byte lifeState = reader.ReadByte();
                    bool isInvuln = reader.ReadBoolean();
                    int kills = reader.ReadInt32();
                    float dmgDealt = reader.ReadSingle();
                    int level = reader.ReadInt32();
                    int currentExp = reader.ReadInt32();
                    int expToNext = reader.ReadInt32();
                    int pendingUpgrades = reader.ReadInt32();
                    float k1Cd = reader.ReadSingle();
                    float k2Cd = reader.ReadSingle();
                    int k2Count = reader.ReadByte();
                    byte k2Dom = reader.ReadByte();
                    float shield = reader.ReadSingle();
                    bool stealthed = reader.ReadBoolean();
                    int rerolls = reader.ReadByte();

                    slots.Add(new SyncedSlotState(
                        slotIndex, pid, displayName, (ConnectionState)rawConn, isHost, isBot, posX, posZ,
                        characterId, isReady, aimX, aimZ, currentHp, maxHp, lifeState, isInvuln, kills, dmgDealt,
                        level, currentExp, expToNext, pendingUpgrades, k1Cd, k2Cd, k2Count, k2Dom, shield, stealthed, rerolls));
                }

                var projectiles = new List<SyncedProjectileState>();
                if (stream.Position < stream.Length)
                {
                    int projCount = reader.ReadInt32();
                    if (projCount < 0 || projCount > MaxProjectilesInSnapshot) return false;

                    for (int i = 0; i < projCount; i++)
                    {
                        projectiles.Add(new SyncedProjectileState(
                            reader.ReadUInt32(),
                            reader.ReadByte(),
                            reader.ReadByte(),
                            reader.ReadSingle(),
                            reader.ReadSingle(),
                            reader.ReadSingle(),
                            reader.ReadSingle(),
                            reader.ReadSingle()));
                    }
                }

                message = new RoomSnapshotMessage(roomId, roomName, (RoomState)rawState, maxPlayers, version, slots, projectiles);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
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

                message = new SessionTokenMessage(pid, reader.ReadInt32(), reader.ReadString());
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
                dto = new K2CastDto(reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle());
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
        public static byte[] EncodeBatch(IReadOnlyList<CombatVisualEvent> events)
        {
            int count = events != null ? Math.Min(events.Count, 64) : 0;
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
}
