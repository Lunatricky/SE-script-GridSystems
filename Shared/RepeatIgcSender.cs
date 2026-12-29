using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        sealed class RepeatIgcSender
        {
            struct TxEntry
            {
                public string Key;
                public string Tag;
                public long TargetId;
                public string Payload;
                public int Remaining;
            }

            readonly List<TxEntry> _queue = new List<TxEntry>(16);
            int _seq;

            public int DefaultTicks = 12;

            public bool HasActive
            {
                get { return _queue.Count > 0; }
            }

            public int NextSeq()
            {
                _seq++;
                if (_seq > 1000000) _seq = 1;
                return _seq;
            }

            public void EnqueueBroadcast(string key, string tag, string payload, int ticks)
            {
                Enqueue(key, tag, 0, payload, ticks);
            }

            public void EnqueueUnicast(string key, long targetId, string tag, string payload, int ticks)
            {
                if (targetId == 0) return;
                Enqueue(key, tag, targetId, payload, ticks);
            }

            void Enqueue(string key, string tag, long targetId, string payload, int ticks)
            {
                var n = ticks > 0 ? ticks : DefaultTicks;
                for (var i = 0; i < _queue.Count; i++)
                {
                    if (_queue[i].Key == key && _queue[i].TargetId == targetId)
                    {
                        var upd = _queue[i];
                        upd.Tag = tag;
                        upd.Payload = payload;
                        upd.Remaining = n;
                        _queue[i] = upd;
                        return;
                    }
                }
                TxEntry item;
                item.Key = key;
                item.Tag = tag;
                item.TargetId = targetId;
                item.Payload = payload;
                item.Remaining = n;
                _queue.Add(item);
            }

            public void Clear()
            {
                _queue.Clear();
            }

            public void Tick(IMyIntergridCommunicationSystem igc)
            {
                for (var i = _queue.Count - 1; i >= 0; i--)
                {
                    var item = _queue[i];
                    if (item.TargetId == 0)
                        igc.SendBroadcastMessage(item.Tag, item.Payload);
                    else
                        igc.SendUnicastMessage(item.TargetId, item.Tag, item.Payload);

                    item.Remaining--;
                    if (item.Remaining <= 0)
                        _queue.RemoveAt(i);
                    else
                        _queue[i] = item;
                }
            }
        }

        sealed class IgcDedup
        {
            struct SeenEntry
            {
                public long Sender;
                public string Kind;
                public int Seq;
            }

            readonly SeenEntry[] _ring;
            int _head;

            public IgcDedup(int capacity)
            {
                _ring = new SeenEntry[capacity > 4 ? capacity : 32];
            }

            public bool IsDuplicate(long sender, string kind, int seq)
            {
                for (var i = 0; i < _ring.Length; i++)
                {
                    if (_ring[i].Sender == sender && _ring[i].Seq == seq && _ring[i].Kind == kind)
                        return true;
                }
                _ring[_head].Sender = sender;
                _ring[_head].Kind = kind;
                _ring[_head].Seq = seq;
                _head = (_head + 1) % _ring.Length;
                return false;
            }
        }
    }
}
