// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE file in the repository root.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using AppleTV.CrestronDriver;
using AppleTvControlLibrary.Protocol;

using NUnit.Framework;

namespace AppleTVCrestronDriver.Tests;

[TestFixture]
public sealed class AppleTvConnectionHealthTests
	{
	[Test]
	public async Task DropsAHalfOpenSessionAfterTwoUnansweredRequests ()
		{
		var probe = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		var delays = new List<double> ();
		int requests = 0;
		int disconnects = 0;
		await AppleTvConnectionHealth.MonitorAsync (() => true, () => { requests++; return probe.Task; },
			() => disconnects++, CancellationToken.None, (span, _) =>
				{
				delays.Add (span.TotalSeconds);
				return Task.CompletedTask;
				});

		probe.SetResult (true);
		Assert.That (requests, Is.EqualTo (2));
		Assert.That (disconnects, Is.EqualTo (1));
		Assert.That (delays, Is.EqualTo (new[] { 10d, 5d, 10d, 5d }));
		}

	[Test]
	public async Task AnAuthenticatedErrorResponseResetsTheFailureCount ()
		{
		var unavailable = new InvalidOperationException ("Transport unavailable.");
		var unsupported = new ProtocolException ("App list failed.", new ProtocolException ("Command failed: No request handler"));
		Task[] responses =
			[
			Task.FromException (unavailable),
			Task.FromException (unsupported),
			Task.FromException (unavailable),
			Task.FromException (unavailable)
			];
		int requests = 0;
		int disconnects = 0;
		await AppleTvConnectionHealth.MonitorAsync (() => requests < responses.Length, () => responses[requests++],
			() => disconnects++, CancellationToken.None, (_, _) => Task.CompletedTask);

		Assert.That (requests, Is.EqualTo (4));
		// The fixture's current session predicate becomes false on the last request.
		Assert.That (disconnects, Is.Zero);
		}

	[Test]
	public async Task StopsWhenTheConnectionIsReplacedDuringItsDelay ()
		{
		bool current = true;
		int requests = 0;
		int disconnects = 0;
		await AppleTvConnectionHealth.MonitorAsync (() => current,
			() => { requests++; return Task.CompletedTask; },
			() => disconnects++, CancellationToken.None, (_, _) =>
				{
				current = false;
				return Task.CompletedTask;
				});

		Assert.That (requests, Is.Zero);
		Assert.That (disconnects, Is.Zero);
		}
	}
