// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Menu;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

/// <summary>
/// The whole tray menu: the tool's own entries, a status line above them, and a quit entry below.
/// </summary>
/// <remarks>
/// Quit is appended here rather than left to each tool, because a tray-only process with no quit entry is a
/// process a user cannot stop without a task manager.
/// </remarks>
public sealed class TrayMenu
{
	private readonly string displayName;

	// A failed getter belongs to the refresh that saw it, and the next one starts over, so a getter that
	// recovers takes its failure off the status line with it. A failed action is ActionError's, kept until the
	// next successful action, since a refresh shows nothing about whether the action would work now.
	private string? RefreshError { get; set; }

	/// <summary>
	/// Initializes a new instance of the <see cref="TrayMenu"/> class.
	/// </summary>
	/// <param name="displayName">The tool's name, used in the quit entry and in failure messages.</param>
	/// <param name="status">
	/// Describes what the tool is doing, for the disabled line at the top of the menu, or
	/// <see langword="null"/> for a menu with no status line.
	/// </param>
	/// <param name="items">The tool's own entries, in the order they should appear.</param>
	/// <exception cref="ArgumentNullException"><paramref name="displayName"/> or <paramref name="items"/> is <see langword="null"/>.</exception>
	public TrayMenu(string displayName, Func<string>? status, IEnumerable<TrayMenuItem> items)
	{
		Ensure.NotNull(displayName);
		Ensure.NotNull(items);

		this.displayName = displayName;

		List<TrayMenuItem> all = [];

		if (status is not null)
		{
			StatusItem = new TrayStatusItem(() => ErrorText ?? status());
			all.Add(StatusItem);
			all.Add(new TraySeparatorItem());
		}
		else
		{
			// A tool with nothing to say about itself still has failures to report, and a tray user usually has
			// no terminal to read standard error in. The line is hidden until there is a failure to show.
			ErrorItem = new TrayStatusItem(() => ErrorText ?? string.Empty, () => LastError is not null);
			ErrorSeparator = new TraySeparatorItem(() => LastError is not null);
			all.Add(ErrorItem);
			all.Add(ErrorSeparator);
		}

		all.AddRange(items);

		QuitItem = new TrayCommandItem($"Quit {displayName}", () => QuitRequested?.Invoke(this, EventArgs.Empty), getEnabled: null);
		all.Add(new TraySeparatorItem());
		all.Add(QuitItem);

		Items = new ReadOnlyCollection<TrayMenuItem>(all);
	}

	/// <summary>
	/// Raised when the quit entry is clicked.
	/// </summary>
	/// <remarks>
	/// The menu model knows nothing about how the process ends, so ending it is the host's job.
	/// </remarks>
	public event EventHandler? QuitRequested;

	/// <summary>
	/// Gets every entry in the menu, including the status line, the separators, and quit.
	/// </summary>
	public IReadOnlyList<TrayMenuItem> Items { get; }

	/// <summary>
	/// Gets the disabled line at the top of the menu, or <see langword="null"/> when the menu has none.
	/// </summary>
	public TrayStatusItem? StatusItem { get; }

	/// <summary>
	/// Gets the line at the top of a menu with no status line that shows <see cref="LastError"/>, hidden while
	/// there is no failure, or <see langword="null"/> when the menu has a status line to show it in.
	/// </summary>
	internal TrayStatusItem? ErrorItem { get; }

	/// <summary>
	/// Gets the separator under <see cref="ErrorItem"/>, hidden with it.
	/// </summary>
	internal TraySeparatorItem? ErrorSeparator { get; }

	/// <summary>
	/// Gets the failure as the menu shows it, naming the tool, or <see langword="null"/> when there is none.
	/// </summary>
	internal string? ErrorText => LastError is null ? null : $"{displayName} failed: {LastError}";

	/// <summary>
	/// Gets the quit entry.
	/// </summary>
	public TrayCommandItem QuitItem { get; }

	/// <summary>
	/// Gets the message from the last action that failed, or else from a getter that failed in the latest
	/// refresh, or <see langword="null"/> when there is neither.
	/// </summary>
	/// <remarks>
	/// Kept here rather than written straight into the status item, because <see cref="Activate"/> refreshes
	/// the menu immediately afterwards and that refresh would overwrite anything written directly. A failed
	/// action is kept until the next successful action; a failed getter only until the next refresh in which
	/// every getter returns.
	/// </remarks>
	public string? LastError => ActionError ?? RefreshError;

	/// <summary>
	/// Gets the message from the last action that failed, or <see langword="null"/> when the last action
	/// succeeded, leaving out getter failures.
	/// </summary>
	internal string? ActionError { get; private set; }

	/// <summary>
	/// Records a failure that happened before the menu existed.
	/// </summary>
	/// <param name="message">The message, or <see langword="null"/> to clear it.</param>
	/// <remarks>
	/// Restoring a remembered toggle runs the tool's setter before there is a menu to fail into, and the
	/// next successful action clears this the same way it clears a failed click.
	/// </remarks>
	internal void SeedError(string? message) => ActionError = message;

