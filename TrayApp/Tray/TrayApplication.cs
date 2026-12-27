// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Tray;

using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using ktsu.TrayApp.Menu;

/// <summary>
/// The tray host: one icon, one menu, no windows.
/// </summary>
/// <remarks>
/// <para>
/// Avalonia gives all three desktop platforms the same tray API - <c>Shell_NotifyIcon</c> on Windows,
/// <c>NSStatusItem</c> on macOS, and a StatusNotifierItem over D-Bus on Linux - which is the whole reason it
/// is here. Nothing else in this library needs a UI framework.
/// </para>
/// <para>
/// There is no XAML: the menu is built in code and <c>AvaloniaXamlLoader</c> is never called, so
/// <see cref="Initialize"/> has nothing to do. A tray icon and a native menu need no styles or theme, and
/// skipping XAML keeps a tool's payload and its startup cost down.
/// </para>
/// </remarks>
internal sealed class TrayApplication : Application, IDisposable
{
	private readonly TrayAppDefinition app;
	private readonly TrayMenu menu;
	private readonly TimeSpan? duration;
	private readonly Action<TrayToggleItem>? onToggled;

	// The native items exist from construction so the refresh path has nothing to null-check; only the tray
	// icon itself has to wait, because its constructor reaches for a platform handle that does not exist
	// until Avalonia has finished starting.
	private readonly List<(TrayMenuItem Model, NativeMenuItem Native)> entries = [];
	private readonly List<(TrayMenuItem Model, NativeMenuItemSeparator Native)> separators = [];

	private TrayIcon? trayIcon;
	private DispatcherTimer? expiryTimer;
	private bool disposed;
	private int shutdownRequested;

	/// <summary>
	/// Initializes a new instance of the <see cref="TrayApplication"/> class.
	/// </summary>
	/// <param name="app">The tool being run.</param>
	/// <param name="menu">The menu model to show.</param>
	/// <param name="duration">How long to run before quitting, or <see langword="null"/> to run until asked to stop.</param>
	/// <param name="onToggled">Called after a toggle changes, so the caller can remember it.</param>
	internal TrayApplication(TrayAppDefinition app, TrayMenu menu, TimeSpan? duration, Action<TrayToggleItem>? onToggled)
	{
		Ensure.NotNull(app);
		Ensure.NotNull(menu);

		this.app = app;
		this.menu = menu;
		this.duration = duration;
		this.onToggled = onToggled;
		EndRun = Shutdown;

		BuildNativeMenu();
	}

	/// <summary>
	/// Gets or sets what ends the run once a shutdown has been claimed.
	/// </summary>
	/// <remarks>
	/// The lifetime's shutdown, or the dispatcher's when there is no lifetime. Settable only so the tests can
	/// drive Quit and the <c>--for</c> expiry without shutting down the test host's dispatcher.
	/// </remarks>
	internal Action EndRun { get; set; }

	/// <summary>
	/// Gets the native menu the model was projected onto.
	/// </summary>
	/// <remarks>
	/// Exposed for the tests, which assert that the projection matches the model without a display. The
	/// projection is built in the constructor, so it is there to read before anything has started.
	/// </remarks>
	internal NativeMenu NativeMenu { get; } = [];

	/// <summary>
	/// Gets a value indicating whether the tray icon came up.
	/// </summary>
	/// <remarks>
	/// Avalonia's Linux tray backend watches the D-Bus status-notifier host from an <c>async void</c> method
	/// whose exception filter stops applying once the icon is disposed, so a perfectly ordinary shutdown can
	/// throw a <see cref="System.Threading.Tasks.TaskCanceledException"/> out of the run loop after the tray
	/// has already done its job. This is how the caller tells that apart from a tray that never started.
	/// </remarks>
	internal bool HasStarted { get; private set; }

	/// <summary>
	/// Gets a value indicating whether the tool's start action has run.
	/// </summary>
	/// <remarks>
	/// Set before <see cref="HasStarted"/>, and not the same thing: start-up can still throw after the start
	/// action - a status getter, a subscription, a missing icon resource - and by then the tool is holding
	/// whatever it took. <see cref="Dispose"/> stops it on this, and the caller must not start it again.
	/// </remarks>
	internal bool ToolStarted { get; private set; }

