// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Test;

using System;
using System.Linq;
using ktsu.TrayApp.Menu;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Tests for the menu model: what it is made of, and what one refresh brings back in line.
/// </summary>
/// <remarks>
/// The model is free of Avalonia precisely so this can run on a build agent with no display, which is where
/// the state-refresh contract is worth pinning down: every visible property comes from a getter, so nothing
/// the application does behind the menu's back can leave it showing a stale tick.
/// </remarks>
[TestClass]
public class TrayMenuTests
{
	private static TrayMenu BuildMenu(Func<string>? status, params TrayMenuItem[] items) =>
		new("Demo", status, items);

	// The item constructors are internal, which is the whole reason this assembly is named in
	// InternalsVisibleTo: a menu can be assembled here without going near the builder or Avalonia.
	private static TrayToggleItem Toggle(string label, Func<bool> get, Action<bool> set, Func<bool>? enabled = null, string? persistAs = null) =>
		new(label, get, set, enabled, persistAs);

	[TestMethod]
	public void Constructor_AppendsASeparatorAndQuit()
	{
		TrayMenu menu = BuildMenu(status: null);
		TrayMenuItem[] visible = [.. menu.Items.Where(item => item.IsVisible)];

		Assert.AreEqual(2, visible.Length);
		Assert.IsInstanceOfType<TraySeparatorItem>(visible[0]);
		Assert.AreSame(menu.QuitItem, visible[1]);
		Assert.AreEqual("Quit Demo", menu.QuitItem.Header);
	}

	[TestMethod]
	public void Run_WithNoStatus_ShowsTheFailureInALineOfItsOwn()
	{
		TrayMenu menu = BuildMenu(status: null, new TrayCommandItem("Go", () => { }, getEnabled: null));
		menu.Refresh();

		Assert.IsFalse(menu.Items.Any(item => item is TrayStatusItem && item.IsVisible), "nothing has failed yet, so there is nothing to show");

		Assert.IsFalse(menu.Run(() => throw new InvalidOperationException("device busy")));

		TrayMenuItem[] visible = [.. menu.Items.Where(item => item.IsVisible)];
		Assert.IsInstanceOfType<TrayStatusItem>(visible[0]);
		Assert.AreEqual("Demo failed: device busy", visible[0].Header);
		Assert.IsFalse(visible[0].IsEnabled);
		Assert.IsInstanceOfType<TraySeparatorItem>(visible[1]);
		Assert.AreEqual("Go", visible[2].Header);
	}

	[TestMethod]
	public void Run_WithNoStatus_HidesTheFailureAgainAfterASuccess()
	{
		TrayMenu menu = BuildMenu(status: null);
		menu.SeedError("no inhibitor available");
		menu.Refresh();

		Assert.AreEqual("Demo failed: no inhibitor available", menu.Items.Single(item => item is TrayStatusItem && item.IsVisible).Header);

		Assert.IsTrue(menu.Run(() => { }));

		Assert.AreEqual(2, menu.Items.Count(item => item.IsVisible));
		Assert.IsFalse(menu.Items.Any(item => item is TrayStatusItem && item.IsVisible));
	}

	[TestMethod]
	public void Refresh_WithNoStatus_ShowsAFailedGetter()
	{
		TrayMenu menu = BuildMenu(status: null, Toggle("Keep awake", () => throw new InvalidOperationException("no inhibitor available"), _ => { }));
		menu.Refresh();

		Assert.AreEqual("Demo failed: no inhibitor available", menu.Items.Single(item => item is TrayStatusItem && item.IsVisible).Header);
		Assert.IsTrue(menu.Items.OfType<TraySeparatorItem>().All(separator => separator.IsVisible));
	}

	[TestMethod]
	public void Constructor_WithAStatus_PutsADisabledLineAtTheTop()
	{
		TrayMenu menu = BuildMenu(() => "holding");
		menu.Refresh();

		Assert.IsNotNull(menu.StatusItem);
		Assert.AreSame(menu.StatusItem, menu.Items[0]);
		Assert.AreEqual("holding", menu.StatusItem.Header);
		Assert.IsFalse(menu.StatusItem.IsEnabled);
	}

