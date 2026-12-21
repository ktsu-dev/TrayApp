// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Demo;

using System;
using System.Globalization;
using System.Threading;

/// <summary>
/// The demo's entire platform layer: a clock that runs while a switch is on.
/// </summary>
/// <remarks>
/// A real tool would hold a power assertion, a mount, or a socket here. The point of the demo is that
/// ktsu.TrayApp does not care which: it needs a getter, a setter, and a sentence.
/// </remarks>
/// <param name="time">Where the clock and the refresh timer come from.</param>
internal sealed class Stopwatch(TimeProvider time) : IDisposable
{
	/// <summary>How often a running stopwatch asks the tray to re-read its status line.</summary>
	internal static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);

	private DateTimeOffset startedAt = time.GetUtcNow();
	private ITimer? refreshTimer;

	/// <summary>Initializes a new instance of the <see cref="Stopwatch"/> class on the system clock.</summary>
	public Stopwatch()
		: this(TimeProvider.System)
	{
	}

	/// <summary>
	/// Gets a value indicating whether the stopwatch is running.
	/// </summary>
	/// <remarks>
	/// On by default, so a console run does something without a menu to switch it on. In the tray the
	/// remembered value is restored over this before anything starts.
	/// </remarks>
	public bool IsRunning { get; private set; } = true;

	/// <summary>Starts or stops the stopwatch.</summary>
	/// <param name="running">Whether it should be running.</param>
	public void SetRunning(bool running)
	{
		if (running && !IsRunning)
		{
			startedAt = time.GetUtcNow();
		}

		IsRunning = running;
	}

	/// <summary>Anchors the clock at the moment the tool starts, whatever the switch was restored to.</summary>
	public void Begin() => startedAt = time.GetUtcNow();

	/// <summary>Stops the stopwatch on the way out.</summary>
	public void Stop()
	{
		SetRunning(false);
		Dispose();
	}

	/// <summary>
	/// Asks the tray to re-read the status line every second while the stopwatch runs.
	/// </summary>
	/// <param name="refresh">The tray's refresh delegate, from <see cref="TrayAppBuilder.RefreshOn"/>.</param>
	/// <remarks>
	/// The tray only reads getters at start-up, on a click, and when told to, so a status that changes
	/// with time needs something to tell it. Without this the status line reads "running for 00:00:00"
	/// for the whole run.
	/// </remarks>
	public void RefreshEverySecond(Action refresh)
	{
		Ensure.NotNull(refresh);
		refreshTimer?.Dispose();
		refreshTimer = time.CreateTimer(
			_ =>
			{
				if (IsRunning)
				{
					refresh();
				}
			},
			state: null,
			RefreshInterval,
			RefreshInterval);
	}

	/// <summary>Describes what the stopwatch is doing, for the menu and for <c>--status</c>.</summary>
	/// <returns>The description.</returns>
	public string Describe()
	{
		if (!IsRunning)
		{
			return "idle";
		}

		TimeSpan elapsed = time.GetUtcNow() - startedAt;

		// Whole hours rather than the hh of a TimeSpan, which wraps at a day: 25 hours would read 01:00:00.
		long hours = (long)elapsed.TotalHours;
		return string.Create(CultureInfo.InvariantCulture, $"running for {hours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}");
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		refreshTimer?.Dispose();
		refreshTimer = null;
	}
}
