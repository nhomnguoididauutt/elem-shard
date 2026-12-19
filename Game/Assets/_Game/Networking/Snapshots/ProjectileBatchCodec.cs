using System;
using System.Collections.Generic;
using System.IO;

namespace Arena.Networking
{
    public readonly struct ProjectileChunkMessage
    {
        public uint TickSeq { get; }
        public byte ChunkIndex { get; }
        public byte ChunkCount { get; }
        public IReadOnlyList<SyncedProjectileState> Projectiles { get; }

        public ProjectileChunkMessage(uint tickSeq, byte chunkIndex, byte chunkCount, IReadOnlyList<SyncedProjectileState> projectiles)
        {
            TickSeq = tickSeq;
            ChunkIndex = chunkIndex;
            ChunkCount = chunkCount;
            Projectiles = projectiles ?? Array.Empty<SyncedProjectileState>();
        }
    }

    // Dedicated 20Hz UnreliableSequenced chunked stream so 60+ projectiles never truncate silently inside RoomSnapshot.
    public static class ProjectileBatchCodec
    {
        public const int MaxChunkBytes = 1200;
        public const int MaxProjectilesPerChunk = 30;
        private const int HeaderBytes = 8;

        public static List<byte[]> EncodeChunks(uint tickSeq, IReadOnlyList<SyncedProjectileState> projectiles)
        {
            var result = new List<byte[]>();
            int total = projectiles != null ? projectiles.Count : 0;
            if (total == 0)
            {
                result.Add(EncodeSingleChunk(tickSeq, chunkIndex: 0, chunkCount: 1, projectiles, startIndex: 0, count: 0));
                return result;
            }

            int chunkCount = Math.Min(255, (total + MaxProjectilesPerChunk - 1) / MaxProjectilesPerChunk);
            for (int c = 0; c < chunkCount; c++)
            {
                int start = c * MaxProjectilesPerChunk;
                int count = Math.Min(MaxProjectilesPerChunk, total - start);
                result.Add(EncodeSingleChunk(tickSeq, (byte)c, (byte)chunkCount, projectiles, start, count));
            }

            return result;
        }