	[TestMethod]
	public void Refresh_ReadsEveryItemsStateBack()
	{
		bool on = false;
		bool available = true;

		TrayToggleItem toggle = Toggle("Switch", () => on, value => on = value, () => available);
		TrayMenu menu = BuildMenu(() => on ? "on" : "off", toggle);

		menu.Refresh();
		Assert.IsFalse(toggle.IsChecked);
		Assert.IsTrue(toggle.IsEnabled);
		Assert.AreEqual("off", menu.StatusItem!.Header);

		// Changed behind the menu's back, as a timer or a device event would.
		on = true;
		available = false;

		menu.Refresh();
		Assert.IsTrue(toggle.IsChecked);
		Assert.IsFalse(toggle.IsEnabled);
		Assert.AreEqual("on", menu.StatusItem.Header);
	}

	[TestMethod]
	public void Activate_FlipsAToggleAndRefreshes()
	{
		bool on = false;
		TrayToggleItem toggle = Toggle("Switch", () => on, value => on = value);
		TrayMenu menu = BuildMenu(status: null, toggle);

		Assert.IsTrue(menu.Activate(toggle));

		Assert.IsTrue(on);
		Assert.IsTrue(toggle.IsChecked);
		Assert.IsNull(menu.LastError);
	}

	[TestMethod]
	public void Activate_ReadsTheCurrentValueRatherThanTheLastPaintedOne()
	{
		bool on = false;
		TrayToggleItem toggle = Toggle("Switch", () => on, value => on = value);
		TrayMenu menu = BuildMenu(status: null, toggle);

		menu.Refresh();

		// Something else turned it on since the menu was painted; clicking has to turn it off.
		on = true;

		Assert.IsTrue(menu.Activate(toggle));
		Assert.IsFalse(on);
	}

	[TestMethod]
	public void Activate_WhenTheToolRefuses_KeepsTheMessageAndSurvivesTheRefresh()
	{
		bool on = false;
		TrayToggleItem toggle = Toggle("Switch", () => on, _ => throw new InvalidOperationException("no inhibitor here"));
		TrayMenu menu = BuildMenu(() => "idle", toggle);

		Assert.IsFalse(menu.Activate(toggle));

		// The refresh that Activate runs immediately afterwards would overwrite a message written straight
		// into the status item, which is why the menu keeps it in a field and composes the header from it.
		Assert.AreEqual("no inhibitor here", menu.LastError);
		Assert.AreEqual("Demo failed: no inhibitor here", menu.StatusItem!.Header);

		Assert.IsTrue(menu.Activate(menu.QuitItem));
		Assert.IsNull(menu.LastError);
		Assert.AreEqual("idle", menu.StatusItem.Header);
	}

	[TestMethod]
	public void SeedError_ShowsInTheStatusLineAndClearsOnTheNextSuccess()
	{
		TrayMenu menu = BuildMenu(() => "idle");

		// A refusal while restoring a remembered toggle happens before the menu exists, so the host seeds it.
		menu.SeedError("no inhibitor here");
		menu.Refresh();

		Assert.AreEqual("no inhibitor here", menu.LastError);
		Assert.AreEqual("Demo failed: no inhibitor here", menu.StatusItem!.Header);

		Assert.IsTrue(menu.Run(() => { }));
		Assert.IsNull(menu.LastError);
		Assert.AreEqual("idle", menu.StatusItem.Header);
	}

	[TestMethod]
	public void Activate_OnTheQuitItem_RaisesQuitRequested()
	{
		TrayMenu menu = BuildMenu(status: null);
		int quits = 0;
		menu.QuitRequested += (_, _) => quits++;

		Assert.IsTrue(menu.Activate(menu.QuitItem));
		Assert.AreEqual(1, quits);
	}

	[TestMethod]
	public void Activate_OnACommand_RunsIt()
	{
		int runs = 0;
		TrayCommandItem command = new("Do it", () => runs++, getEnabled: null);
		TrayMenu menu = BuildMenu(status: null, command);

		Assert.IsTrue(menu.Activate(command));
		Assert.AreEqual(1, runs);
	}

