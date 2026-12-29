# G4.Xpath.Core

This package is the shared engine of the G4 XPath libraries. It evaluates XPath 3.1 with SaxonCS-HE and has no reference to UI Automation, SAP GUI or Java.

You do not need to install it. Install the library for your application, and NuGet adds this package.

| Application | Package |
| --- | --- |
| Windows applications through UI Automation | [G4.Xpath.Uia](https://www.nuget.org/packages/G4.Xpath.Uia) |
| SAP GUI for Windows | [G4.Xpath.Sap](https://www.nuget.org/packages/G4.Xpath.Sap) |
| Java Swing applications | [G4.Xpath.Swing](https://www.nuget.org/packages/G4.Xpath.Swing) |

## Shared types

Import `G4.Xpath.Core` to use these types in your code.

| Type | Use |
| --- | --- |
| `XPathModes` | Names the compatibility and strict modes |
| `XPathOptions` | Holds the settings that every library shares |
| `XPathDiagnostics` | Reports the strategy, counters and timings of one search |
| `IXPathSearchContext<TElement>` | Defines the search methods of every library |
| `InvalidSelectorException` | Reports an invalid XPath or a locator that selects values |
| `NoSuchElementException` | Reports a search without a match |
| `StaleElementReferenceException` | Reports an element that no longer exists |

## Versions

All G4 XPath packages of one release have the same version. Use the same version of each package.
