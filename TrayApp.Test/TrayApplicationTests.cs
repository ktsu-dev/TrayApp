// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Test;

using System;
using System.Linq;
using Avalonia.Controls;
using ktsu.TrayApp;
using ktsu.TrayApp.Cli;
using ktsu.TrayApp.Menu;
using ktsu.TrayApp.Tray;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Tests for the parts of the Avalonia host that do not need a display.
/// </summary>
/// <remarks>
/// That there are any is the point. The host builds its native menu items in the constructor and leaves the
/// <see cref="TrayIcon"/> until <c>OnFrameworkInitializationCompleted</c>, because a <c>TrayIcon</c>'s
/// constructor reaches for a platform handle that does not exist until Avalonia has started and a
/// <c>NativeMenuItem</c> does not. If that split is ever undone, these tests stop constructing.
/// </remarks>
[TestClass]
public class TrayApplicationTests
{
	private static TrayAppDefinition Definition(bool withStatus = true) =>
		TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Status(withStatus ? () => "idle" : null!)
			.Toggle("One", () => true, _ => { })
			.Separator()
			.Command("Two", () => { })
			.Build();

	private static TrayApplication Host(TrayAppDefinition app, out TrayMenu menu)
	{
		menu = new TrayMenu(app.DisplayName, app.Status, app.Items);
		return new TrayApplication(app, menu, duration: null, onToggled: null);
	}

	[TestMethod]
	public void Constructor_BuildsTheMenuWithoutAPlatform()
	{
		using TrayApplication host = Host(Definition(), out TrayMenu menu);

		Assert.IsFalse(host.HasStarted);
		Assert.AreEqual(menu.Items.Count, host.NativeMenu.Items.Count);
	}

	[TestMethod]
	public void Constructor_ProjectsEachKindOntoTheRightNativeItem()
	{
		using TrayApplication host = Host(Definition(), out TrayMenu menu);

		// status, separator, toggle, separator, command, separator, quit
		string[] shapes = [.. host.NativeMenu.Items.Select(item => item is NativeMenuItemSeparator ? "separator" : "item")];

		CollectionAssert.AreEqual(
			new[] { "item", "separator", "item", "separator", "item", "separator", "item" },
			shapes);

		NativeMenuItem toggle = (NativeMenuItem)host.NativeMenu.Items[2];
		Assert.AreEqual(MenuItemToggleType.CheckBox, toggle.ToggleType);
		Assert.AreEqual("One", toggle.Header);

		NativeMenuItem command = (NativeMenuItem)host.NativeMenu.Items[4];
		Assert.AreEqual(MenuItemToggleType.None, command.ToggleType);

		NativeMenuItem quit = (NativeMenuItem)host.NativeMenu.Items[6];
		Assert.AreEqual("Quit Demo", quit.Header);
	}

	[TestMethod]
	public void Constructor_DoublesUnderscoresSoTheMenuShowsThem()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("my_tool")
			.DisplayName("my_tool")
			.Toggle("keep_awake", () => true, _ => { })
			.Command("open_log", () => { })
			.Build();

		using TrayApplication host = Host(app, out _);

		string?[] headers = [.. host.NativeMenu.Items.Where(item => item is not NativeMenuItemSeparator).Cast<NativeMenuItem>().Select(item => item.Header)];

