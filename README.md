# G4 XPath

[![G4.Xpath.Uia version](https://img.shields.io/nuget/v/G4.Xpath.Uia?logo=nuget&label=G4.Xpath.Uia)](https://www.nuget.org/packages/G4.Xpath.Uia)
[![G4.Xpath.Sap version](https://img.shields.io/nuget/v/G4.Xpath.Sap?logo=nuget&label=G4.Xpath.Sap)](https://www.nuget.org/packages/G4.Xpath.Sap)
[![G4.Xpath.Swing version](https://img.shields.io/nuget/v/G4.Xpath.Swing?logo=nuget&label=G4.Xpath.Swing)](https://www.nuget.org/packages/G4.Xpath.Swing)
[![Build status](https://img.shields.io/github/actions/workflow/status/g4-api/g4-xpath/release-pipeline.yml?branch=main&logo=github&label=build)](https://github.com/g4-api/g4-xpath/actions/workflows/release-pipeline.yml)
[![License](https://img.shields.io/github/license/g4-api/g4-xpath?label=license)](LICENSE)

Search live user interfaces with XPath 3.1. The .NET 10 packages have one release version and share one engine.

| Package | Use |
| --- | --- |
| [G4.Xpath.Uia](https://www.nuget.org/packages/G4.Xpath.Uia) | Windows applications through UI Automation (UIA) |
| [G4.Xpath.Sap](https://www.nuget.org/packages/G4.Xpath.Sap) | SAP GUI for Windows through SAP GUI Scripting |
| [G4.Xpath.Swing](https://www.nuget.org/packages/G4.Xpath.Swing) | Java Swing applications through a copied control tree |
| [G4.Xpath.Core](https://www.nuget.org/packages/G4.Xpath.Core) | The shared engine, installed with each of them |

For SAP GUI, follow the [SAP guide](docs/sap-guide.md). For Java Swing, follow the [Swing guide](docs/swing-guide.md). The rest of this page covers UI Automation.

The UI Automation library adds XPath methods directly to `IUIAutomation` and `IUIAutomationElement` through C# extensions. The console supports interactive queries and execution diagnostics.

**New to G4 XPath?** Follow the [seven-module learning path](docs/learning-path/README.md) to find the right **Save** button in a two-row Windows form, run a C# example, compare query strategies and search a SAP GUI tree. Each step includes a screenshot and an expected result.

## Highlights

- **Full XPath 3.1:** use every axis, functions, maps, arrays and variables on live controls.
- **Native results:** each match is an `IUIAutomationElement`, ready for UIA patterns and further searches.
- **Fast desktop paths:** a path such as `/Desktop/Window[@Name='App']//Button[@Name='Save']/..` opens only the matching window.
- **Two modes:** keep existing UiaDriverServer locators with the default mode, or choose standard XPath scope.

## Install

Use a Windows project targeting `net10.0-windows`. The package includes the UI Automation COM interop assembly and restores SaxonCS-HE as a dependency.

```powershell
dotnet add package G4.Xpath.Uia
```

## Build and run

1. Use Windows with an interactive desktop, the .NET 10 SDK and Windows Desktop runtime.
2. Build and test from the solution directory.

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release --no-build
```

3. Open Notepad and run a query.

```powershell
dotnet run -c Release --project src/G4.Xpath.Uia.Console -- --process notepad --xpath "//Button"
dotnet run -c Release --project src/G4.Xpath.Uia.Console -- --process notepad --xpath "count(//Button)" --evaluate
dotnet run -c Release --project src/G4.Xpath.Uia.Console -- --process notepad --xpath "//Button[last()]" --explain
```

Omit `--xpath` for an interactive session. A blank line exits. Use `--full` to disable planner shortcuts, `--strict` for standard XPath scope, or `--view Raw`, `--view Control` or `--view Content` for an explicit view. Omitting the process selects the desktop. Prefer a window root or a path that starts with `/Desktop/Window[@Name='...']` to avoid expensive system-wide searches.

## Use the library

Open the two-row window from [Module 1](docs/learning-path/01-build-and-launch.md). Run this example in a separate console application.

```csharp
using System;
using System.Linq;

using G4.Xpath.Uia;

using UIAutomationClient;

// Start at the desktop and locate a top-level window by its accessible name.
var automation = new CUIAutomation8();
var window = automation.FindByXpath("/Window[@Name='XPath fixture']");
var row = window.FindByXpath("//Group[@Name='Row 1']");
var save = row.FindByXpath("//Button[@Name='Save']");

// The same controls support parent navigation and an explicit desktop redirect.
Console.WriteLine(save.CurrentAutomationId);
Console.WriteLine(save.FindByXpath("..").CurrentName);
Console.WriteLine(row.FindAllByXpath("//Button").Count);
Console.WriteLine(window.EvaluateXpath("count(//Button)").Single());
var desktop = save.FindByXpath("/Desktop");
```

The output is `save1`, `Row 1`, `2` and `4`. Each result is an `IUIAutomationElement`. You can read native properties, use UIA patterns or continue the search. Use `TryFindByXpath` for an optional match.

A leading `/Desktop` starts a fresh search at the automation root, even from a closed window. Prefer `/Window` for desktop child windows in compatibility mode and `/Desktop/Window` in either mode. See [scope rules](docs/compatibility.md) and [return types](docs/xpath-reference.md).

## Configure searches

The first search creates a driver-compatible resolver automatically. To configure a client, call `NewResolver` before locating controls. An explicit resolver overrides one search and follows newly returned references.

```csharp
var resolver = automation.NewResolver(new XPathResolverOptions { EnableDiagnostics = true });
var strict = new XPathResolver(automation, new XPathResolverOptions { Mode = XPathModes.Strict });
var group = automation.FindByXpath("/Desktop/Window[@Name='XPath fixture']//Group");

Console.WriteLine(group.FindAllByXpath("//Button", strict).Count);
Console.WriteLine(group.FindAllByXpath("//Button").Count);
```

The two-row fixture prints `4` and then `2`. Import `G4.Xpath.Core` for `XPathModes`, which all G4 XPath libraries share. The override leaves the group’s own settings unchanged.

UIA does not expose the creating client on a native element. For a window obtained through `ElementFromHandle` or `FindFirst`, use `automation.AttachResolver(window)` to share the client’s settings. Otherwise an unassociated control gets its own default. A managed reference keeps its existing resolver when a search returns it again.

## Guides

| Topic | Guide |
| --- | --- |
| Planning and resource limits | [Architecture](docs/architecture.md) |
| Expressions and results | [XPath reference](docs/xpath-reference.md) |
| Pattern properties such as `@Legacy.Name` | [Property aliases](docs/property-aliases.md) |
| SAP GUI connection, attributes and scope | [SAP guide](docs/sap-guide.md) |
| Java Swing adapter and scope | [Swing guide](docs/swing-guide.md) |
| Tree views and aliases | [Compatibility](docs/compatibility.md) |
| Integration, upgrades and licenses | [Migration](docs/migration.md) |
| Timings and correctness | [Performance](docs/performance.md) |
| 105 live XPath examples with expected results | [Live cases](docs/live-cases.md) |
| Test coverage | [Validation](docs/validation.md) |
