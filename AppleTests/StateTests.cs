// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using AppleTV.CrestronDriver.Extension;

internal static class StateTests
	{
	internal static async Task RunAsync (Action<bool, string> check)
		{
		var plan = new ConnectionPlan (2);
		plan.Advance (LinkResult.Failed);
		check (plan.Phase == LinkPhase.Release, "failed attempt must release");
		plan.Advance (LinkResult.Completed);
		check (plan.Candidate == 1 && plan.Phase == LinkPhase.Open, "next candidate");
		plan.Advance (LinkResult.Failed);
		plan.Advance (LinkResult.Completed);
		check (plan.Phase == LinkPhase.Backoff && plan.DelaySeconds == 5, "delay after all candidates fail");
		foreach (var phase in new[] { LinkPhase.Open, LinkPhase.Status, LinkPhase.Applications, LinkPhase.Observe })
			{
			plan.Advance (LinkResult.Completed);
			check (plan.Phase == phase, "enter " + phase);
			}

		plan.Advance (LinkResult.Closed);
		plan.Advance (LinkResult.Completed);
		check (plan.Phase == LinkPhase.Open && plan.Candidate == 0 && plan.DelaySeconds == 0, "retry established connection immediately");
		long ms = 500000;
		var recovery = new ConnectionPlan (1, () => ms);
		recovery.Advance (LinkResult.Completed);
		recovery.Advance (LinkResult.Completed);
		recovery.Advance (LinkResult.Completed);
		recovery.Advance (LinkResult.Closed);
		recovery.Advance (LinkResult.Completed);
		check (!recovery.DiscoverFirst && recovery.DelaySeconds == 0, "brief drop tries last known endpoint immediately");
		foreach (var seconds in new[] { 2, 4, 5, 5 })
			{
			recovery.Advance (LinkResult.Failed);
			recovery.Advance (LinkResult.Completed);
			check (recovery.DelaySeconds == seconds && recovery.DiscoverFirst, "short recovery retries prefer fresh service port");
			recovery.Advance (LinkResult.Completed);
			}

		ms += 120000;
		recovery.Advance (LinkResult.Failed);
		recovery.Advance (LinkResult.Completed);
		check (recovery.DelaySeconds == 10 && !recovery.DiscoverFirst, "long outage restores ordinary backoff");
		recovery.Advance (LinkResult.Completed);
		recovery.Advance (LinkResult.Completed);
		recovery.Advance (LinkResult.Completed);
		recovery.Advance (LinkResult.Completed);
		check (recovery.Phase == LinkPhase.Observe && recovery.DelaySeconds == 0, "recovery clears delay");
		var retry = new ConnectionPlan (1);
		for (int i = 1; i <= 8; ++i)
			{
			retry.Advance (LinkResult.Failed);
			retry.Advance (LinkResult.Completed);
			check (retry.Phase == LinkPhase.Backoff && retry.DelaySeconds == Math.Min (30, i * 5), "bounded delay");
			retry.Advance (LinkResult.Completed);
			}

		retry.Advance (LinkResult.Stop);
		check (retry.Phase == LinkPhase.Release, "cancel drains attempt");
		retry.Advance (LinkResult.Completed);
		retry.Advance (LinkResult.Closed);
		check (retry.Phase == LinkPhase.Stopped, "late disconnect cannot reconnect");

		var state = CompanionProbe.Next (CompanionHealth.Healthy, ProbeResult.Missed);
		check (state == CompanionHealth.Suspect, "first real miss");
		check (CompanionProbe.Next (state, ProbeResult.Busy) == state, "busy channel preserves health");
		check (CompanionProbe.Next (state, ProbeResult.Reply) == CompanionHealth.Healthy, "reply resets misses");
		check (CompanionProbe.Next (state, ProbeResult.Missed) == CompanionHealth.Lost, "second miss disconnects");
		check (CompanionProbe.Next (CompanionHealth.Healthy, ProbeResult.Closed) == CompanionHealth.Lost, "closed session");

		using var owner = new ConnectionOwner ();
		using var first = new LinkAttempt (owner.Token);
		using var second = new LinkAttempt (owner.Token);
		var pending = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		var response = first.AwaitCommandAsync (pending.Task);
		first.Close ();
		first.Close ();
		check (await response == LinkResult.Closed && !second.Closed.IsCompleted, "disconnect during refresh is scoped to attempt");
		pending.SetException (new IOException ());
		check (await second.AwaitCommandAsync (Task.CompletedTask) == LinkResult.Completed, "refresh success");
		owner.Stop ();
		check (owner.Cancelled.IsCompleted && second.Closed.IsCompleted, "cancellation wakes observer");

		var media = new MediaPlan ();
		foreach (var seconds in new[] { 5, 10, 20, 40, 80, 90, 90 })
			{
			media.Begin ();
			check (media.Retry ().TotalSeconds == seconds && media.Phase == MediaPhase.Retry, "bounded metadata delay");
			}

		media.Begin ();
		foreach (var phase in new[] { MediaPhase.Verification, MediaPhase.Channel, MediaPhase.Subscription, MediaPhase.Streaming })
			{
			media.Advance ();
			check (media.Phase == phase, "metadata " + phase);
			}

		check (media.Retry ().TotalSeconds == 5, "stream resets metadata delay");
		}
	}