	[TestMethod]
	public void Run_WhenTheToolRefuses_RecordsItWithoutThrowing()
	{
		TrayMenu menu = BuildMenu(() => "idle");

		Assert.IsFalse(menu.Run(() => throw new InvalidOperationException("nope")));
		Assert.AreEqual("nope", menu.LastError);
	}

	[TestMethod]
	public void Items_KeepTheOrderTheToolRegisteredThemIn()
	{
		TrayMenu menu = BuildMenu(
			() => "idle",
			new TrayToggleItem("First", () => false, _ => { }, getEnabled: null, preferenceKey: null),
			new TraySeparatorItem(),
			new TrayCommandItem("Second", () => { }, getEnabled: null));

		string[] shapes = [.. menu.Items.Select(item => item.GetType().Name)];

		CollectionAssert.AreEqual(
			new[]
			{
				nameof(TrayStatusItem),
				nameof(TraySeparatorItem),
				nameof(TrayToggleItem),
				nameof(TraySeparatorItem),
				nameof(TrayCommandItem),
				nameof(TraySeparatorItem),
				nameof(TrayCommandItem),
			},
			shapes);
	}

	[TestMethod]
	public void Toggle_RemembersThePreferenceKeyItWasGiven()
	{
		TrayToggleItem toggle = Toggle("Switch", () => false, _ => { }, persistAs: "switch");
		Assert.AreEqual("switch", toggle.PreferenceKey);

		TrayToggleItem unsaved = Toggle("Switch", () => false, _ => { });
		Assert.IsNull(unsaved.PreferenceKey);
	}

	[TestMethod]
	public void Activate_WhenTheStatusGetterThrows_RecordsTheFailureInsteadOfThrowing()
	{
		int calls = 0;
		TrayMenu menu = BuildMenu(() => ++calls > 1 ? throw new System.IO.IOException("state file unreadable") : "holding");
		menu.Refresh();

		bool succeeded = menu.Activate(menu.QuitItem);

		Assert.IsTrue(succeeded, "The action itself ran, so the click succeeded.");
		Assert.AreEqual("state file unreadable", menu.LastError);
		Assert.AreEqual("Demo failed: state file unreadable", menu.StatusItem!.Header);
	}

	[TestMethod]
	public void Refresh_WhenAToggleGetterThrows_RecordsTheFailureAndRefreshesTheRest()
	{
		bool on = true;
		bool broken = false;
		bool second = false;

		TrayToggleItem flaky = Toggle("Flaky", () => broken ? throw new InvalidOperationException("device unplugged") : on, value => on = value);
		TrayToggleItem disabledByGetter = Toggle(
			"Enabled",
			() => true,
			_ => { },
			() =>
			{
				if (broken)
				{
					throw new InvalidOperationException("enabled unreadable");
				}

				return true;
			});
		TrayToggleItem other = Toggle("Other", () => second, value => second = value);
		TrayMenu menu = BuildMenu(() => "idle", flaky, disabledByGetter, other);
		menu.Refresh();

		broken = true;
		second = true;
		menu.Refresh();

		Assert.IsTrue(flaky.IsChecked, "A toggle whose getter throws keeps what it showed last.");
		Assert.IsTrue(other.IsChecked, "The items after the failing one still refresh.");
		Assert.AreEqual("enabled unreadable", menu.LastError);
		Assert.AreEqual("Demo failed: enabled unreadable", menu.StatusItem!.Header);
	}

	[TestMethod]
	public void Activate_WhenAToggleGetterThrowsInTheRefresh_DoesNotThrow()
	{
		bool on = false;
		bool broken = false;

		TrayToggleItem toggle = Toggle(
			"Switch",
			() => broken ? throw new InvalidOperationException("device unplugged") : on,
			value =>
			{
				on = value;
				broken = true;
			});
		TrayMenu menu = BuildMenu(status: null, toggle);
		menu.Refresh();

		bool succeeded = menu.Activate(toggle);

		Assert.IsTrue(succeeded);
		Assert.IsTrue(on);
		Assert.AreEqual("device unplugged", menu.LastError);
	}

