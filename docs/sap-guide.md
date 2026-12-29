# Search SAP GUI with XPath

`G4.Xpath.Sap` finds SAP GUI for Windows objects with XPath 3.1. It connects to SAP GUI by itself and returns native SAP GUI Scripting objects. It needs no driver and no adapter.

To try it without a SAP system, follow [Module 7 of the learning path](learning-path/07-search-sap.md).

## Install

Create a project that targets `net10.0-windows` and add the package.

```powershell
dotnet add package G4.Xpath.Sap
```

## Connect to SAP GUI

Log on in SAP GUI, then attach to it. Every result is a native SAP GUI Scripting object, so `dynamic` gives you all of its members.

```csharp
using System;

using G4.Xpath.Sap;

using var sap = SapGui.Attach();

dynamic save = sap.FindElement("//GuiButton[lower-case(@text) = 'save']");
save.Press();

Console.WriteLine($"{save.Type} {save.Id}");
```

| Method | Start of a search |
| --- | --- |
| `SapGui.Attach()` | The only open session |
| `SapGui.Attach("/app/con[0]/ses[1]")` | The session with this identifier |
| `SapGui.FromObject(source)` | A session, window or control that your program already has |

Use `FromObject` to continue from a result:

```csharp
using var button = SapGui.FromObject((object)save);
var fields = button.FindElements("../GuiTextField");
```

`Attach(sessionId, resolver)` and `FromObject(source, resolver)` also accept an `XPathResolver` with your own settings.

`Attach` raises `SapGuiException` when it cannot connect. Its `Error` property is one of these `SapGuiErrors` values:

| Error | What to do |
| --- | --- |
| `NotRunning` | Start SAP Logon as the same Windows user and integrity level as your program |
| `AccessDenied` | Run both programs with the same user and integrity level |
| `ScriptingDisabled` | Turn on scripting in the SAP GUI options, or ask your SAP administrator |
| `SessionNotFound` | Open a session, or correct the identifier |
| `SessionNotSelected` | Pass one of the identifiers in the message to `Attach` |

### Threads and COM objects

- Create and use `SapGui` on one thread, the one that owns the SAP GUI Scripting objects.
- A search releases every object that it reads. You never need to release those.
- Each result belongs to you and stays valid after `Dispose`. Call `Marshal.ReleaseComObject` on it when your program must control the time of the release. Otherwise .NET releases it later.
- An object that you pass to `FromObject` stays yours.
- When SAP GUI closes a control or a session, a call to it raises `COMException`.

