// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.TrayApp.Test;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

/// <summary>
/// Tests that the Avalonia packages the library ships are always from one Avalonia release.
/// </summary>
/// <remarks>
/// Avalonia's platform backends use internal APIs of Avalonia.Base, so a package carrying Avalonia.Base
/// from one release and Avalonia.X11 from another can fail at run time on only some platforms (#77).
/// </remarks>
[TestClass]
public class DependencyAlignmentTests
{
	[TestMethod]
	public void AvaloniaPackages_ArePinnedToOneVersion()
	{
		XDocument packages = XDocument.Load(Path.Join(RepositoryRoot(), "Directory.Packages.props"));
		List<(string Name, string Version)> avalonia =
		[
			.. packages.Descendants("PackageVersion")
				.Select(p => (Name: (string?)p.Attribute("Include") ?? string.Empty, Version: (string?)p.Attribute("Version") ?? string.Empty))
				.Where(p => p.Name.StartsWith("Avalonia", StringComparison.Ordinal)),
		];

		Assert.IsNotEmpty(avalonia);
		string[] versions = [.. avalonia.Select(p => p.Version).Distinct()];
		Assert.HasCount(1, versions, $"Avalonia packages are pinned to different versions: {string.Join(", ", avalonia.Select(p => $"{p.Name} {p.Version}"))}");
	}

	[TestMethod]
	public void Dependabot_BumpsEveryAvaloniaPackageInOnePullRequest()
	{
		string[] lines = File.ReadAllLines(Path.Join(RepositoryRoot(), ".github", "dependabot.yml"));

		// A group pattern line, e.g. `        - "Avalonia*"`. Without it Dependabot opens one PR per
		// package, and they merge (or close) independently.
		bool grouped = lines
			.Select(line => line.Trim())
			.Any(line => line is "- \"Avalonia*\"" or "- 'Avalonia*'" or "- Avalonia*");

		Assert.IsTrue(grouped, "dependabot.yml has no group with the pattern \"Avalonia*\".");
	}

	private static string RepositoryRoot()
	{
		for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (File.Exists(Path.Join(directory.FullName, "Directory.Packages.props")))
			{
				return directory.FullName;
			}
		}

		throw new InvalidOperationException($"No Directory.Packages.props above {AppContext.BaseDirectory}.");
	}
}
