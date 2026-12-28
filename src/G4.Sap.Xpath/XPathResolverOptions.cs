using G4.Xpath.Core;

namespace G4.Sap.Xpath;

/// <summary>
/// Configures the search rules and resource limits of one resolver.
/// </summary>
/// <remarks>
/// SAP GUI needs no settings beyond the shared ones. The type leaves room for them without an API change.
/// </remarks>
public sealed class XPathResolverOptions : XPathOptions;