	/// <summary>
	/// Gets a value indicating whether the tool's stop action threw when <see cref="Dispose"/> ran it.
	/// </summary>
	/// <remarks>
	/// The failure has already been reported. The caller turns it into exit code 1, since the stop runs from
	/// the lifetime's <c>Exit</c> event, where there is no exit code to change.
	/// </remarks>
	internal bool StopFailed { get; private set; }

	/// <inheritdoc/>
	public override void Initialize() => Name = app.DisplayName;

	/// <inheritdoc/>
	public override void OnFrameworkInitializationCompleted()
	{
		menu.QuitRequested += OnQuitRequested;

		// Both images are decoded before the tool starts, so one Avalonia can't read fails here and takes the
		// console fallback, rather than the first time the tool turns on - which ends the run loop after the
		// toggle has already been remembered.
		_ = app.Icons?.Active;
		_ = app.Icons?.Idle;

		trayIcon = new TrayIcon { Menu = NativeMenu, IsVisible = true };

		// A left click is the fastest way to flip the first switch on Windows. Linux status-notifier hosts
		// and macOS mostly open the menu instead, which is why the menu carries the same toggle.
		trayIcon.Clicked += OnTrayIconClicked;

		// Registering the icon with the application is what disposes it on shutdown; a bare TrayIcon left
		// behind outlives the process on some Linux panels.
		TrayIcon.SetIcons(this, [trayIcon]);

		// Started here rather than before the run so that a tool whose start action throws still gets a tray
		// icon, with the refusal in its status line, instead of a process that exits before the user sees
		// anything. Run() puts the message where RefreshMenu will pick it up.
		StartTool();

		// The tool's own state can change with nobody having clicked anything - a timer expiring, a device
		// going away - and the menu only ever reads through getters, so all it needs is a nudge.
		app.RefreshSubscription?.Invoke(() => Dispatcher.UIThread.Post(RefreshMenu));

		ApplyDuration();
		RefreshMenu();

		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			desktop.Exit += OnExit;
		}

		HasStarted = true;

