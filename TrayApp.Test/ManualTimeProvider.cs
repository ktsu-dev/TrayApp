// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Test;

using System;
using System.Collections.Generic;
using System.Threading;

/// <summary>
/// A clock that only moves when a test moves it, and fires its timers on the test's thread as it does.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
	private readonly List<ManualTimer> timers = [];
	private DateTimeOffset now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

	public override DateTimeOffset GetUtcNow() => now;

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		ManualTimer timer = new(this, callback, state);
		timer.Change(dueTime, period);
		timers.Add(timer);
		return timer;
	}

	/// <summary>Moves the clock forward one second at a time, firing every timer that comes due.</summary>
	/// <param name="by">How far to move it.</param>
	public void Advance(TimeSpan by)
	{
		DateTimeOffset target = now + by;
		while (now < target)
		{
			TimeSpan step = TimeSpan.FromSeconds(1) < target - now ? TimeSpan.FromSeconds(1) : target - now;
			now += step;
			foreach (ManualTimer timer in timers.ToArray())
			{
				timer.FireIfDue(now);
			}
		}
	}

	private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
	{
		private DateTimeOffset? due;
		private TimeSpan period;

		public bool Change(TimeSpan dueTime, TimeSpan period)
		{
			due = dueTime == Timeout.InfiniteTimeSpan ? null : owner.now + dueTime;
			this.period = period;
			return true;
		}

		public void FireIfDue(DateTimeOffset now)
		{
			while (due is DateTimeOffset at && at <= now)
			{
				due = period == Timeout.InfiniteTimeSpan || period == TimeSpan.Zero ? null : at + period;
				callback(state);
			}
		}

		public void Dispose()
		{
			due = null;
			owner.timers.Remove(this);
		}

		public System.Threading.Tasks.ValueTask DisposeAsync()
		{
			Dispose();
			return default;
		}
	}
}
