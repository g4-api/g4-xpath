# G4.Xpath.Swing

Find Java Swing controls with XPath 3.1. The package targets `net10.0` and uses SaxonCS-HE for XPath evaluation. It has no reference to Java. Your program reads the control tree and passes it through the small `ISwingElement` interface.

The [Swing guide](https://github.com/g4-api/g4-xpath/blob/main/docs/swing-guide.md) has a complete example of the interface.

## Find controls

In this example, `windows` is the list of open windows as `ISwingElement` objects.

```csharp
using System;

using G4.Xpath.Swing;

var resolver = new XPathResolver();
var locator = resolver.GetLocator("//JButton[lower-case(@text) = 'save']", XPathScopes.Document);

foreach (var element in locator.FindElements(windows))
{
    Console.WriteLine(element.Type);
}
```

A search works on your copy of the tree, so it can run on any thread and never blocks the application.

## Compatibility

XPath 1.0 locators select the same controls. Functions that read files, web addresses or environment variables are blocked.
