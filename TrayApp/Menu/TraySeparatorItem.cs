// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Menu;

using System;

/// <summary>
/// A horizontal rule between groups of menu entries.
/// </summary>
public sealed class TraySeparatorItem : TrayMenuItem
{
	private readonly Func<bool>? isVisible;

	/// <summary>
	/// Initializes a new instance of the <see cref="TraySeparatorItem"/> class.
	/// </summary>
	public TraySeparatorItem()
		: this(isVisible: null)
	{
	}

	internal TraySeparatorItem(Func<bool>? isVisible)
	{
		this.isVisible = isVisible;
		IsEnabled = false;
		IsVisible = isVisible?.Invoke() ?? true;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A separator shows nothing and reads nothing of the tool's; one that belongs to a hidden line hides with it.
	/// </remarks>
	public override void Refresh() => IsVisible = isVisible?.Invoke() ?? true;
}