> The automated tests use a SAP GUI simulator. The connection has not been tested with a real SAP system yet. [Issue #10](https://github.com/g4-api/g4-xpath/issues/10) tracks that test.

## Find elements

These members search from the start of the context.

| Member | Result |
| --- | --- |
| `FindElement(xpath)` | The first match, or `NoSuchElementException` |
| `FindElements(xpath)` | All matches, or an empty list |
| `TryFindElement(xpath, out element)` | True when there is a match |
| `Evaluate(xpath)` | Elements and values, such as `count(//GuiButton)` |
| `GetExecutionPlan(xpath)` | The strategy and the reason, without reading the tree |

An invalid locator raises `InvalidSelectorException`, and a blocked function raises `UnauthorizedAccessException`. Import `G4.Xpath.Core` for the exceptions and the modes.

## Element names and attributes

The element name is the SAP GUI Scripting type, such as `GuiButton` or `GuiCTextField`. An object whose type is not a valid XML name is a `GuiComponent`.

| Attribute | Source | Objects |
| --- | --- | --- |
| `id` | `Id`, always absolute | All |
| `type` | `Type` | All |
| `name` | `Name` | All |
| `text` | `Text` | All except sessions and password fields |
| `tooltip` | `Tooltip` | All except sessions |
| `changeable` | `Changeable` | All except sessions |
| `subType` | `SubType` | `GuiShell` only |

An attribute without a value is absent, so `[@tooltip]` selects objects with a tooltip and `[@text='']` never matches. The library never reads the text of a password field.

## Where a path starts

| Expression | From a session | From an element |
| --- | --- | --- |
| `/X` | The session itself, when it has type `X` | The element itself, when it has type `X` |
| `//X` | All objects of the session | The element and everything below it |
| `./X` | The session itself, when it has type `X` | The children of the element |
| `.//X` | All objects of the session | Everything below the element |
| `.` | Nothing | The element |
| `..` | Nothing | The parent, up to the session |

Paths that start with `/` stay inside the element in the default compatibility mode. In strict mode they start at the session. Set `Mode = XPathModes.Strict` in `XPathResolverOptions` to select it.

In compatibility mode, one expression cannot combine a path from the parent or a sibling with a path that starts with `/`. For example, `../GuiButton | //GuiLabel` raises `InvalidSelectorException`. Write `../GuiButton | .//GuiLabel` instead.

## Type conversions

Compatibility mode converts values as XPath 1.0 does. In `//GuiTextField[@text > 5]`, a field with the text `abc` does not match. Strict mode reports an error for that field.

## Write fast locators

Each call to SAP GUI crosses a process boundary, so fewer calls make a faster locator. The library selects one of three strategies.

| Strategy | Example | Calls to SAP GUI |
| --- | --- | --- |
| Native | `//GuiButton[@id='/app/con[0]/ses[0]/wnd[0]/usr/btnOK']` | One lookup by identifier |
| Direct | `/GuiSession/GuiMainWindow/GuiUserArea/GuiButton[2]` | Only the objects on the path |
| Full | `//GuiButton[contains(@text, 'Save')]` | All objects below the start, with `id`, `type` and the attributes that the locator uses |

- Use full paths or start at a window when you can. A path with `//` visits everything below its start.
- Name the attributes. `@*` reads all of them from every object.
- Use `../X` for a neighbor. It reads only the parent. Axes such as `following-sibling::` read the whole session.

Set `EnableDiagnostics = true` to read the strategy, the visited objects and the timings from `XPathSearch.Diagnostics`.

## Use your own adapter

`ISapElement` connects the library to another source of SAP GUI objects. Implement it when your program already wraps SAP GUI, or when it evaluates locators on another thread. This example uses late binding. Your program keeps ownership of the COM objects and must release them.

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

using G4.Xpath.Sap;

using Microsoft.CSharp.RuntimeBinder;

// Wraps one SAP GUI Scripting object for a search.
public sealed class SapElement(dynamic source, dynamic application) : ISapElement
{
    public string Id => source.Id;

    public string Type => source.Type;

    // The second argument asks SAP GUI to return null instead of an error.
    public ISapElement? FindById(string id)
    {
        var item = application.FindById(id, false);

        return item == null ? null : new SapElement(item, application);
    }

    // Controls such as buttons have no children.
    public IReadOnlyList<ISapElement> GetChildren()
    {
        if (!source.ContainerType)
        {
            return [];
        }

        // Copy the collection, because the search reads each list once.
        var children = new List<ISapElement>();
        var items = source.Children;
        for (var index = 0; index < items.Count; index++)
        {
            children.Add(new SapElement(items.ElementAt(index), application));
        }

        return children;
    }

    public ISapElement? GetParent()
    {
        return new SapElement(source.Parent, application);
    }

    // Return null for a property that the object does not have.
    public string? GetProperty(string name)
    {
        try
        {
            var value = ((object)source).GetType().InvokeMember(
                name,
                System.Reflection.BindingFlags.GetProperty,
                binder: null,
                target: source,
                args: null
            );

            return value is bool isSet
                ? (isSet ? "true" : "false")
                : Convert.ToString(value, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is COMException or MissingMemberException or RuntimeBinderException)
        {
            return null;
        }
    }
}
```

Start a search in a whole session with `GetSession`, or at one window or control with `GetElement`. Both have the same search members as `SapGui`.

```csharp
var resolver = new XPathResolver();
var session = resolver.GetSession(new SapElement(guiSession, guiApplication));

var save = session.FindElement("//GuiButton[lower-case(@text) = 'save']");
var fields = save.FindElements("../GuiTextField");
```

A result has the `Id` and `Type` of the object and your own `ISapElement` in `Element`.

## Keep SAP GUI responsive

`SapGui` runs a whole search on the calling thread. With your own adapter, you can move the evaluation to another thread. A search has two stages, and only the first one needs the thread of SAP GUI.

1. Call `ReadTree` on the thread that owns the objects. It copies the part of the tree that the expression needs.
2. Call `FindElements` or `Evaluate` on the returned `XPathSearch` from any thread. It does not call SAP GUI, so you can release the COM objects first.

```csharp
var search = resolver.ReadTree(new XPathQuery
{
    Element = new SapElement(guiSession, guiApplication),
    Expression = "//GuiButton[matches(@text, $pattern)]",
    Scope = XPathScopes.Document,
    Variables = new Dictionary<string, object> { ["pattern"] = "^Save" }
});

var matches = await Task.Run(search.FindElements);
```

`Scope` selects where the path starts. Use `XPathScopes.Document` for a session and `XPathScopes.Element` for an element, which is the default. A running evaluation cannot be stopped. `Timeout` and `CancellationToken` stop the first stage between two calls to SAP GUI.