        private static byte[] EncodeSingleChunk(
            uint tickSeq,
            byte chunkIndex,
            byte chunkCount,
            IReadOnlyList<SyncedProjectileState> source,
            int startIndex,
            int count)
        {
            using var stream = new MemoryStream(HeaderBytes + (count * 16));
            using var writer = new BinaryWriter(stream);
            writer.Write(tickSeq);
            writer.Write(chunkIndex);
            writer.Write(chunkCount);
            writer.Write((ushort)count);
            for (int i = 0; i < count; i++)
            {
                SyncedProjectileState p = source[startIndex + i];
                writer.Write(p.Id);
                writer.Write((byte)Math.Clamp(p.OwnerSlot, 0, 255));
                writer.Write(p.Kind);
                writer.Write(QuantizePos(p.X));
                writer.Write(QuantizePos(p.Z));
                writer.Write(QuantizeAxis(p.DirX));
                writer.Write(QuantizeAxis(p.DirZ));
                writer.Write((ushort)Math.Clamp((int)MathF.Round(p.Radius * 100f), 0, ushort.MaxValue));
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeChunk(byte[] payload, out ProjectileChunkMessage chunk)
        {
            chunk = default;
            if (payload == null || payload.Length < HeaderBytes || payload.Length > MaxChunkBytes)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream);
                uint tickSeq = reader.ReadUInt32();
                byte chunkIndex = reader.ReadByte();
                byte chunkCount = reader.ReadByte();
                ushort count = reader.ReadUInt16();
                if (chunkCount == 0 || chunkIndex >= chunkCount || count > MaxProjectilesPerChunk)
                {
                    return false;
                }

                var list = new List<SyncedProjectileState>(count);
                for (int i = 0; i < count; i++)
                {
                    list.Add(new SyncedProjectileState(
                        reader.ReadUInt32(),
                        reader.ReadByte(),
                        reader.ReadByte(),
                        reader.ReadInt16() / 100f,
                        reader.ReadInt16() / 100f,
                        reader.ReadSByte() / 127f,
                        reader.ReadSByte() / 127f,
                        reader.ReadUInt16() / 100f));
                }

                chunk = new ProjectileChunkMessage(tickSeq, chunkIndex, chunkCount, list);
                return true;
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        private static short QuantizePos(float v) => (short)Math.Clamp((int)MathF.Round(v * 100f), short.MinValue, short.MaxValue);
        private static sbyte QuantizeAxis(float v) => (sbyte)Math.Clamp((int)MathF.Round(v * 127f), -127, 127);
    }

    public sealed class ProjectileBatchAssembler
    {
        private const double PendingExpireSeconds = 0.25;
        private const double DisplayExpireSeconds = 0.40;

        private readonly List<SyncedProjectileState> _active = new List<SyncedProjectileState>(64);
        private readonly Dictionary<uint, PendingTick> _pending = new Dictionary<uint, PendingTick>();
        private uint _lastCompletedTick;
        private double _lastCommitTimeSeconds;
        private bool _hasCompletedAny;

        public IReadOnlyList<SyncedProjectileState> ActiveProjectiles => _active;
        public uint LastCompletedTick => _lastCompletedTick;

        private sealed class PendingTick
        {
            public byte ChunkCount;
            public double FirstSeenSeconds;
            public readonly HashSet<byte> ReceivedIndices = new HashSet<byte>();
            public readonly List<SyncedProjectileState> Items = new List<SyncedProjectileState>(64);
        }

        public bool Ingest(ProjectileChunkMessage chunk, double nowSeconds)
        {
            if (chunk.ChunkCount == 0 || chunk.ChunkIndex >= chunk.ChunkCount)
            {
                return false;
            }

            // Never mix or regress to stale ticks older than what is already displayed.
            if (_hasCompletedAny && chunk.TickSeq <= _lastCompletedTick)
            {
                return false;
            }

            PruneExpired(nowSeconds);

            if (chunk.ChunkCount == 1)
            {
                CommitTick(chunk.TickSeq, chunk.Projectiles, nowSeconds);
                return true;
            }

            if (!_pending.TryGetValue(chunk.TickSeq, out PendingTick p))
            {
                p = new PendingTick
                {
                    ChunkCount = chunk.ChunkCount,
                    FirstSeenSeconds = nowSeconds
                };
                _pending[chunk.TickSeq] = p;
            }

            if (p.ReceivedIndices.Add(chunk.ChunkIndex))
            {
                for (int i = 0; i < chunk.Projectiles.Count; i++)
                {
                    p.Items.Add(chunk.Projectiles[i]);
                }
            }

            if (p.ReceivedIndices.Count == p.ChunkCount)
            {
                CommitTick(chunk.TickSeq, p.Items, nowSeconds);
                return true;
            }

            return false;
        }

        public void PruneExpired(double nowSeconds)
        {
            var expiredTicks = new List<uint>();
            foreach (var kv in _pending)
            {
                if (nowSeconds - kv.Value.FirstSeenSeconds > PendingExpireSeconds)
                {
                    expiredTicks.Add(kv.Key);
                }
            }

            for (int i = 0; i < expiredTicks.Count; i++)
            {
                _pending.Remove(expiredTicks[i]);
            }

            if (_hasCompletedAny && _active.Count > 0 && nowSeconds - _lastCommitTimeSeconds > DisplayExpireSeconds)
            {
                _active.Clear();
            }
        }

        public void Reset()
        {
            _active.Clear();
            _pending.Clear();
            _lastCompletedTick = 0u;
            _hasCompletedAny = false;
            _lastCommitTimeSeconds = 0.0;
        }

        private void CommitTick(uint tickSeq, IReadOnlyList<SyncedProjectileState> items, double nowSeconds)
        {
            _active.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                _active.Add(items[i]);
            }

            _lastCompletedTick = tickSeq;
            _lastCommitTimeSeconds = nowSeconds;
            _hasCompletedAny = true;

            var obsolete = new List<uint>();
            foreach (uint k in _pending.Keys)
            {
                if (k <= tickSeq) obsolete.Add(k);
            }

            for (int i = 0; i < obsolete.Count; i++)
            {
                _pending.Remove(obsolete[i]);
            }
        }
    }
}