	[TestMethod]
	public void Refresh_AfterTheStatusGetterRecovers_ShowsItsTextAgain()
	{
		int calls = 0;
		bool broken = true;
		TrayMenu menu = BuildMenu(() =>
		{
			calls++;
			return broken ? throw new InvalidOperationException("helper busy") : $"running {calls}";
		});

		menu.Refresh();
		Assert.AreEqual("Demo failed: helper busy", menu.StatusItem!.Header);

		// A getter failure belongs to the pass that saw it, so the next pass asks the tool again rather
		// than repeating the old message until someone clicks something
		broken = false;
		menu.Refresh();

		Assert.AreEqual(2, calls);
		Assert.IsNull(menu.LastError);
		Assert.AreEqual("running 2", menu.StatusItem.Header);
	}

	[TestMethod]
	public void Refresh_AfterAToggleGetterRecovers_ClearsTheFailureFromTheStatusLine()
	{
		bool broken = true;
		TrayToggleItem flaky = Toggle("Flaky", () => broken ? throw new InvalidOperationException("device unplugged") : true, _ => { });
		TrayMenu menu = BuildMenu(() => "idle", flaky);

		menu.Refresh();
		Assert.AreEqual("Demo failed: device unplugged", menu.StatusItem!.Header);

		broken = false;
		menu.Refresh();

		Assert.IsNull(menu.LastError);
		Assert.AreEqual("idle", menu.StatusItem.Header);
		Assert.IsTrue(flaky.IsChecked);
	}

	[TestMethod]
	public void Refresh_WhenAGetterThrowsAgain_KeepsShowingTheFailure()
	{
		TrayToggleItem broken = Toggle("Broken", () => throw new InvalidOperationException("device unplugged"), _ => { });
		TrayMenu menu = BuildMenu(() => "idle", broken);

		menu.Refresh();
		menu.Refresh();

		Assert.AreEqual("device unplugged", menu.LastError);
		Assert.AreEqual("Demo failed: device unplugged", menu.StatusItem!.Header);
	}

	[TestMethod]
	public void Refresh_DoesNotClearAFailedAction()
	{
		TrayCommandItem refuses = new("Refuse", () => throw new InvalidOperationException("no inhibitor here"), getEnabled: null);
		TrayMenu menu = BuildMenu(() => "idle", refuses);

		Assert.IsFalse(menu.Activate(refuses));
		menu.Refresh();
		menu.Refresh();

		// Only the next successful action clears a failed one, because a refresh shows nothing about
		// whether the action would work now
		Assert.AreEqual("no inhibitor here", menu.LastError);
		Assert.AreEqual("Demo failed: no inhibitor here", menu.StatusItem!.Header);
	}

	[TestMethod]
	public void Run_AfterASuccessfulActionWithAGetterStillFailing_ShowsTheGetterFailure()
	{
		TrayToggleItem broken = Toggle("Broken", () => throw new InvalidOperationException("device unplugged"), _ => { });
		TrayMenu menu = BuildMenu(() => "idle", broken);
		menu.SeedError("no inhibitor here");

		Assert.IsTrue(menu.Run(() => { }));

		Assert.AreEqual("device unplugged", menu.LastError);
		Assert.AreEqual("Demo failed: device unplugged", menu.StatusItem!.Header);
	}

	[TestMethod]
	public void TryRead_WhenTheGetterReturns_GivesItsValueAndLeavesNoError()
	{
		TrayMenu menu = BuildMenu(() => "idle");

		bool read = menu.TryRead(() => true, out bool value);

		Assert.IsTrue(read);
		Assert.IsTrue(value);
		Assert.IsNull(menu.LastError);
	}

	[TestMethod]
	public void TryRead_WhenTheGetterThrows_RecordsTheFailure()
	{
		TrayMenu menu = BuildMenu(() => "idle");

		bool read = menu.TryRead(() => throw new InvalidOperationException("device unplugged"), out bool value);

		Assert.IsFalse(read);
		Assert.IsFalse(value);
		Assert.AreEqual("device unplugged", menu.LastError);
	}
}
