# Search Java Swing with XPath

`G4.Xpath.Swing` finds Java Swing controls with XPath 3.1. Your program reads the control tree, for example with an agent inside the Java application, and passes it through `ISwingElement`. The package targets `net10.0`. The Swing Driver Server uses it for every `xpath` locator.

## Install

```powershell
dotnet add package G4.Xpath.Swing
```

## Connect your tree

Implement `ISwingElement` over the copy of the tree in your program. The library never calls the Java application.

```csharp
using System.Collections.Generic;

using G4.Xpath.Swing;

// Holds one control of the copied tree.
public sealed class SwingElement(
    string type,
    Dictionary<string, string> attributes,
    params SwingElement[] children
) : ISwingElement
{
    public string Type => type;

    public IEnumerable<KeyValuePair<string, string>> GetAttributes()
    {
        return attributes;
    }

    // Return the same instances on every call, because a search compares them.
    public IReadOnlyList<ISwingElement> GetChildren()
    {
        return children;
    }
}
```

## Search the application

Use the scope `Document` to search every open window. The element `Application` surrounds the windows. It is not a control and is never a match.

```csharp
var resolver = new XPathResolver();
var locator = resolver.GetLocator("//JButton[matches(@text, '^Save')]", XPathScopes.Document);
var buttons = locator.FindElements(windows);
```

Keep one resolver for the whole program. It stores compiled locators, and several threads can use it.

## Search from an element

Use the scope `Element` to start at one control. `IsTreeRequired` tells you whether the locator can leave the control. When it is false, pass an empty list and read only the control.

```csharp
var locator = resolver.GetLocator("../JTextField", XPathScopes.Element);
var fields = locator.FindElements(button, locator.IsTreeRequired ? windows : []);
```

When it is true, `windows` must contain the same instance as `button`.

| Locator | Result from an element |
| --- | --- |
| `./JButton` or `JButton` | Its children |
| `.//JButton` or `//JButton` | All controls inside it |
| `..` | Its parent |
| `following-sibling::*` | The controls after it with the same parent |
| `.` | The element itself |

An absolute path stays inside the element. A locator that combines one with a parent or sibling step, such as `../JTable | //JButton`, is refused. Start every path with `.` instead.

## Errors

| Exception | Cause |
| --- | --- |
| `InvalidSelectorException` | The locator has a syntax error, or it selects values such as `count(//JButton)` |
| `UnauthorizedAccessException` | The locator uses a blocked function, such as `doc()` |
| `ArgumentException` | The scope is unknown, or the windows do not contain the element |
| `InvalidOperationException` | The call does not match the scope of the locator |

Import `G4.Xpath.Core` for `InvalidSelectorException`.