		Assert.Contains("keep__awake", headers);
		Assert.Contains("open__log", headers);
		Assert.Contains("Quit my__tool", headers);
	}

	[TestMethod]
	public void TrayIconClick_DoublesUnderscoresInTheRefreshedStatusLine()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("my_tool")
			.DisplayName("my_tool")
			.Status(() => "saving to ~/.config/my_tool/tray.json")
			.Toggle("One", () => true, _ => { })
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		host.OnTrayIconClicked(this, EventArgs.Empty);

		Assert.AreEqual("saving to ~/.config/my_tool/tray.json", menu.StatusItem!.Header);
		Assert.AreEqual("saving to ~/.config/my__tool/tray.json", ((NativeMenuItem)host.NativeMenu.Items[0]).Header);
	}

	[TestMethod]
	public void TrayIconClick_WhenTheActiveWhenGetterThrows_ShowsTheFailureInTheStatusLine()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("Demo")
			.Status(() => "idle")
			.Toggle("One", () => true, _ => { })
			.ActiveWhen(() => throw new InvalidOperationException("active-state broke"))
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		// Every refresh, not only the first: each one starts by clearing the previous refresh's failure.
		for (int i = 0; i < 3; i++)
		{
			host.OnTrayIconClicked(this, EventArgs.Empty);

			Assert.AreEqual("active-state broke", menu.LastError);
			Assert.AreEqual("Demo failed: active-state broke", ((NativeMenuItem)host.NativeMenu.Items[0]).Header);
		}
	}

	[TestMethod]
	public void Activate_WhenTheCommandFails_DoublesTheUnderscoresInTheErrorLine()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("my_tool")
			.DisplayName("my_tool")
			.Status(() => "idle")
			.Command("Save", () => throw new InvalidOperationException("can't write my_tool/tray.json"))
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		host.Activate(menu.Items.Single(item => item.Header == "Save"));

		// The model keeps the text as written; only what is handed to the native menu is escaped.
		Assert.AreEqual("my_tool failed: can't write my_tool/tray.json", menu.StatusItem!.Header);
		Assert.AreEqual("my__tool failed: can't write my__tool/tray.json", ((NativeMenuItem)host.NativeMenu.Items[0]).Header);
	}

	[TestMethod]
	[DataRow("plain", "plain")]
	[DataRow("", "")]
	[DataRow("_", "__")]
	[DataRow("a__b", "a____b")]
	public void AsMenuText_DoublesEveryUnderscore(string header, string expected) =>
		Assert.AreEqual(expected, TrayApplication.AsMenuText(header));

	[TestMethod]
	public void Constructor_WithNoStatus_LeavesTheStatusLineOut()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		Assert.IsNull(menu.StatusItem);
		Assert.AreEqual(menu.Items.Count, host.NativeMenu.Items.Count);
	}

	[TestMethod]
	public void Activate_WithNoStatus_ShowsTheFailureInTheNativeMenu()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("Keep awake", () => false, _ => throw new InvalidOperationException("no inhibitor available"))
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);
		NativeMenuItem failure = (NativeMenuItem)host.NativeMenu.Items[0];
		NativeMenuItemSeparator separator = (NativeMenuItemSeparator)host.NativeMenu.Items[1];

		Assert.IsFalse(failure.IsVisible, "the failure line stays hidden until something fails");
		Assert.IsFalse(separator.IsVisible, "and so does the separator under it");

		host.Activate(menu.Items.First(item => item is TrayToggleItem));

		Assert.IsTrue(failure.IsVisible);
		Assert.AreEqual("Demo failed: no inhibitor available", failure.Header);
		Assert.IsFalse(failure.IsEnabled);
		Assert.IsTrue(separator.IsVisible);
		Assert.AreEqual(OperatingSystem.IsLinux() ? "Demo" : "Demo failed: no inhibitor available", host.ToolTip);
	}

	[TestMethod]
	public void Dispose_BeforeTheTrayStarted_DoesNotStopTheTool()
	{
		bool stopped = false;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStop(() => stopped = true)
			.Build();

		TrayApplication host = Host(app, out _);
		host.Dispose();

		// The start action runs in OnFrameworkInitializationCompleted, so a tray that never came up never
		// started the tool. Stopping it here would release something the tool does not hold, and the console
		// fallback that follows would then start and stop it a second time.
		Assert.IsFalse(stopped);
	}

	[TestMethod]
	public void Dispose_IsIdempotent()
	{
		int stops = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStop(() => stops++)
			.Build();

		TrayApplication host = Host(app, out _);

		host.Dispose();
		host.Dispose();

		// Disposing twice must not release twice. The fallback path disposes the host itself after the run
		// call throws, and the lifetime's Exit handler has usually disposed it already by then.
		Assert.AreEqual(0, stops);
	}

	[TestMethod]
	public void TrayIconClick_WithTheToggleDisabled_DoesNotRunTheToolsSetter()
	{
		int setterCalls = 0;
		bool available = false;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("Keep awake", () => false, _ => setterCalls++, isEnabled: () => available)
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		// What painting the menu would have read. IsEnabled is a cache of the last refresh, so without this
		// the item still carries its default of enabled and the assertion would pass for the wrong reason.
		menu.Refresh();

		host.OnTrayIconClicked(this, EventArgs.Empty);

		// The menu shows this greyed out, so a click on the icon has to agree with it. The native menu entry
		// is refused by the toolkit; the icon is the path with nothing in the way.
		Assert.AreEqual(0, setterCalls);
	}

	[TestMethod]
	public void TrayIconClick_WithTheFirstToggleDisabled_LeavesTheSecondToggleAlone()
	{
		int firstSetterCalls = 0;
		int secondSetterCalls = 0;
		int remembered = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("Keep awake", () => false, _ => firstSetterCalls++, isEnabled: () => false)
			.Toggle("Start at login", () => false, _ => secondSetterCalls++)
			.Build();

		TrayMenu menu = new(app.DisplayName, app.Status, app.Items);
		using TrayApplication host = new(app, menu, duration: null, onToggled: _ => remembered++);
		menu.Refresh();

		host.OnTrayIconClicked(this, EventArgs.Empty);

		// The icon follows the first toggle, so a click on it that flipped the second would change - and
		// remember - a setting the icon gives no sign of. A disabled first toggle makes the click do nothing.
		Assert.AreEqual(0, firstSetterCalls);
		Assert.AreEqual(0, secondSetterCalls);
		Assert.AreEqual(0, remembered);
	}

	[TestMethod]
	public void TrayIconClick_WithTheToggleEnabled_RunsTheToolsSetter()
	{
		int setterCalls = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("Keep awake", () => false, _ => setterCalls++, isEnabled: () => true)
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);
		menu.Refresh();

		host.OnTrayIconClicked(this, EventArgs.Empty);

		// The fast path still has to work. Guarding it is worth nothing if it guards everything.
		Assert.AreEqual(1, setterCalls);
	}

	[TestMethod]
	public void TrayIconClick_BecomingEnabledAgain_RunsTheToolsSetter()
	{
		int setterCalls = 0;
		bool available = false;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("Keep awake", () => false, _ => setterCalls++, isEnabled: () => available)
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		menu.Refresh();
		host.OnTrayIconClicked(this, EventArgs.Empty);

		available = true;
		menu.Refresh();
		host.OnTrayIconClicked(this, EventArgs.Empty);

		// Refused while the tool said it was unavailable, served once it said otherwise. The guard reads the
		// refreshed state rather than latching on the first answer.
		Assert.AreEqual(1, setterCalls);
	}

	[TestMethod]
	public void Activate_WithTheItemDisabled_DoesNotRunTheToolsSetter()
	{
		int setterCalls = 0;
		bool available = true;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("Keep awake", () => false, _ => setterCalls++, isEnabled: () => available)
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		menu.Refresh();
		available = false;
		menu.Refresh();

		TrayMenuItem toggle = menu.Items.First(item => item is TrayToggleItem);
		host.Activate(toggle);

		// The backstop behind the native menu. The toolkit will not raise Click for a greyed-out item, but
		// it greys it out as of the last refresh, and a click already on its way when the tool became
		// unavailable still arrives here. NativeMenuItem exposes Click with no way to raise it, so this
		// calls the handler's target rather than the event.
		Assert.AreEqual(0, setterCalls);
	}

	[TestMethod]
	public void TrayIconClick_WithNoToggleAtAll_DoesNothing()
	{
		int commandCalls = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Command("Two", () => commandCalls++)
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);
		menu.Refresh();

		host.OnTrayIconClicked(this, EventArgs.Empty);

		// The fast path is for toggles. A menu of commands must not have one picked for it, and quit least
		// of all.
		Assert.AreEqual(0, commandCalls);
	}

	[TestMethod]
	public void StartTool_WhenTheStartActionSucceeds_KeepsTheSeededRestoreError()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Status(() => "idle")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => { })
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);
		menu.SeedError("no inhibitor");

		host.StartTool();

		// The remembered setting was not applied, and a successful start does not change that. Clearing the
		// message here would put a healthy status line in front of the user before the menu is ever painted.
		Assert.AreEqual("no inhibitor", menu.LastError);
		Assert.AreEqual("Demo failed: no inhibitor", menu.StatusItem!.Header);
	}

	[TestMethod]
	public void StartTool_WhenTheStartActionFails_ReportsItsOwnError()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Status(() => "idle")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => throw new InvalidOperationException("device busy"))
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);
		menu.SeedError("no inhibitor");

		host.StartTool();

		// The start refusal is the newer and more pressing failure, so it wins the one status line.
		Assert.AreEqual("device busy", menu.LastError);
	}

	[TestMethod]
	public void Dispose_WhenTheStopActionThrows_ReportsItAndRecordsTheFailure()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => { })
			.OnStop(() => throw new InvalidOperationException("inhibitor already gone"))
			.Build();

		TrayApplication host = Host(app, out _);
		host.StartTool();

		using System.IO.StringWriter error = new();
		System.IO.TextWriter original = Console.Error;
		Console.SetError(error);
		try
		{
			// Dispose runs from the lifetime's Exit event; an exception here would reach RunTray's teardown
			// catch, which takes it for Avalonia noise and exits 0 without a word.
			host.Dispose();
		}
		finally
		{
			Console.SetError(original);
		}

		Assert.IsTrue(host.StopFailed);
		Assert.AreEqual($"demo: inhibitor already gone{Environment.NewLine}", error.ToString());
	}

	[TestMethod]
	public void RecoverFromTrayFailure_WhenTheStopActionThrew_ExitsOne()
	{
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => { })
			.OnStop(() => throw new InvalidOperationException("inhibitor already gone"))
			.Build();

		using TrayApplication host = Host(app, out _);
		host.StartTool();

		using System.IO.StringWriter error = new();
		System.IO.TextWriter original = Console.Error;
		Console.SetError(error);
		int exitCode;
		try
		{
			exitCode = TrayAppBuilder.RecoverFromTrayFailure(app, new CommandLineOptions(), host, new InvalidOperationException("late"));
		}
		finally
		{
			Console.SetError(original);
		}

		Assert.AreEqual(1, exitCode);
		Assert.Contains("demo: inhibitor already gone", error.ToString());
	}

	[TestMethod]
	public void Dispose_AfterTheToolStartedButBeforeTheTrayFinishedStarting_StopsTheTool()
	{
		int stops = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => { })
			.OnStop(() => stops++)
			.Build();

		TrayApplication host = Host(app, out _);
		host.StartTool();
		host.Dispose();

		// Whatever threw between the start action and the end of start-up, the tool is holding what it took,
		// and nothing else will release it.
		Assert.IsFalse(host.HasStarted);
		Assert.AreEqual(1, stops);
	}

	[TestMethod]
	public void RecoverFromTrayFailure_AfterTheToolStarted_DoesNotStartItAgain()
	{
		int starts = 0;
		int stops = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => starts++)
			.OnStop(() => stops++)
			.Build();

		using TrayApplication host = Host(app, out _);
		host.StartTool();

		// What a missing icon resource or a throwing status getter looks like from RunTray: start-up threw
		// after the start action had run, so HasStarted is still false.
		int exitCode = TrayAppBuilder.RecoverFromTrayFailure(
			app,
			new CommandLineOptions { Duration = TimeSpan.Zero },
			host,
			new InvalidOperationException("The tray icon 'nope-idle.png' is missing"));

		Assert.AreEqual(1, starts);
		Assert.AreEqual(1, stops);
		Assert.AreEqual(1, exitCode);
	}

	[TestMethod]
	public void RecoverFromTrayFailure_BeforeTheToolStarted_FallsBackToTheConsole()
	{
		int starts = 0;
		int stops = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => starts++)
			.OnStop(() => stops++)
			.Build();

		using TrayApplication host = Host(app, out _);

		int exitCode = TrayAppBuilder.RecoverFromTrayFailure(
			app,
			new CommandLineOptions { Duration = TimeSpan.Zero },
			host,
			new InvalidOperationException("XOpenDisplay failed"));

		// The windowing stack refused before anything was started, so the terminal run is the only start.
		Assert.AreEqual(1, starts);
		Assert.AreEqual(1, stops);
		Assert.AreEqual(0, exitCode);
	}

	[TestMethod]
	public void StartTool_WithNoStartAction_KeepsTheSeededErrorAndRecordsTheStart()
	{
		using TrayApplication host = Host(Definition(), out TrayMenu menu);
		menu.SeedError("no inhibitor");

		host.StartTool();

		// There is no start action to succeed, so nothing clears the restore error; the tool still counts as
		// started, so a later failure stops it rather than starting it again in the terminal.
		Assert.IsTrue(host.ToolStarted);
		Assert.AreEqual("no inhibitor", menu.LastError);
	}

	[TestMethod]
	public void RecoverFromTrayFailure_WithNoHost_FallsBackToTheConsole()
	{
		int starts = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStart(() => starts++)
			.Build();

		// Avalonia can refuse before it ever asks for the application, leaving no host to dispose.
		int exitCode = TrayAppBuilder.RecoverFromTrayFailure(
			app,
			new CommandLineOptions { Duration = TimeSpan.Zero },
			host: null,
			new InvalidOperationException("XOpenDisplay failed"));

		Assert.AreEqual(1, starts);
		Assert.AreEqual(0, exitCode);
	}

	[TestMethod]
	public void RecoverFromTrayFailure_WithDebugOutputOn_StillStopsTheToolOnce()
	{
		int stops = 0;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Toggle("One", () => false, _ => { })
			.OnStop(() => stops++)
			.Build();

		using TrayApplication host = Host(app, out _);
		host.StartTool();

		string? previous = Environment.GetEnvironmentVariable("TRAYAPP_DEBUG");

		try
		{
			Environment.SetEnvironmentVariable("TRAYAPP_DEBUG", "1");

			int exitCode = TrayAppBuilder.RecoverFromTrayFailure(
				app,
				new CommandLineOptions { Duration = TimeSpan.Zero },
				host,
				new InvalidOperationException("status getter threw"));

			// Printing the full exception is diagnostic only; it must not change what the run ends as.
			Assert.AreEqual(1, exitCode);
			Assert.AreEqual(1, stops);
		}
		finally
		{
			Environment.SetEnvironmentVariable("TRAYAPP_DEBUG", previous);
		}
	}

	[TestMethod]
	public void ToolTipFor_OnLinux_StaysTheDisplayNameWhateverTheStatusSays()
	{
		string status = "idle";
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Status(() => status)
			.Build();
		TrayMenu menu = new(app.DisplayName, app.Status, app.Items);

		// Avalonia makes this text the StatusNotifierItem's Id, which has to be the same in every state.
		menu.Refresh();
		Assert.AreEqual("Demo", TrayApplication.ToolTipFor(menu.StatusItem?.Header, app.DisplayName, isLinux: true));

		status = "running for 00:00:05";
		menu.Refresh();
		Assert.AreEqual("Demo", TrayApplication.ToolTipFor(menu.StatusItem?.Header, app.DisplayName, isLinux: true));
	}

	[TestMethod]
	public void Activate_ARefreshThatChangesTheStatus_KeepsTheLinuxToolTipToTheDisplayName()
	{
		bool running = false;

		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Status(() => running ? "running for 00:00:05" : "idle")
			.Toggle("Running", () => running, value => running = value)
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		host.Activate(menu.Items.First(item => item is TrayToggleItem));

		// The refresh after a click is what used to hand the status to the tray icon, and on Linux Avalonia
		// makes that text the StatusNotifierItem's Id.
		Assert.IsTrue(running);
		Assert.AreEqual(OperatingSystem.IsLinux() ? "Demo" : "running for 00:00:05", host.ToolTip);
	}

	[TestMethod]
	public void ToolTipFor_OffLinux_FollowsTheStatus()
	{
		Assert.AreEqual("idle", TrayApplication.ToolTipFor("idle", "Demo", isLinux: false));
		Assert.AreEqual("running for 00:00:05", TrayApplication.ToolTipFor("running for 00:00:05", "Demo", isLinux: false));
	}

	[TestMethod]
	public void ToolTipFor_WithNoStatus_IsTheDisplayName()
	{
		Assert.AreEqual("Demo", TrayApplication.ToolTipFor(null, "Demo", isLinux: false));
		Assert.AreEqual("Demo", TrayApplication.ToolTipFor(null, "Demo", isLinux: true));
	}

	[TestMethod]
	public void Activate_WhenAGetterThrowsInTheRefresh_KeepsTheTrayRunning()
	{
		int reads = 0;
		TrayAppDefinition app = TrayAppBuilder.Create("demo")
			.DisplayName("Demo")
			.Status(() => ++reads > 1 ? throw new System.IO.IOException("state file unreadable") : "idle")
			.Command("Go", () => { })
			.Build();

		using TrayApplication host = Host(app, out TrayMenu menu);

		host.Activate(menu.Items.Single(item => item.Header == "Go"));

		Assert.AreEqual("state file unreadable", menu.LastError);
		Assert.AreEqual("Demo failed: state file unreadable", ((NativeMenuItem)host.NativeMenu.Items[0]).Header);
	}
}
