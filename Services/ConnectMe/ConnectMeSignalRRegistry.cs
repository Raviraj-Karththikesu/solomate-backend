using System.Collections.Concurrent;

namespace Solo_Mate_backend.Services.ConnectMe;

public sealed record ConnectMeSignalRSession(
    string ConnectionId,
    Guid UserId,
    Guid TokenFamilyId,
    long ExpiresAtUnixSeconds);

public sealed class ConnectMeSignalRRegistry
{
    private sealed class Entry(
        ConnectMeSignalRSession session)
    {
        public ConnectMeSignalRSession Session { get; } =
            session;

        public ConcurrentDictionary<Guid, byte>
            Subscriptions { get; } = new();
    }

    private readonly ConcurrentDictionary<string, Entry>
        _connections = new(StringComparer.Ordinal);

    public bool Register(
        ConnectMeSignalRSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (string.IsNullOrWhiteSpace(
                session.ConnectionId) ||
            session.UserId == Guid.Empty ||
            session.TokenFamilyId == Guid.Empty ||
            session.ExpiresAtUnixSeconds <= 0)
        {
            return false;
        }

        return _connections.TryAdd(
            session.ConnectionId,
            new Entry(session));
    }

    public void Remove(string connectionId)
    {
        _connections.TryRemove(connectionId, out _);
    }

    public bool TrySubscribe(
        string connectionId,
        Guid actorId,
        Guid conversationId)
    {
        if (conversationId == Guid.Empty ||
            !_connections.TryGetValue(
                connectionId, out var entry) ||
            entry.Session.UserId != actorId)
        {
            return false;
        }

        entry.Subscriptions.TryAdd(
            conversationId, 0);

        return _connections.TryGetValue(
            connectionId, out var current) &&
            ReferenceEquals(current, entry);
    }

    public void Unsubscribe(
        string connectionId,
        Guid conversationId)
    {
        if (_connections.TryGetValue(
            connectionId, out var entry))
        {
            entry.Subscriptions.TryRemove(
                conversationId, out _);
        }
    }

    public bool IsSubscribed(
        string connectionId,
        Guid actorId,
        Guid conversationId)
    {
        return _connections.TryGetValue(
                   connectionId, out var entry) &&
               entry.Session.UserId == actorId &&
               entry.Subscriptions.ContainsKey(
                   conversationId);
    }

    public IReadOnlyList<ConnectMeSignalRSession>
        GetConversationSubscribers(
            Guid conversationId)
    {
        return _connections.Values
            .Where(entry =>
                entry.Subscriptions.ContainsKey(
                    conversationId))
            .Select(entry => entry.Session)
            .ToArray();
    }

    public IReadOnlyList<ConnectMeSignalRSession>
        GetUserSessions(Guid userId)
    {
        return _connections.Values
            .Where(entry =>
                entry.Session.UserId == userId)
            .Select(entry => entry.Session)
            .ToArray();
    }

    public void RevokeConversation(
        Guid conversationId)
    {
        foreach (var entry in _connections.Values)
        {
            entry.Subscriptions.TryRemove(
                conversationId, out _);
        }
    }
}