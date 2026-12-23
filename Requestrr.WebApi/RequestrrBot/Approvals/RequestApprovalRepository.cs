using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Requestrr.WebApi.RequestrrBot;

namespace Requestrr.WebApi.RequestrrBot.Approvals
{
    public class RequestApprovalRepository
    {
        private const string ApprovalFileName = "approval_requests.json";
        private static readonly object _lock = new object();
        private Dictionary<int, RequestApprovalRecord> _records = new Dictionary<int, RequestApprovalRecord>();

        public RequestApprovalRepository()
        {
            LoadFromFile();
        }

        public RequestApprovalRecord GetSnapshot(int requestId)
        {
            lock (_lock)
            {
                if (_records.TryGetValue(requestId, out var record))
                {
                    return record.Clone();
                }
            }

            return null;
        }

        public List<RequestApprovalRecord> GetAllSnapshots()
        {
            lock (_lock)
            {
                return _records.Values.Select(x => x.Clone()).ToList();
            }
        }

        public void AddMessage(int requestId, string requesterUsername, ulong requesterUserId, ulong channelId, ulong messageId, bool isAdmin, bool isDirectMessage)
        {
            lock (_lock)
            {
                if (!_records.TryGetValue(requestId, out var record))
                {
                    record = new RequestApprovalRecord
                    {
                        RequestId = requestId,
                        CreatedAt = DateTime.UtcNow,
                        RequesterUsername = requesterUsername ?? string.Empty,
                        RequesterUserId = requesterUserId
                    };
                }
                else if (!string.IsNullOrWhiteSpace(requesterUsername))
                {
                    record.RequesterUsername = requesterUsername;
                }
                else if (record.RequesterUserId == 0 && requesterUserId != 0)
                {
                    record.RequesterUserId = requesterUserId;
                }

                if (!record.Messages.Any(x => x.ChannelId == channelId && x.MessageId == messageId))
                {
                    record.Messages.Add(new RequestApprovalMessageReference
                    {
                        ChannelId = channelId,
                        MessageId = messageId,
                        IsAdmin = isAdmin,
                        IsDirectMessage = isDirectMessage
                    });
                }

                _records[requestId] = record;
                SaveToFile();
            }
        }

        /// <summary>
        /// Removes records created more than the given time ago
        /// </summary>
        public void RemoveOlderThan(TimeSpan age)
        {
            lock (_lock)
            {
                var cutoff = DateTime.UtcNow - age;
                var expired = _records.Values.Where(x => x.CreatedAt < cutoff).Select(x => x.RequestId).ToList();
                if (expired.Count == 0)
                {
                    return;
                }

                foreach (var requestId in expired)
                {
                    _records.Remove(requestId);
                }

                SaveToFile();
            }
        }

        public void Remove(int requestId)
        {
            lock (_lock)
            {
                if (_records.Remove(requestId))
                {
                    SaveToFile();
                }
            }
        }

        /// <summary>
        /// Keeps a decided request with only the messages that still need to be updated
        /// </summary>
        public void KeepMessages(int requestId, bool approved, List<RequestApprovalMessageReference> messages)
        {
            lock (_lock)
            {
                if (_records.TryGetValue(requestId, out var record))
                {
                    record.Approved = approved;
                    record.DecidedAt ??= DateTime.UtcNow;
                    record.Messages = messages;
                    SaveToFile();
                }
            }
        }

        private string GetFilePath()
        {
            return Path.Combine(SettingsFile.SettingsFolder, ApprovalFileName);
        }

        private void LoadFromFile()
        {
            lock (_lock)
            {
                try
                {
                    var path = GetFilePath();
                    if (File.Exists(path))
                    {
                        var json = File.ReadAllText(path);
                        var records = JsonConvert.DeserializeObject<List<RequestApprovalRecord>>(json) ?? new List<RequestApprovalRecord>();

                        // Records saved before CreatedAt existed start their age from now, saved so a restart doesn't reset it
                        var undated = records.Where(x => x.CreatedAt == default).ToList();
                        foreach (var record in undated)
                        {
                            record.CreatedAt = DateTime.UtcNow;
                        }

                        _records = records.ToDictionary(x => x.RequestId, x => x);

                        if (undated.Any())
                        {
                            SaveToFile();
                        }
                    }
                    else
                    {
                        _records = new Dictionary<int, RequestApprovalRecord>();
                        SaveToFile();
                    }
                }
                catch
                {
                    _records = new Dictionary<int, RequestApprovalRecord>();
                }
            }
        }

        private void SaveToFile()
        {
            try
            {
                Directory.CreateDirectory(SettingsFile.SettingsFolder);
                var path = GetFilePath();
                File.WriteAllText(path, JsonConvert.SerializeObject(_records.Values.ToList()));
            }
            catch
            {
                // Ignore
            }
        }
    }

    public class RequestApprovalRecord
    {
        public int RequestId { get; set; }
        public string RequesterUsername { get; set; } = string.Empty;
        public ulong RequesterUserId { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Only set when the request was decided but some messages could not be updated yet
        /// </summary>
        public DateTime? DecidedAt { get; set; }
        public bool Approved { get; set; }
        public List<RequestApprovalMessageReference> Messages { get; set; } = new List<RequestApprovalMessageReference>();

        public RequestApprovalRecord Clone()
        {
            return new RequestApprovalRecord
                {
                    RequestId = RequestId,
                    RequesterUsername = RequesterUsername,
                    RequesterUserId = RequesterUserId,
                    CreatedAt = CreatedAt,
                    DecidedAt = DecidedAt,
                    Approved = Approved,
                Messages = Messages.Select(x => new RequestApprovalMessageReference
                {
                    ChannelId = x.ChannelId,
                    MessageId = x.MessageId,
                    IsAdmin = x.IsAdmin,
                    IsDirectMessage = x.IsDirectMessage
                }).ToList()
            };
        }
    }

    public class RequestApprovalMessageReference
    {
        public ulong ChannelId { get; set; }
        public ulong MessageId { get; set; }
        public bool IsAdmin { get; set; }
        public bool IsDirectMessage { get; set; }
    }
}
