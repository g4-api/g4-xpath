# G4.Xpath.Sap

Find SAP GUI for Windows objects with XPath 3.1. The package connects to SAP GUI by itself and returns native SAP GUI Scripting objects. It needs no driver, no adapter and no SAP type library. It uses SaxonCS-HE for XPath evaluation.

The [SAP guide](https://github.com/g4-api/g4-xpath/blob/main/docs/sap-guide.md) explains sessions, errors and COM objects.

## Find an element

Use a project that targets `net10.0-windows`, and log on in SAP GUI first.

```csharp
using System;

using G4.Xpath.Sap;

// Attach to the only open session. Pass an identifier when several sessions are open.
using var sap = SapGui.Attach();

// The result is the native object, so all SAP GUI Scripting members work.
dynamic save = sap.FindElement("//GuiButton[lower-case(@text) = 'save']");
save.Press();

Console.WriteLine($"{save.Type} {save.Id}");
```

When your program already has a session, window or control, use `SapGui.FromObject(source)`.

Element names are SAP GUI Scripting types. The attributes are `id`, `type`, `name`, `text`, `tooltip`, `changeable` and `subType`. The text of a password field is never read.

## Use your own adapter

A program that already wraps SAP GUI can implement the small `ISapElement` interface instead. It can then evaluate a locator without blocking SAP GUI.

`ReadTree` copies the part of the tree that a locator needs. Call it on the thread that owns the SAP GUI Scripting objects. Evaluate the returned search on any thread. In this example, `sapSession` is your `ISapElement` for a `GuiSession` object.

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
