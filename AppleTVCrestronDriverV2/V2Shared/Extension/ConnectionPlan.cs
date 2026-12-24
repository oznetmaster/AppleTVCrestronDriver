// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace AppleTV.CrestronDriver.Extension;

// A single task advances this plan. A link event only completes the current attempt's signal.
internal enum LinkPhase
	{
	Open,
	Status,
	Applications,
	Observe,
	Release,
	Backoff,
	Stopped
	}

internal enum LinkResult
	{
	Completed,
	Failed,
	Closed,
	Stop
	}

internal sealed class ConnectionPlan
	{
	private readonly int _count;
	private bool _established;
	private long? _lostAt;
	private readonly Func<long> _elapsed;
	private bool _stopping;

	internal ConnectionPlan (int count, Func<long> elapsed = null)
		{
		var clock = Stopwatch.StartNew ();
		_elapsed = elapsed ?? (() => clock.ElapsedMilliseconds);
		_count = count > 0 ? count : throw new ArgumentOutOfRangeException (nameof (count));
		}

	internal LinkPhase Phase { get; private set; } = LinkPhase.Open;
	internal int Candidate { get; private set; }
	internal int DelaySeconds { get; private set; }

	// Only a failed retry after a working session uses discovery first.
	// Preserve the fast path for a brief TCP interruption and the normal cold start.
	internal bool DiscoverFirst => DelaySeconds > 0 && InRecovery;
	private bool InRecovery => _lostAt.HasValue && _elapsed () - _lostAt.Value < 120000;

	internal void Advance (LinkResult result)
		{
		if (Phase == LinkPhase.Stopped)
			{
			return;
			}

		_stopping |= result == LinkResult.Stop;
		Phase = (Phase, result) switch
			{
				(LinkPhase.Release, _) => AfterRelease (),
				(_, LinkResult.Stop or LinkResult.Failed or LinkResult.Closed) => LinkPhase.Release,
				(LinkPhase.Open, _) => LinkPhase.Status,
				(LinkPhase.Status, _) => LinkPhase.Applications,
				(LinkPhase.Applications, _) => Established (),
				(LinkPhase.Backoff, _) => LinkPhase.Open,
				_ => throw new InvalidOperationException ("Unexpected connection transition.")
			};
		}

	private LinkPhase Established ()
		{
		_established = true;
		_lostAt = null;
		DelaySeconds = 0;
		return LinkPhase.Observe;
		}

	private LinkPhase AfterRelease ()
		{
		if (_stopping)
			{
			return LinkPhase.Stopped;
			}

		if (_established)
			{
			_established = false;
			_lostAt = _elapsed ();
			Candidate = 0;
			return LinkPhase.Open;
			}

		if (++Candidate < _count)
			{
			return LinkPhase.Open;
			}

		Candidate = 0;
		DelaySeconds = InRecovery
			? Math.Min (5, DelaySeconds + 2)
			: Math.Min (30, DelaySeconds + 5);
		return LinkPhase.Backoff;
		}
	}

internal enum ProbeResult
	{
	Reply,
	Busy,
	Missed,
	Closed
	}

internal enum CompanionHealth
	{
	Healthy,
	Suspect,
	Lost
	}

internal static class CompanionProbe
	{
	internal static CompanionHealth Next (CompanionHealth state, ProbeResult result) =>
		(state, result) switch
			{
				(CompanionHealth.Lost, _) or (_, ProbeResult.Closed) => CompanionHealth.Lost,
				(_, ProbeResult.Busy) => state,
				(_, ProbeResult.Reply) => CompanionHealth.Healthy,
				(CompanionHealth.Healthy, ProbeResult.Missed) => CompanionHealth.Suspect,
				_ => CompanionHealth.Lost
			};
	}

// Only the worker disposes the transport. Stop and disconnect wake an idle worker without a timer.
internal sealed class LinkAttempt : IDisposable
	{
	private readonly TaskCompletionSource<bool> _closed = new (TaskCreationOptions.RunContinuationsAsynchronously);
	private readonly CancellationTokenSource _stop;
	private readonly CancellationTokenRegistration _registration;

	internal LinkAttempt (CancellationToken owner)
		{
		_stop = CancellationTokenSource.CreateLinkedTokenSource (owner);
		_registration = _stop.Token.Register (Close);
		}

	internal CancellationToken Token => _stop.Token;
	internal Task Closed => _closed.Task;
	internal void Close () => _closed.TrySetResult (true);

	internal async Task<LinkResult> AwaitCommandAsync (Task command)
		{
		if (await Task.WhenAny (command, Closed).ConfigureAwait (false) == command)
			{
			await command.ConfigureAwait (false);
			return Closed.IsCompleted ? LinkResult.Closed : LinkResult.Completed;
			}

		_ = command.ContinueWith (fault => _ = fault.Exception, CancellationToken.None,
			TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
		return LinkResult.Closed;
		}

	public void Dispose ()
		{
		_registration.Dispose ();
		try
			{
			_stop.Cancel ();
			}
		finally
			{
			_stop.Dispose ();
			}
		}
	}

// Cancellation can call back into the transport. Do not dispose the source during a callback.
internal sealed class ConnectionOwner : CancellationTokenSource
	{
	private readonly TaskCompletionSource<bool> _cancelled = new (TaskCreationOptions.RunContinuationsAsynchronously);
	internal Task Cancelled => _cancelled.Task;

	internal void Stop ()
		{
		try
			{
			Cancel ();
			}
		finally
			{
			_cancelled.TrySetResult (true);
			}
		}
	}

internal enum MediaPhase
	{
	Discovery,
	Verification,
	Channel,
	Subscription,
	Streaming,
	Retry
	}

internal sealed class MediaPlan
	{
	private int _delay = 5;
	internal MediaPhase Phase { get; private set; } = MediaPhase.Discovery;

	internal void Begin () => Phase = MediaPhase.Discovery;

	internal void Advance ()
		{
		Phase = Phase switch
			{
				MediaPhase.Discovery => MediaPhase.Verification,
				MediaPhase.Verification => MediaPhase.Channel,
				MediaPhase.Channel => MediaPhase.Subscription,
				MediaPhase.Subscription => MediaPhase.Streaming,
				_ => throw new InvalidOperationException ("Unexpected metadata transition.")
			};

		if (Phase == MediaPhase.Streaming)
			{
			_delay = 5;
			}
		}

	internal TimeSpan Retry ()
		{
		Phase = MediaPhase.Retry;
		var wait = TimeSpan.FromSeconds (_delay);
		_delay = Math.Min (90, _delay * 2);
		return wait;
		}
	}
