// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Protocol;

namespace AppleTV.CrestronDriver.Extension;

internal sealed partial class AppleTvNativeLink
	{
	private readonly SelectionWake _selection = new ();

	internal Task<bool> WakeIfSelectedAsleepAsync ()
		{
		AppleTvCompanionSession session = Volatile.Read (ref _session);
		return _selection.TrySendAsync (_commands,
			() => !_disposed && session != null && ReferenceEquals (session, Volatile.Read (ref _session))
				&& session.IsConnected ? session.Api.CurrentSystemStatus : SystemStatus.Unknown,
			() => session.SendWakeAsync ());
		}
	}

// Home can advance from WarmingUp to On without delivering devicePower:on.
// A real video selection is a second opportunity, never a claim that power changed.
internal sealed class SelectionWake
	{
	private readonly Func<long> _now;
	private long? _lastWake;
	private int _generation;

	internal SelectionWake (Func<long> clock = null)
		{
		Stopwatch timer = Stopwatch.StartNew ();
		_now = clock ?? (() => timer.ElapsedMilliseconds);
		}

	internal void CancelPending () => Interlocked.Increment (ref _generation);

	// Access the last successful send only while holding the link's command lock.
	internal void RecordWake () => _lastWake = _now ();

	internal async Task<bool> TrySendAsync (SemaphoreSlim commands, Func<SystemStatus> status, Func<Task> send)
		{
		int generation = Volatile.Read (ref _generation);
		if (status () != SystemStatus.Asleep || !await commands.WaitAsync (1000).ConfigureAwait (false))
			{
			return false;
			}

		try
			{
			if (generation != Volatile.Read (ref _generation) || status () != SystemStatus.Asleep
				|| (_lastWake.HasValue && _now () - _lastWake.Value < 6000))
				{
				return false;
				}

			await send ().ConfigureAwait (false);
			RecordWake ();
			return true;
			}
		finally
			{
			commands.Release ();
			}
		}
	}
#endif