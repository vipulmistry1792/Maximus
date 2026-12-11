using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace Maximus.AI.Agent;

/// <summary>
/// Thread-safe, per-user conversation store preventing cross-user session hijacking
/// and keeping bounded conversation context for follow-up instructions.
/// </summary>
public sealed class AgentConversationStore
{
    private sealed class ConversationBucket
    {
        public string OwnerUserId { get; init; } = string.Empty;
        public List<AgentConversationTurn> Turns { get; } = new();
        public object SyncRoot { get; } = new();
    }

    private readonly ConcurrentDictionary<string, ConversationBucket> _conversations = new(StringComparer.Ordinal);
    private readonly int _historyLimit;

    public AgentConversationStore(int historyLimit = 20) =>
        _historyLimit = Math.Max(4, historyLimit);

    public string EnsureConversation(string? requestedConversationId, string userId)
    {
        if (!string.IsNullOrWhiteSpace(requestedConversationId) &&
            _conversations.TryGetValue(requestedConversationId, out var existing) &&
            string.Equals(existing.OwnerUserId, userId, StringComparison.OrdinalIgnoreCase))
        {
            return requestedConversationId;
        }

        var id = string.IsNullOrWhiteSpace(requestedConversationId) || _conversations.ContainsKey(requestedConversationId)
            ? Guid.NewGuid().ToString("N")
            : requestedConversationId;

        _conversations.TryAdd(id, new ConversationBucket { OwnerUserId = userId });
        return id;
    }

    public IReadOnlyList<AgentConversationTurn> GetHistory(string conversationId, string userId)
    {
        if (!_conversations.TryGetValue(conversationId, out var bucket) ||
            !string.Equals(bucket.OwnerUserId, userId, StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<AgentConversationTurn>();
        }

        lock (bucket.SyncRoot)
        {
            return bucket.Turns.ToList();
        }
    }

    public void AppendTurn(string conversationId, string userId, AgentConversationTurn turn)
    {
        if (!_conversations.TryGetValue(conversationId, out var bucket) ||
            !string.Equals(bucket.OwnerUserId, userId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        lock (bucket.SyncRoot)
        {
            bucket.Turns.Add(turn);
            while (bucket.Turns.Count > _historyLimit)
                bucket.Turns.RemoveAt(0);
        }
    }
}

/// <summary>
/// Cryptographically random single-use confirmation token store bound strictly to user + conversation + action.
/// </summary>
public sealed class PendingConfirmationStore
{
    private readonly ConcurrentDictionary<string, PendingAgentConfirmation> _pending = new(StringComparer.Ordinal);
    private readonly int _expiryMinutes;

    public PendingConfirmationStore(int expiryMinutes = 10) =>
        _expiryMinutes = Math.Max(1, expiryMinutes);

    public PendingAgentConfirmation Issue(
        string conversationId,
        string userId,
        AgentToolDefinition tool,
        IReadOnlyDictionary<string, object?> normalizedArguments,
        IReadOnlyList<AgentPlannedStep> remainingSteps,
        string? deviceId = null)
    {
        PruneExpired();

        Span<byte> bytes = stackalloc byte[24];
        RandomNumberGenerator.Fill(bytes);
        var token = Convert.ToHexString(bytes).ToLowerInvariant();

        var argPreview = string.Join(", ", normalizedArguments.Select(kv => $"{kv.Key}={kv.Value}"));
        var confirmation = new PendingAgentConfirmation
        {
            Token = token,
            ConversationId = conversationId,
            UserId = userId,
            ToolName = tool.Name,
            Module = tool.Module,
            HumanSummary = $"Confirm executing '{tool.Name}' ({tool.Module}) with [{(string.IsNullOrEmpty(argPreview) ? "no arguments" : argPreview)}]?",
            Arguments = new Dictionary<string, object?>(normalizedArguments, StringComparer.OrdinalIgnoreCase),
            RemainingSteps = remainingSteps.ToList(),
            DeviceId = deviceId,
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(_expiryMinutes)
        };

        _pending[token] = confirmation;
        return confirmation;
    }

    public bool TryConsume(string token, string userId, out PendingAgentConfirmation? confirmation, out string reason)
    {
        confirmation = null;
        reason = string.Empty;

        if (string.IsNullOrWhiteSpace(token) || !_pending.TryGetValue(token, out var item))
        {
            reason = "Confirmation token was not found or has already expired.";
            return false;
        }

        lock (item)
        {
            if (item.Consumed)
            {
                reason = "Confirmation token has already been used.";
                return false;
            }

            if (DateTimeOffset.UtcNow > item.ExpiresAtUtc)
            {
                _pending.TryRemove(token, out _);
                reason = "Confirmation token has expired.";
                return false;
            }

            if (!string.Equals(item.UserId, userId, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Confirmation token does not belong to the authenticated user.";
                return false;
            }

            item.Consumed = true;
            _pending.TryRemove(token, out _);
            confirmation = item;
            return true;
        }
    }

    private void PruneExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kv in _pending)
        {
            if (kv.Value.Consumed || now > kv.Value.ExpiresAtUtc)
                _pending.TryRemove(kv.Key, out _);
        }
    }
}
