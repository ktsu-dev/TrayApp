// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Test;

using System;
using ktsu.TrayApp.Demo;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Tests for the demo's stopwatch, which the README holds up as the wiring a tool with a status line copies.
/// </summary>
[TestClass]
public class DemoStopwatchTests
{
	[TestMethod]
	public void RefreshEverySecond_WhileRunning_AsksTheTrayToReReadTheStatusEachSecond()
	{
		ManualTimeProvider time = new();
		using Stopwatch stopwatch = new(time);
		stopwatch.Begin();
		int refreshes = 0;
		stopwatch.RefreshEverySecond(() => refreshes++);

		time.Advance(TimeSpan.FromSeconds(3));

		Assert.AreEqual(3, refreshes);
		Assert.AreEqual("running for 00:00:03", stopwatch.Describe());
	}

	[TestMethod]
	public void RefreshEverySecond_WhileIdle_LeavesTheTrayAlone()
	{
		ManualTimeProvider time = new();
		using Stopwatch stopwatch = new(time);
		int refreshes = 0;
		stopwatch.RefreshEverySecond(() => refreshes++);
		stopwatch.SetRunning(false);

		time.Advance(TimeSpan.FromSeconds(3));

		Assert.AreEqual(0, refreshes);
		Assert.AreEqual("idle", stopwatch.Describe());
	}

	[TestMethod]
	public void Stop_EndsTheRefreshes()
	{
		ManualTimeProvider time = new();
		using Stopwatch stopwatch = new(time);
		int refreshes = 0;
		stopwatch.RefreshEverySecond(() => refreshes++);
		stopwatch.Stop();
		stopwatch.SetRunning(true);

		time.Advance(TimeSpan.FromSeconds(3));

		Assert.AreEqual(0, refreshes);
	}

	[TestMethod]
	public void Describe_PastADay_KeepsCountingHours()
	{
		ManualTimeProvider time = new();
		using Stopwatch stopwatch = new(time);
		stopwatch.Begin();

		time.Advance(new TimeSpan(1, 1, 2, 3));

		Assert.AreEqual("running for 25:02:03", stopwatch.Describe());
	}
}
