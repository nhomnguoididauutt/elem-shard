using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Session;
using Unity.Netcode;

namespace Arena.Networking.Unity
{
    public sealed class NgoLanSessionBridge : IDisposable
    {
        private readonly NetworkManager _networkManager;
        private readonly RoomSession _session;
        private readonly Dictionary<ulong, PlayerId> _clientIdToPlayerId = new Dictionary<ulong, PlayerId>();
        private readonly Dictionary<ulong, JoinResult> _pendingApprovedJoins = new Dictionary<ulong, JoinResult>();
        private bool _attached;
        private bool _disposed;

        public NgoLanSessionBridge(NetworkManager networkManager, RoomSession session)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public void AttachHostCallbacks()
        {
            if (_disposed || _attached)
            {
                return;
            }

            _networkManager.ConnectionApprovalCallback = HandleConnectionApproval;
            _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            _attached = true;
        }

        public void DetachCallbacks()
        {
            if (!_attached)
            {
                return;
            }

            if (_networkManager != null)
            {
                _networkManager.ConnectionApprovalCallback = null;
                _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            _clientIdToPlayerId.Clear();
            _pendingApprovedJoins.Clear();
            _attached = false;
        }

        public bool TryGetPlayerId(ulong clientNetworkId, out PlayerId playerId)
        {
            return _clientIdToPlayerId.TryGetValue(clientNetworkId, out playerId);
        }

        public bool TryGetClientNetworkId(PlayerId playerId, out ulong clientNetworkId)
        {
            foreach (var kv in _clientIdToPlayerId)
            {
                if (kv.Value == playerId)
                {
                    clientNetworkId = kv.Key;
                    return true;
                }
            }

            clientNetworkId = 0ul;
            return false;
        }

        public bool TryConsumeApprovedJoin(ulong clientNetworkId, out JoinResult result)
        {
            if (_pendingApprovedJoins.TryGetValue(clientNetworkId, out result))
            {
                _pendingApprovedJoins.Remove(clientNetworkId);
                return true;
            }

            result = default;
            return false;
        }

        public void Shutdown()
        {
            DetachCallbacks();
            _session.CloseRoom();
            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            DetachCallbacks();
        }

        private void HandleConnectionApproval(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Pending = false;

            if (!JoinPayloadCodec.TryDecode(request.Payload, out JoinRequestDto dto))
            {
                response.Approved = false;
                response.Reason = SessionErrorCode.InvalidRoomConfig.ToCodeString();
                return;
            }

            if (request.ClientNetworkId == NetworkManager.ServerClientId && dto.PlayerId == _session.HostPlayerId)
            {
                response.Approved = true;
                _clientIdToPlayerId[request.ClientNetworkId] = dto.PlayerId;
                return;
            }

            JoinResult result = _session.EvaluateJoin(dto.ToSessionRequest());
            response.Approved = result.Approved;

            if (result.Approved)
            {
                _clientIdToPlayerId[request.ClientNetworkId] = dto.PlayerId;
                _pendingApprovedJoins[request.ClientNetworkId] = result;
            }
            else
            {
                response.Reason = result.ErrorCode;
            }
        }

        private void HandleClientDisconnected(ulong clientNetworkId)
        {
            if (!_clientIdToPlayerId.TryGetValue(clientNetworkId, out PlayerId playerId))
            {
                return;
            }

            _clientIdToPlayerId.Remove(clientNetworkId);
            _pendingApprovedJoins.Remove(clientNetworkId);
            _session.HandleClientDisconnected(playerId);
        }
    }
}