		base.OnFrameworkInitializationCompleted();
	}

	/// <summary>
	/// Runs the tool's start action, putting a refusal in the status line.
	/// </summary>
	/// <remarks>
	/// Internal so that the start sequence can be driven without a platform: everything here reads and
	/// writes menu state, and none of it needs the tray icon.
	/// </remarks>
	internal void StartTool()
	{
		ToolStarted = true;

		if (app.OnStart is null)
		{
			return;
		}

		// A failed preference restore was seeded before the menu existed, and a successful start does not
		// make the remembered setting any more applied. Run() clears the error on success, so put it back;
		// a failed start reports its own error instead, which is the more pressing of the two.
		// Only the seeded action error: a getter's failure is the next refresh's to keep or clear.
		string? seeded = menu.ActionError;

		if (menu.Run(app.OnStart) && seeded is not null)
		{
			menu.SeedError(seeded);
			menu.Refresh();
		}
	}

	/// <summary>
	/// Stops the tray icon and runs the tool's stop action.
	/// </summary>
	public void Dispose()
	{
		if (disposed)
		{
			return;
		}

		disposed = true;

		expiryTimer?.Stop();
		menu.QuitRequested -= OnQuitRequested;

		if (ToolStarted && !StopAction.Run(app))
		{
			StopFailed = true;
		}

		trayIcon?.Dispose();
		trayIcon = null;
	}

	private void BuildNativeMenu()
	{
		foreach (TrayMenuItem item in menu.Items)
		{
			if (item is TraySeparatorItem)
			{
				NativeMenuItemSeparator separator = new() { IsVisible = item.IsVisible };
				NativeMenu.Add(separator);
				separators.Add((item, separator));
				continue;
			}

			NativeMenuItem native = new(AsMenuText(item.Header)) { IsVisible = item.IsVisible };

			if (item is TrayToggleItem)
			{
				native.ToggleType = MenuItemToggleType.CheckBox;
			}

			if (item is not TrayStatusItem)
			{
				TrayMenuItem model = item;
				native.Click += (_, _) => Activate(model);
			}

			NativeMenu.Add(native);
			entries.Add((item, native));
		}
	}

	/// <summary>
	/// Flips the first toggle in the menu, the one the icon shows by default, and does nothing when that
	/// toggle is disabled.
	/// </summary>
	/// <remarks>
	/// A disabled first toggle is not passed over for the next one. The icon follows the first toggle unless
	/// the tool says otherwise, so flipping a later one would change - and, with a <c>persistAs</c> key,
	/// remember - a setting the icon gives no sign of.
	/// <para>
	/// A disabled toggle is left alone because this is the only activation path with nothing between the
	/// click and the tool's setter. The menu path is projected onto <see cref="NativeMenuItem"/>s that
	/// the toolkit greys out and refuses to raise <c>Click</c> for, so the tray icon is where a tool's
	/// <c>isEnabled</c> predicate would otherwise be silently ignored - the menu would show the action
	/// as unavailable while a click on the icon ran it anyway.
	/// </para>
	/// <para>
	/// Internal so that it can be driven without a platform: everything above this reads menu state
	/// that <see cref="TrayMenu.Refresh"/> populates with no display attached.
	/// </para>
	/// </remarks>
	internal void OnTrayIconClicked(object? sender, EventArgs e)
	{
		foreach ((TrayMenuItem model, _) in entries)
		{
			if (model is TrayToggleItem toggle)
			{
				if (toggle.IsEnabled)
				{
					Activate(model);
				}

				return;
			}
		}
	}

	/// <summary>
	/// Ends the run for the Quit item.
	/// </summary>
	/// <remarks>
	/// Internal so the tests can drive the path the real Quit item takes, which needs a platform to wire up.
	/// </remarks>
	internal void OnQuitRequested(object? sender, EventArgs e) => ShutdownFromUIThread();

	/// <summary>
	/// Ends the run for the <c>--for</c> expiry.
	/// </summary>
	internal void OnDurationExpired()
	{
		expiryTimer?.Stop();
		ShutdownFromUIThread();
	}

	/// <summary>
	/// Claims the shutdown and ends the run, from the UI thread that Quit and the expiry are raised on.
	/// </summary>
	/// <remarks>
	/// Every path that ends the run has to claim <see cref="shutdownRequested"/>, not only a signal's. A stop
	/// action that hangs after Quit or the expiry is still a stop under way, so the next Ctrl+C or
	/// <c>SIGTERM</c> must get its default handling and end the process, as it does in the console mode.
	/// </remarks>
	private void ShutdownFromUIThread()
	{
		if (Interlocked.Exchange(ref shutdownRequested, 1) == 0)
		{
			EndRun();
		}
	}

	/// <summary>
	/// Ends the run the way the Quit item does, from any thread.
	/// </summary>
	/// <remarks>
	/// This is what a signal handler calls, so it runs on whichever thread delivered the signal. The shutdown
	/// itself is posted to the UI thread, where the lifetime expects it, and from there the run ends through
	/// <see cref="OnExit"/> and <see cref="Dispose"/>, so the tool's stop action runs and the caller gets to
	/// flush its preferences. Only the first request posts anything: Ctrl+C pressed twice, or a signal
	/// arriving while the user is quitting, must not shut down a lifetime that is already shutting down.
	/// </remarks>
	/// <returns><see langword="true"/> when this call posted the shutdown, <see langword="false"/> when an earlier one had.</returns>
	internal bool RequestShutdown()
	{
		if (Interlocked.Exchange(ref shutdownRequested, 1) != 0)
		{
			return false;
		}

		Dispatcher.UIThread.Post(() => EndRun());
		return true;
	}

	private void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e) => Dispose();

	/// <summary>
	/// Runs one item's action and brings the menu back in line with it.
	/// </summary>
	/// <remarks>
	/// The enabled check here is the backstop rather than the guard that matters. A native menu item is
	/// greyed out at the last refresh, so the toolkit already refuses to raise <c>Click</c> for it - but
	/// "at the last refresh" is the gap: a tool's state can change between the paint and the click, and
	/// nothing repaints a menu the user is already looking at. <see cref="TrayMenuItem.IsEnabled"/> is
	/// the value that painting used, so this agrees with what the user saw rather than second-guessing
	/// it.
	/// <para>
	/// Internal for the same reason as <see cref="OnTrayIconClicked"/>: the native <c>Click</c> that
	/// reaches this cannot be raised from a test, since <see cref="NativeMenuItem"/> exposes the event
	/// and no way to fire it, so the backstop is exercised by calling it.
	/// </para>
	/// </remarks>
	/// <param name="item">The item to activate.</param>
	internal void Activate(TrayMenuItem item)
	{
		if (!item.IsEnabled)
		{
			return;
		}

		bool succeeded = menu.Activate(item);

		if (succeeded && item is TrayToggleItem toggle)
		{
			onToggled?.Invoke(toggle);
		}

		RefreshMenu();
	}

	private void ApplyDuration()
	{
		if (duration is not TimeSpan window)
		{
			return;
		}

		expiryTimer = new DispatcherTimer { Interval = window };
		expiryTimer.Tick += (_, _) => OnDurationExpired();

		expiryTimer.Start();
	}

	private void Shutdown()
	{
		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			desktop.Shutdown();
			return;
		}

		// Nothing else can end a tray-only run, so fall back to ending the dispatcher loop directly rather
		// than leaving a process with no way out.
		Dispatcher.UIThread.InvokeShutdown();
	}

	/// <summary>
	/// Escapes text for a native menu item, so it is shown exactly as written.
	/// </summary>
	/// <remarks>
	/// Both menu backends read a single underscore as an access-key marker and do not display it: the
	/// dbusmenu <c>label</c> on Linux, and the <c>AccessText</c> a <c>MenuItem</c> header is drawn with on
	/// Windows. A doubled underscore is shown as one. Every header here is text to show rather than a
	/// mnemonic - the tool's labels, its live status, and error lines that often name a path such as
	/// <c>my_tool/tray.json</c> - so every underscore is doubled. The tooltip is plain text and is not
	/// escaped.
	/// </remarks>
	/// <param name="header">The text to show.</param>
	/// <returns>The text with each underscore doubled.</returns>
	internal static string AsMenuText(string header) => header.Replace("_", "__", StringComparison.Ordinal);

	/// <summary>
	/// Gets the text the last refresh chose for the tray icon's tooltip.
	/// </summary>
	/// <remarks>
	/// Kept apart from the <see cref="TrayIcon"/> itself, which does not exist until Avalonia has started, so
	/// a test can see what a refresh would hand it.
	/// </remarks>
	internal string ToolTip { get; private set; } = string.Empty;

	private void RefreshMenu()
	{
		menu.Refresh();

		// The active state is read inside the refresh, before anything is built from the status line: a tool's
		// own ActiveWhen getter can throw, and the next Refresh clears RefreshError before the status line is
		// read again, so a failure recorded after the projection would never be shown.
		bool active = false;
		bool known = app.IsActive is not { } isActive || menu.TryRead(isActive, out active);
		if (!known)
		{
			// The status line reads LastError first, so this shows the failure without asking the tool's status
			// getter again.
			menu.RefreshStatusLine();
		}

		ToolTip = ToolTipFor(menu.StatusItem?.Header ?? menu.ErrorText, app.DisplayName, OperatingSystem.IsLinux());

		foreach ((TrayMenuItem model, NativeMenuItemSeparator native) in separators)
		{
			native.IsVisible = model.IsVisible;
		}

		foreach ((TrayMenuItem model, NativeMenuItem native) in entries)
		{
			native.Header = AsMenuText(model.Header);
			native.IsEnabled = model.IsEnabled;
			native.IsVisible = model.IsVisible;

			if (model is TrayToggleItem toggle)
			{
				native.IsChecked = toggle.IsChecked;
			}
		}

		if (trayIcon is not null)
		{
			// A tool whose active-state getter throws keeps the icon it had; the failure is in the status line.
			if (known && app.Icons is not null)
			{
				trayIcon.Icon = app.Icons.For(active);
			}

			trayIcon.ToolTipText = ToolTip;
		}
	}

	/// <summary>
	/// Chooses the text handed to <see cref="TrayIcon.ToolTipText"/>.
	/// </summary>
	/// <param name="status">
	/// The status line's current text, or for a tool with none the failure it would show, or
	/// <see langword="null"/> when there is neither.
	/// </param>
	/// <param name="displayName">The tool's display name.</param>
	/// <param name="isLinux">Whether the tray is a StatusNotifierItem.</param>
	/// <returns>The status on Windows and macOS, where it really is a tooltip; the display name on Linux.</returns>
	/// <remarks>
	/// On Linux, Avalonia's <c>DBusTrayIconImpl.SetToolTipText</c> sets the StatusNotifierItem's <c>Id</c> and
	/// <c>Title</c> to the text, and leaves its <c>ToolTip</c> empty. The specification asks for an <c>Id</c>
	/// that is consistent between sessions, and panels key per-item settings on it, so a status sentence there
	/// makes the tool a new application in each state. The status stays in the menu's status line.
	/// </remarks>
	internal static string ToolTipFor(string? status, string displayName, bool isLinux)
	{
		if (isLinux)
		{
			return displayName;
		}

		return status ?? displayName;
	}
}
