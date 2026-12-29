# Module 7: Search a SAP GUI tree

[⬅ Back to overview](README.md) · [⬅ Module 6](06-test-and-measure.md)

⏱️ **About 10 minutes**

In this module, you will:

- Open a SAP GUI practice tree without a SAP system.
- Find a button by the field next to it.
- Start a search from an element that you already found.

---

## Step 1: Create the practice program

With SAP GUI open, a program needs only a few lines. It attaches to the session and receives native SAP objects:

```csharp
using var sap = SapGui.Attach();

dynamic save = sap.FindElement("//GuiButton[@text='Save']");
save.Press();
```

This module doesn’t need SAP GUI. `G4.Xpath.Sap` can also search any tree that implements its small `ISapElement` interface. The repository’s tests have such a tree in memory, and you’ll practice on it.

Run these commands from the solution root. They create a new temporary folder and leave the solution unchanged.

```powershell
$sap = Join-Path $env:TEMP ("SapXpathGuide-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $sap
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$PWD\src\G4.Xpath.Sap\G4.Xpath.Sap.csproj" />
    <Compile Include="$PWD\tests\G4.Xpath.Sap.UnitTests\FakeSapElement.cs" />
  </ItemGroup>
</Project>
"@ | Set-Content -Encoding utf8 (Join-Path $sap 'Guide.csproj')
New-Item -ItemType File -Path (Join-Path $sap 'Program.cs')
notepad.exe (Join-Path $sap 'Program.cs')
```

Paste this program into **Program.cs**, save it and return to PowerShell. It takes the expression as its first argument.

```csharp
using G4.Xpath.Sap;
using G4.Xpath.Sap.UnitTests;

// Open the practice session. A second argument selects the element where the search starts.
var resolver = new XPathResolver();
var session = resolver.GetSession(FakeSapElement.NewSession());
var start = args.Length > 1
    ? session.FindElement(args[1])
    : session;

// Print elements with their type and identifier, and other results as plain values.
foreach (var item in start.Evaluate(args[0]))
{
    Console.WriteLine(item is XPathElement element
        ? $"{element.Type} {element.Id}"
        : item);
}

// Show how the resolver reads SAP GUI for this expression.
Console.WriteLine($"Plan: {start.GetExecutionPlan(args[0])}");
```

Build the program once, then list the whole tree.

```powershell
dotnet build $sap -c Release | Select-Object -Last 3
$guide = Join-Path $sap 'bin\Release\net10.0\Guide.exe'
& $guide '//*'
```

Each line shows a SAP type and an identifier. The type is the element name in XPath. Look for two containers, `cntA` and `cntB`. Both have an **OK** button named `btnOK`.

![The practice tree lists the session, its window, two containers with the same controls, a password field and a status bar.](images/07-tree.png)

---

## Step 2: Find one of two OK buttons

A search by text returns both buttons. The field in `cntB` contains **abc**, so describe that relationship, as you did in [Module 4](04-compose-expressions.md).

```powershell
& $guide "//GuiButton[@text='OK']"
& $guide "//GuiContainer[GuiTextField/@text='abc']/GuiButton[@text='OK']"
& $guide 'count(//GuiPasswordField/@text)'
```

The second expression returns only the button in `cntB`. The last one returns `0`, because the library never reads the text of a password field.

The **Plan** line names the strategy. **Direct** visits only the objects on a simple path. **Full** copies the tree and evaluates the whole expression. An `@id` condition with a full identifier uses **Native**, a single lookup.

![The text condition returns two buttons, the container condition returns the button in cntB, and the password count is zero.](images/07-find.png)

---

## Step 3: Start from an element

The second argument selects the element where the search starts. In your own program, call `FindElements` on the element you found.

```powershell
& $guide './GuiButton' "//GuiContainer[@name='cntB']"
& $guide '../GuiTextField/@text' "//GuiContainer[@name='cntB']/GuiButton[1]"
```

`./GuiButton` returns the children of the container. `..` moves from the button to its container, and the path continues to the field with the value **abc**.

> **💡 Tip:** Use `../X` for a neighbor in SAP GUI. It reads only the parent. Axes such as `following-sibling::` read the whole session.

![The first search returns both buttons of cntB. The second returns the text of the field next to a button.](images/07-relative.png)

---

## Connect a real session

Replace the practice tree with `SapGui.Attach()`, or with `SapGui.FromObject(session)` when your program already has a session. The same expressions work. The [SAP guide](../sap-guide.md) explains how to choose a session and what each connection error means. To use the same XPath from a WebDriver client, see the [SAP driver server](https://github.com/g4-api/sap-driver-server) and its [locator guide](https://github.com/g4-api/sap-driver-server/blob/main/docs/locators.md).

🎉 You’ve searched Windows controls and SAP GUI objects with the same language.

---

## ✔ Check your work

- [ ] The tree shows `cntA` and `cntB` with the same controls.
- [ ] Your container condition returned one button, in `cntB`.
- [ ] A search from the button returned the text **abc**.

---

**Next up** 👉 [Troubleshooting](troubleshooting.md) · [SAP guide](../sap-guide.md) · [Try the live case library](../live-cases.md).
