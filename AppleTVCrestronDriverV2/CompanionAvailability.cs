// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System;
using System.Threading;
using System.Threading.Tasks;

using HomeMediaAvailability;

namespace AppleTV.CrestronDriver.Extension;

// All state changes share the owner's lock. Only a fresh control session can
// establish readiness. The watcher is scoped to one specific loss and pairing.
internal sealed class CompanionAvailability : IDisposable
	{
	private readonly object _gate;
	private readonly MediaAvailability _signal;
	private readonly Func<string, CancellationToken, Task<bool>> _observe;
	private readonly Action<bool> _publish;
	private readonly Action<bool> _control;

	private sealed class Watch : CancellationTokenSource
		{
		internal Task Stopping
			{
			get;
			set;
			} = Task.CompletedTask;
		}

	private Watch _loss;
	private bool _disposed;

	internal bool Enabled
		{
		get;
		private set;
		}

	internal bool Connected
		{
		get;
		private set;
		}

	internal static readonly TimeSpan _lifetime = TimeSpan.FromSeconds (25);

	internal CompanionAvailability (object gate, Action<bool> publish, Action<bool> control,
		 Func<string, CancellationToken, Task<bool>> observe)
		{
		_gate = gate;
		_publish = publish;
		_control = control;
		_observe = observe;
		_signal = new MediaAvailability (gate, value =>
		{
			if (_disposed)
				{
				return;
				}

			StopWatch ();
			publish (value);
		});
		}

	internal void Enable (bool enabled)
		{
		lock (_gate)
			{
			if (_disposed || Enabled == enabled)
				{
				return;
				}

			Enabled = enabled;
			if (!enabled && _loss != null)
				{
				_signal.SetNow (false);
				}

			_signal.Enable (enabled);
			}
		}

	internal void Report ()
		{
		lock (_gate)
			{
			if (_disposed)
				{
				return;
				}

			Connected = true;
			_signal.SetNow (true);
			_control (true);
			}
		}

	internal void Unavailable (string pairingId, bool reset = false)
		{
		lock (_gate)
			{
			if (_disposed)
				{
				return;
				}

			bool wasConnected = Connected;
			Connected = false;
			_control (false);
			if (reset || !Enabled || string.IsNullOrWhiteSpace (pairingId))
				{
				_signal.SetNow (false);
				return;
				}

			if (!wasConnected || _loss != null)
				{
				return;
				}

			var scope = new Watch ();
			_loss = scope;
			var token = scope.Token;
			_ = _signal.LostAsync ();
			_ = Task.Run (() => WatchAsync (pairingId, scope, token));
			}
		}

	private async Task WatchAsync (string pairingId, Watch scope, CancellationToken token)
		{
		try
			{
			while (!token.IsCancellationRequested)
				{
				bool matched = false;
				try
					{
					matched = await _observe (pairingId, token).ConfigureAwait (false);
					}
				catch (Exception) when (!token.IsCancellationRequested)
					{ /* No evidence on discovery failure. */
					}

				lock (_gate)
					{
					if (_disposed || _loss != scope || token.IsCancellationRequested)
						{
						return;
						}

					if (matched)
						{
						_signal.ConfirmPresence (_lifetime);
						}
					}

				await Task.Delay (TimeSpan.FromSeconds (5), token).ConfigureAwait (false);
				}
			}
		catch (Exception) when (token.IsCancellationRequested)
			{
			}
		finally
			{
			Task stopping;
			lock (_gate)
				{
				if (_loss == scope)
					{
					_loss = null;
					}

				stopping = scope.Stopping;
				}

			try
				{
				await stopping.ConfigureAwait (false);
				}
			catch (AggregateException)
				{
				// A failed discovery cancellation cannot reinstate readiness.
				}
			finally
				{
				scope.Dispose ();
				}
			}
		}

	private void StopWatch ()
		{
		var current = _loss;
		_loss = null;
		if (current != null)
			{
			current.Stopping = Task.Run (current.Cancel);
			}
		}

	public void Dispose ()
		{
		lock (_gate)
			{
			_disposed = true;
			Connected = false;
			_signal.Cancel ();
			StopWatch ();
			}
		}
	}