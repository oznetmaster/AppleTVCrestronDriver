// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace AppleTV.CrestronDriver.Extension;

// Keep protocol completion separate from playback evidence. Never store raw lines,
// app IDs, text, player metadata, account details or exception messages.
internal sealed class AppleCommandHistory
{
    private readonly Queue<Entry> _recent = new ();
    private readonly Action _changed;
    private int _serial;
    private Entry _last;
    internal AppleCommandHistory (Action changed) => _changed = changed;
    internal sealed class Entry
    {
        internal readonly DateTime At = DateTime.UtcNow;
        internal readonly Stopwatch Clock = Stopwatch.StartNew ();
        internal int Number;
        internal string Name, Before, Result = "queued", Report = "", Dispatch = "";
        internal DateTime Sent;
        internal object Link;
        internal long LastSample;
        internal bool Complete;
        public override string ToString () =>
            FormattableString.Invariant ($"{At:HH:mm:ss.fff}Z #{Number} {Name} {Before} {Dispatch}{Result}{Report}");
    }

    private static string State (string value) => value is "Playing" or "Paused" or "Idle" or "Stopped" or "Offline" ? value : "?";
    private static string Describe (string line)
    {
        var p = line.Split (new [] { ':' }, 3);
        if (p.Length < 2 || p[0] != "CMD") return null;
        string key = p.Length == 3 ? p[2] : "";
        return p[1] switch
        {
            "MEDIA" or "HID" or "HIDDOWN" or "HIDUP" or "ARROW" or "POWER" =>
                p[1] + "." + (key is "Play" or "Pause" or "PlayPause" or "Stop" or "Up" or "Down" or "Left" or "Right" or
                    "Home" or "Menu" or "Select" or "NextTrack" or "PreviousTrack" or "RewindBegin" or "FastForwardBegin" or
                    "VolumeUp" or "VolumeDown" or "On" or "Off" or "Wake" or "Sleep" ? key : "Other"),
            "SCAN" or "GESTURE" or "MUTE" or "SKIP" or "LAUNCH" => p[1],
            _ => null
        };
    }

    internal Entry Receive (string line, string before)
    {
        var name = Describe (line);
        if (name == null) return null;
        var e = new Entry { Name = name, Before = State (before) };
        lock (_recent)
        {
            e.Number = ++_serial;
            if (_recent.Count >= 40) _recent.Dequeue ();
            _recent.Enqueue (e);
        }
        _changed ();
        return e;
    }

    internal void Sending (Entry e, object link)
    {
        if (e == null) return;
        lock (_recent)
        {
            if (e.Complete) return;
            e.Sent = DateTime.UtcNow;
            e.Link = link;
            e.Dispatch = $"q{e.Clock.ElapsedMilliseconds}ms ";
            e.Result = "sending";
            _last = e;
        }
        _changed ();
    }

    internal void Finish (Entry e, string outcome)
    {
        if (e == null) return;
        lock (_recent)
        {
            if (e.Complete) return;
            e.Complete = true;
            e.Result = outcome + " +" + e.Clock.ElapsedMilliseconds + "ms";
            if (e == _last && outcome != "returned") _last = null;
        }
        _changed ();
    }

    // Only new active-player messages count. A later command supersedes the
    // observation window. A subsequent state is not a command acknowledgement.
    internal void Observe (object link, long sequence, DateTime utc, string state)
    {
        lock (_recent)
        {
            var e = _last;
            if (e == null || !ReferenceEquals (link,e.Link) || sequence <= e.LastSample ||
                utc < e.Sent || utc > e.Sent.AddSeconds (30) || State (state) == "?") return;
            e.LastSample = sequence;
            e.Report = $" seen={State (state)}@{(long)(utc-e.Sent).TotalMilliseconds}ms";
        }
        _changed ();
    }

    public override string ToString ()
    {
        lock (_recent) return string.Join ("\n", _recent.Select (e => e.ToString ()));
    }
}

public sealed partial class AppleTvExtensionDriver
{
#if NATIVE_VIDEO_SIMULATION || NATIVE_VIDEO_PAIR_VERIFY
    private string CommandState => "Offline";
#else
    private string CommandState => NowState;
#endif
    private AppleCommandHistory _history;
    private AppleCommandHistory History => LazyInitializer.EnsureInitialized (ref _history, () => new AppleCommandHistory (ScheduleHistory));
    private int _pendingHistory;
    [EntityProperty (Id = "appleTvCommandHistory")]
    public string CommandHistory
    {
        get;
        private set => SetAndNotify ("appleTvCommandHistory", value, ref field);
    } = "";

    private void ScheduleHistory ()
    {
        if (_disposed || Interlocked.Exchange (ref _pendingHistory, 1) != 0) return;
        _ = PublishHistoryAsync ();
    }

    private async Task PublishHistoryAsync ()
    {
        await Task.Delay (180).ConfigureAwait (false);
        lock (_stateLock)
        {
            Interlocked.Exchange (ref _pendingHistory, 0);
            if (!_disposed) CommandHistory = History.ToString ();
        }
    }
}
