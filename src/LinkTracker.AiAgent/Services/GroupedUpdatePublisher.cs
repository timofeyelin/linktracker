using Confluent.Kafka;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;

namespace LinkTracker.AiAgent.Services;

public sealed class GroupedUpdatePublisher(
    IOptions<AiAgentOptions> options,
    IProcessedUpdateProducer producer,
    ILogger<GroupedUpdatePublisher> logger
) : IProcessedUpdatePublisher
{
    private readonly Dictionary<long, ChatUpdateGroup> _groups = [];
    private readonly Dictionary<SourceOffsetKey, PendingSourceOffset> _pendingSourceOffsets = [];
    private readonly object _sync = new();
    private readonly TimeSpan _window = TimeSpan.FromMilliseconds(options.Value.Grouping.WindowMs);

    public Task<IReadOnlyCollection<TopicPartitionOffset>> PublishAsync(
        ProcessedLinkUpdateEvent update,
        Headers? originalHeaders,
        TopicPartitionOffset sourceOffset,
        string sourceKey,
        string sourcePayload,
        CancellationToken cancellationToken
    )
    {
        var chatIds = update.TgChatIds.Distinct().ToArray();
        if (chatIds.Length == 0)
        {
            return Task.FromResult<IReadOnlyCollection<TopicPartitionOffset>>([sourceOffset]);
        }

        var now = DateTimeOffset.UtcNow;

        lock (_sync)
        {
            foreach (var chatId in chatIds)
            {
                if (!_groups.TryGetValue(chatId, out var group))
                {
                    group = new ChatUpdateGroup(chatId, now);
                    _groups.Add(chatId, group);
                }

                group.Items.Add(new ChatUpdateItem(CloneForChat(update, chatId), update.TgChatIds.ToArray(), CopyHeaders(originalHeaders), sourceOffset));
            }

            AddPendingReferences(sourceOffset, sourceKey, sourcePayload, originalHeaders, chatIds.Length);
        }

        return Task.FromResult<IReadOnlyCollection<TopicPartitionOffset>>([]);
    }

    public async Task<IReadOnlyCollection<TopicPartitionOffset>> FlushDueAsync(CancellationToken cancellationToken)
    {
        var group = GetDueGroup(DateTimeOffset.UtcNow);
        return group == null ? [] : await PublishGroupAsync(group, cancellationToken);
    }

    public async Task<IReadOnlyCollection<TopicPartitionOffset>> FlushAsync(CancellationToken cancellationToken)
    {
        var completedSourceOffsets = new List<TopicPartitionOffset>();

        while (GetAnyGroup() is { } group)
        {
            completedSourceOffsets.AddRange(await PublishGroupAsync(group, cancellationToken));
        }

        return completedSourceOffsets;
    }

    public IReadOnlyCollection<BufferedRawUpdate> DiscardDue()
    {
        var group = GetDueGroup(DateTimeOffset.UtcNow);
        if (group == null)
        {
            return [];
        }

        lock (_sync)
        {
            if (!_groups.TryGetValue(group.TgChatId, out var currentGroup) || !ReferenceEquals(currentGroup, group))
            {
                return [];
            }

            return DiscardSourceUpdates(group.Items.Select(item => item.SourceOffset));
        }
    }

    private ChatUpdateGroup? GetDueGroup(DateTimeOffset now)
    {
        lock (_sync)
        {
            return _groups.Values.Where(group => now - group.OpenedAt >= _window).OrderBy(group => group.OpenedAt).FirstOrDefault();
        }
    }

    private ChatUpdateGroup? GetAnyGroup()
    {
        lock (_sync)
        {
            return _groups.Values.OrderBy(group => group.OpenedAt).FirstOrDefault();
        }
    }

    private async Task<IReadOnlyCollection<TopicPartitionOffset>> PublishGroupAsync(ChatUpdateGroup group, CancellationToken cancellationToken)
    {
        if (group.Items.Count == 0)
        {
            return [];
        }

        var groups = GetMatchingGroups(group);
        var update = BuildUpdate(groups);
        var headers = groups[0].Items[0].OriginalHeaders;

        await producer.SendAsync(update, headers, cancellationToken);

        lock (_sync)
        {
            foreach (var completedGroup in groups)
            {
                RemoveGroup(completedGroup);
            }

            var completedRawUpdates = MarkGroupsCompleted(groups);
            logger.LogInformation(
                "Группа обработанных обновлений для tgChatIds {TgChatIds} опубликована. Количество обновлений: {ItemCount}, приоритет: {Priority}.",
                update.TgChatIds,
                groups[0].Items.Count,
                update.Priority
            );

            return completedRawUpdates.Select(rawUpdate => rawUpdate.SourceOffset).ToArray();
        }
    }

    private ChatUpdateGroup[] GetMatchingGroups(ChatUpdateGroup group)
    {
        lock (_sync)
        {
            return _groups.Values.Where(candidate => HaveSameSourceOffsets(candidate, group)).OrderBy(candidate => GetChatOrder(group, candidate.TgChatId)).ToArray();
        }
    }

    private static bool HaveSameSourceOffsets(ChatUpdateGroup left, ChatUpdateGroup right)
    {
        return left.Items.Select(item => item.SourceOffset).SequenceEqual(right.Items.Select(item => item.SourceOffset));
    }

    private static int GetChatOrder(ChatUpdateGroup group, long chatId)
    {
        var index = Array.IndexOf(group.Items[0].OriginalChatIds, chatId);
        return index >= 0 ? index : int.MaxValue;
    }

    private static ProcessedLinkUpdateEvent BuildUpdate(IReadOnlyList<ChatUpdateGroup> groups)
    {
        var firstGroup = groups[0];
        var chatIds = GetOutputChatIds(groups);

        if (firstGroup.Items.Count == 1)
        {
            return WithChatIds(firstGroup.Items[0].Update, chatIds);
        }

        var first = firstGroup.Items[0].Update;

        return new ProcessedLinkUpdateEvent
        {
            Id = first.Id,
            Url = first.Url,
            TgChatIds = chatIds,
            EventId = CreateGroupEventId(groups),
            Priority = UpdatePriorities.Max(firstGroup.Items.Select(item => item.Update.Priority)),
            Description = string.Join(Environment.NewLine, firstGroup.Items.Select(FormatDescriptionItem)),
        };
    }

    private static long[] GetOutputChatIds(IEnumerable<ChatUpdateGroup> groups)
    {
        return groups.Select(group => group.TgChatId).ToArray();
    }

    private static string FormatDescriptionItem(ChatUpdateItem item, int index)
    {
        return $"{index + 1}. {item.Update.Url}: {item.Update.Description}";
    }

    private void AddPendingReferences(TopicPartitionOffset sourceOffset, string key, string payload, Headers? headers, int referenceCount)
    {
        var offsetKey = SourceOffsetKey.From(sourceOffset);
        if (_pendingSourceOffsets.TryGetValue(offsetKey, out var pending))
        {
            pending.ReferenceCount += referenceCount;
            return;
        }

        _pendingSourceOffsets.Add(offsetKey, new PendingSourceOffset(new BufferedRawUpdate(key, payload, CopyHeaders(headers), sourceOffset), referenceCount));
    }

    private IReadOnlyCollection<BufferedRawUpdate> MarkGroupsCompleted(IEnumerable<ChatUpdateGroup> groups)
    {
        var completedUpdates = new List<BufferedRawUpdate>();

        foreach (var item in groups.SelectMany(group => group.Items))
        {
            var key = SourceOffsetKey.From(item.SourceOffset);
            if (!_pendingSourceOffsets.TryGetValue(key, out var pending))
            {
                continue;
            }

            pending.ReferenceCount--;
            if (pending.ReferenceCount > 0)
            {
                continue;
            }

            completedUpdates.Add(pending.Update);
            _pendingSourceOffsets.Remove(key);
        }

        return completedUpdates;
    }

    private IReadOnlyCollection<BufferedRawUpdate> DiscardSourceUpdates(IEnumerable<TopicPartitionOffset> sourceOffsets)
    {
        var failedSourceKeys = sourceOffsets.Select(SourceOffsetKey.From).ToHashSet();
        var discardedUpdates = new List<BufferedRawUpdate>(failedSourceKeys.Count);

        foreach (var sourceKey in failedSourceKeys)
        {
            if (_pendingSourceOffsets.Remove(sourceKey, out var pending))
            {
                discardedUpdates.Add(pending.Update);
            }
        }

        foreach (var group in _groups.Values.ToArray())
        {
            group.Items.RemoveAll(item => failedSourceKeys.Contains(SourceOffsetKey.From(item.SourceOffset)));
            if (group.Items.Count == 0)
            {
                _groups.Remove(group.TgChatId);
            }
        }

        return discardedUpdates;
    }

    private void RemoveGroup(ChatUpdateGroup group)
    {
        if (_groups.TryGetValue(group.TgChatId, out var currentGroup) && ReferenceEquals(currentGroup, group))
        {
            _groups.Remove(group.TgChatId);
        }
    }

    private static ProcessedLinkUpdateEvent WithChatIds(ProcessedLinkUpdateEvent update, IList<long> chatIds)
    {
        return new ProcessedLinkUpdateEvent
        {
            Id = update.Id,
            Url = update.Url,
            Description = update.Description,
            TgChatIds = chatIds,
            Priority = update.Priority,
            EventId = update.EventId,
        };
    }

    private static Guid CreateGroupEventId(IReadOnlyCollection<ChatUpdateGroup> groups)
    {
        var chatIds = string.Join(",", groups.Select(group => group.TgChatId));
        var source = string.Join("|", groups.First().Items.Select(GetStableItemId));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{chatIds}|{source}"));
        return new Guid(bytes[..16]);
    }

    private static string GetStableItemId(ChatUpdateItem item)
    {
        return item.Update.EventId?.ToString("N") ?? $"{item.SourceOffset.Topic}:{item.SourceOffset.Partition.Value}:{item.SourceOffset.Offset.Value}";
    }

    private static ProcessedLinkUpdateEvent CloneForChat(ProcessedLinkUpdateEvent update, long chatId)
    {
        return new ProcessedLinkUpdateEvent
        {
            Id = update.Id,
            Url = update.Url,
            Description = update.Description,
            TgChatIds = [chatId],
            Priority = update.Priority,
            EventId = update.EventId,
        };
    }

    private static Headers? CopyHeaders(Headers? originalHeaders)
    {
        if (originalHeaders == null)
        {
            return null;
        }

        var headers = new Headers();
        foreach (var header in originalHeaders)
        {
            headers.Add(header.Key, header.GetValueBytes());
        }

        return headers;
    }

    private sealed class ChatUpdateGroup(long tgChatId, DateTimeOffset openedAt)
    {
        public long TgChatId { get; } = tgChatId;
        public DateTimeOffset OpenedAt { get; } = openedAt;
        public List<ChatUpdateItem> Items { get; } = [];
    }

    private sealed record ChatUpdateItem(ProcessedLinkUpdateEvent Update, long[] OriginalChatIds, Headers? OriginalHeaders, TopicPartitionOffset SourceOffset);

    private readonly record struct SourceOffsetKey(string Topic, int Partition, long Offset)
    {
        public static SourceOffsetKey From(TopicPartitionOffset offset)
        {
            return new SourceOffsetKey(offset.Topic, offset.Partition.Value, offset.Offset.Value);
        }
    }

    private sealed class PendingSourceOffset(BufferedRawUpdate update, int referenceCount)
    {
        public BufferedRawUpdate Update { get; } = update;
        public int ReferenceCount { get; set; } = referenceCount;
    }
}