	/// <summary>
	/// Re-reads every item's state from the tool.
	/// </summary>
	/// <remarks>
	/// The getters belong to the tool as much as its actions do, and a refresh runs from the same places a
	/// click does - straight after one, and from a <c>RefreshOn</c> post with no click at all - so a getter
	/// that throws is handled the way a failed action is: recorded in <see cref="LastError"/>, written to
	/// standard error, and shown in the status line. An item whose getter throws keeps what it showed last,
	/// and the rest of the menu still refreshes. Unlike a failed action, a failed getter is shown only until a
	/// refresh in which every getter returns.
	/// </remarks>
	public void Refresh()
	{
		// Start over, so the status getter is asked again and a getter that has recovered clears its failure
		RefreshError = null;
		string? failure = null;

		foreach (TrayMenuItem item in Items)
		{
			failure = TryRead(item.Refresh) ?? failure;
		}

		if (failure is not null)
		{
			RecordRefreshFailure(failure);

			// The status line was read before the failure was known, and reads LastError first, so this pass
			// shows the failure without calling the tool's status getter again.
			RefreshStatusLine();
		}
	}

	/// <summary>
	/// Re-reads the lines that show <see cref="LastError"/>, after a failure the last refresh did not know of.
	/// </summary>
	/// <remarks>
	/// The status line reads <see cref="LastError"/> before the tool's status getter, so this shows a failure
	/// without asking the tool again.
	/// </remarks>
	internal void RefreshStatusLine()
	{
		StatusItem?.Refresh();
		ErrorItem?.Refresh();
		ErrorSeparator?.Refresh();
	}

	/// <summary>
	/// Reads one of the tool's getters outside a refresh, under the same failure handling.
	/// </summary>
	/// <param name="read">The getter to call.</param>
	/// <param name="value">The getter's value, or <see langword="false"/> when it threw.</param>
	/// <returns><see langword="true"/> when the getter returned; <see langword="false"/> when it threw and the failure was recorded.</returns>
	/// <remarks>
	/// The host reads the tool's active state for the tray icon after the menu has refreshed, and that read
	/// can fail the same way any other getter can.
	/// </remarks>
	internal bool TryRead(Func<bool> read, out bool value)
	{
		bool result = false;
		string? failure = TryRead(() => result = read());
		value = result;

		if (failure is null)
		{
			return true;
		}

		RecordRefreshFailure(failure);
		return false;
	}

	[SuppressMessage(
		"Design",
		"CA1031:Do not catch general exception types",
		Justification = "The getter belongs to the consuming tool, so there is no exception type to filter on beyond the fatal ones FatalError excludes, and letting one escape a refresh takes down a process the user asked to keep running.")]
	private static string? TryRead(Action read)
	{
		try
		{
			read();
			return null;
		}
		catch (Exception ex) when (FatalError.IsNotFatal(ex))
		{
			return ex.Message;
		}
	}

	private void RecordActionFailure(string message)
	{
		ActionError = message;
		Console.Error.WriteLine($"{displayName}: {message}");
	}

	private void RecordRefreshFailure(string message)
	{
		RefreshError = message;
		Console.Error.WriteLine($"{displayName}: {message}");
	}

	/// <summary>
	/// Clicks an item, records any failure, and refreshes the menu.
	/// </summary>
	/// <param name="item">The item to activate.</param>
	/// <returns><see langword="true"/> when the item's action completed without throwing.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
	/// <remarks>
	/// A refusal by the tool - a device that went away, a permission that was revoked - is not the menu's to
	/// interpret, and there is nowhere for it to go from a click handler: an exception out of one takes the
	/// tray icon down with it. It is written to standard error for anyone who started the tool from a
	/// terminal, and shown in the status line for everyone else - in a line of its own at the top of the menu
	/// when the tool has no status line.
	/// </remarks>
	public bool Activate(TrayMenuItem item)
	{
		Ensure.NotNull(item);

		return Run(() =>
		{
			switch (item)
			{
				case TrayToggleItem toggle:
					toggle.Toggle();
					break;

				case TrayCommandItem command:
					command.Invoke();
					break;

				default:
					break;
			}
		});
	}

	/// <summary>
	/// Runs one of the tool's actions under the same failure handling as a click, and refreshes the menu.
	/// </summary>
	/// <param name="action">The action to run.</param>
	/// <returns>
	/// <see langword="true"/> when the action completed without throwing. A getter that throws in the refresh
	/// afterwards is recorded in <see cref="LastError"/> but does not change this, because the action itself
	/// still happened.
	/// </returns>
	/// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
	/// <remarks>
	/// The host uses this for the work that is not a click but fails the same way and has the same nowhere to
	/// report it: the tool's start action, and restoring a remembered toggle.
	/// </remarks>
	[SuppressMessage(
		"Design",
		"CA1031:Do not catch general exception types",
		Justification = "The action belongs to the consuming tool, so there is no exception type to filter on beyond the fatal ones FatalError excludes, and letting one escape a tray click handler takes down a process the user asked to keep running.")]
	public bool Run(Action action)
	{
		Ensure.NotNull(action);

		bool succeeded = true;

		try
		{
			action();
			ActionError = null;
		}
		catch (Exception ex) when (FatalError.IsNotFatal(ex))
		{
			RecordActionFailure(ex.Message);
			succeeded = false;
		}

		Refresh();
		return succeeded;
	}
}
