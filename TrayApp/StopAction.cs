// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp;

using System;
using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Runs the tool's stop action the way its start action is run: a refusal is reported, not thrown.
/// </summary>
/// <remarks>
/// A stop action can fail for ordinary reasons - the inhibitor was already dropped because the D-Bus
/// connection went away, the device the tool held was unplugged. Unguarded, the same failure crashed a
/// console run with exit 134 and was swallowed by the tray's teardown handling with exit 0.
/// </remarks>
internal static class StopAction
{
	/// <summary>
	/// Runs the tool's stop action, if it has one.
	/// </summary>
	/// <param name="app">The tool being stopped.</param>
	/// <returns><see langword="true"/> when the stop action succeeded or there is none; <see langword="false"/> when it threw.</returns>
	[SuppressMessage(
		"Design",
		"CA1031:Do not catch general exception types",
		Justification = "The stop action belongs to the consuming tool, so there is no exception type to filter on beyond the fatal ones FatalError excludes; reporting the failure and exiting 1 is the contract the exit codes in --help describe.")]
	internal static bool Run(TrayAppDefinition app)
	{
		Ensure.NotNull(app);

		try
		{
			app.OnStop?.Invoke();
			return true;
		}
		catch (Exception ex) when (FatalError.IsNotFatal(ex))
		{
			Console.Error.WriteLine($"{app.Name}: {ex.Message}");
			return false;
		}
	}
}
