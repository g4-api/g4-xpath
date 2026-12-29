# G4.Xpath.Sap

Find SAP GUI for Windows objects with XPath 3.1. The package targets `net10.0` and uses SaxonCS-HE for XPath evaluation. It has no reference to SAP GUI. Your program connects its SAP GUI Scripting objects through the small `ISapElement` interface.

The [SAP guide](https://github.com/g4-api/g4-xpath/blob/main/docs/sap-guide.md) has a complete example of the interface.

## Find an element

In this example, `sapSession` is your `ISapElement` for a `GuiSession` object.

```csharp
using System;

using G4.Xpath.Sap;

var session = new XPathResolver().GetSession(sapSession);

// Search the whole session, then start at the located element.
var save = session.FindElement("//GuiButton[lower-case(@text) = 'save']");
var fields = save.FindElements("../GuiTextField");

Console.WriteLine($"{save.Type} {save.Id}: {fields.Count}");
```

Element names are SAP GUI Scripting types. The attributes are `id`, `type`, `name`, `text`, `tooltip`, `changeable` and `subType`. The text of a password field is never read.

## Search without blocking SAP GUI

`ReadTree` copies the part of the tree that a locator needs. Call it on the thread that owns the SAP GUI Scripting objects. Evaluate the returned search on any thread.

```csharp
var search = resolver.ReadTree(new XPathQuery
{
    Element = sapSession,
    Expression = "//GuiButton[matches(@text, '^Save')]",
    Scope = XPathScopes.Document
});

var matches = await Task.Run(search.FindElements);
```

## Compatibility

XPath 1.0 locators for the SAP Driver Server select the same elements. From an element, `./GuiButton` selects its children and `..` selects its parent.
