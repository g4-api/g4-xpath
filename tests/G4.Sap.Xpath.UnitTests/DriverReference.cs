using System.Xml.Linq;
using System.Xml.XPath;

namespace G4.Sap.Xpath.UnitTests;

/// <summary>
/// Evaluates locators as the SAP Driver Server did before this library: XPath 1.0 on a complete document.
/// </summary>
/// <remarks>
/// The class shares no code with the library, so a wrong rule in one of them fails the comparison.
/// </remarks>
internal static class DriverReference
{
    #region *** Methods      ***

    // Returns the identifiers of all matches. The searched object is the root of the document.
    internal static string[] FindElements(FakeSapElement root, string xpath)
    {
        // The driver starts at the document, also for a search from an element.
        var document = new XDocument(NewElement(root));

        // The identifier is enough to compare elements and their order.
        return [.. document.XPathSelectElements(xpath).Select(element => element.Attribute("id")!.Value)];
    }

    // Copies one object with all attributes that the driver writes. Empty values are left out.
    private static XElement NewElement(FakeSapElement node)
    {
        // Only one type in the test tree is not a valid name.
        var isSession = node.Type == "GuiSession";
        var isPassword = node.Type == "GuiPasswordField";
        var name = node.Type.Contains(' ')
            ? "GuiComponent"
            : node.Type;
        var element = new XElement(name);
        element.SetAttributeValue("id", node.Id);
        element.SetAttributeValue("type", node.Type);

        // Apply the rules for sessions, passwords and shells.
        AddAttribute(name: "name", property: "Name", isAllowed: true);
        AddAttribute(name: "text", property: "Text", isAllowed: !isSession && !isPassword);
        AddAttribute(name: "tooltip", property: "Tooltip", isAllowed: !isSession);
        AddAttribute(name: "changeable", property: "Changeable", isAllowed: !isSession);
        AddAttribute(name: "subType", property: "SubType", isAllowed: node.Type == "GuiShell");
        element.Add(node.Children.Select(NewElement));

        // The children are part of the element now.
        return element;

        // Adds an attribute that has a value. Reads the fixture directly, so no read is recorded.
        void AddAttribute(string name, string property, bool isAllowed)
        {
            var value = node.Properties.GetValueOrDefault(property);

            // The driver leaves out empty and protected values.
            if (isAllowed && !string.IsNullOrEmpty(value))
            {
                element.SetAttributeValue(name, value);
            }
        }
    }

    #endregion
}
