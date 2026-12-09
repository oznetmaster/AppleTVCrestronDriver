// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE file in the project root for full license information.

using System;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Protocol;

namespace AppleTV.CrestronDriver;

internal static class AppleTvConnectionHealth
	{
	private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds (10);
	private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds (5);

	internal static async Task MonitorAsync (Func<bool> isCurrent, Func<Task> request, Action disconnected,
		CancellationToken cancellationToken, Func<TimeSpan, CancellationToken, Task> delay = null)
		{
		delay ??= Task.Delay;
		int failures = 0;
		try
			{
			while (!cancellationToken.IsCancellationRequested && isCurrent ())
				{
				await delay (CheckInterval, cancellationToken).ConfigureAwait (false);
				if (!isCurrent ())
					return;

				bool replied = await ReceivesReplyAsync (request, delay, cancellationToken).ConfigureAwait (false);
				failures = replied ? 0 : failures + 1;
				if (failures < 2)
					continue;

				if (!cancellationToken.IsCancellationRequested && isCurrent ())
					disconnected ();
				return;
				}
			}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
		}

	private static async Task<bool> ReceivesReplyAsync (Func<Task> request,
		Func<TimeSpan, CancellationToken, Task> delay, CancellationToken cancellationToken)
		{
		try
			{
			cancellationToken.ThrowIfCancellationRequested ();
			Task pending = request ();
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource (cancellationToken);
			if (await Task.WhenAny (pending, delay (ProbeTimeout, timeout.Token)).ConfigureAwait (false) != pending)
				{
				_ = pending.ContinueWith (faulted => _ = faulted.Exception, CancellationToken.None,
					TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
				cancellationToken.ThrowIfCancellationRequested ();
				return false;
				}

			timeout.Cancel ();
			await pending.ConfigureAwait (false);
			return true;
			}
		// A decoded Companion error response still proves that the peer answered.
		catch (ProtocolException exception) when (exception.InnerException is ProtocolException response
			&& response.Message.StartsWith ("Command failed: ", StringComparison.Ordinal))
			{
			return true;
			}
		catch (Exception) when (!cancellationToken.IsCancellationRequested)
			{
			return false;
			}
		}
	}
