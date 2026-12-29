# Validation

## Automated tests

| Suite | Tests | Coverage |
| --- | ---: | --- |
| Unit | 57 | All thirteen axes, predicates, sets, functions, maps, arrays, higher-order expressions and resource policy |
| Compatibility | 66 | Aliases, root markers, current and parent steps, quoted literals and ObjectModel |
| Integration | 245 | All axes on live controls, complex predicates, sequences, security, aliases and provider lifecycle |
| Core | 33 | Type conversion rules, selector errors, bindings, plan reuse, tokens and blocked functions |
| SAP | 170 | XPath 1.0 results, relative steps, attribute reads, passwords, limits, connection errors, released COM objects and evaluation on another thread |
| Swing | 82 | XPath 1.0 results, XPath 3.1 expressions, scope rules, blocked functions and simultaneous searches |
| Total | 653 | All cases passed in the Release run. Three SAP cases need the simulator and are skipped without it |

The integration suite launches its own Windows Forms provider. It checks repeated controls in separate groups and compares optimized searches with the full evaluator. The [benchmark results](performance.md) add real application comparisons. The suite is a regression sample and does not certify the entire W3C conformance corpus.

## Pattern property coverage

The [unit tests](../tests/G4.Xpath.Uia.UnitTests/PropertyAliasTests.cs) assign distinct values to all native properties.
They check all 343 dotted aliases using both attribute syntaxes, strict mode and wildcard projection.
The [50 live pattern cases](../tests/G4.Xpath.Uia.IntegrationTests/PropertyAliasTests.cs) compare the native and
alias forms, check all 35 pattern availability flags, compare coordinates against UIA and read live edit ranges.
The fixture adds a check box, slider and progress bar for these tests only.

The fixture does not implement every UIA interface. [Provider tests](../tests/G4.Xpath.Uia.UnitTests/PatternReaderTests.cs)
supply deterministic caret, composition, child range and extended style results, including duplicate BSTR names,
unavailable points, collection limits and cancellation. See the [full mapping](property-aliases.md).

## Live coverage

The [105 data rows](live-cases.md) pair exact expressions with expected scalar results, ordered names, rejection types or element counts. These cases run through the raw resolver, the wrapper and the native extensions. The [native extension tests](../tests/G4.Xpath.Uia.IntegrationTests/NativeExtensionTests.cs) add 11 cases for inheritance, overrides, native acquisition, reference reuse, garbage collection, concurrent clients, errors and stale redirects. The [search context tests](../tests/G4.Xpath.Uia.IntegrationTests/SearchContextTests.cs) add 72 cases for window isolation, desktop paths, parent steps, unions, redirects, stale references, empty matches and strategy parity. Seven additional tests exercise the following scenarios.

| Test | Failure it detects |
| --- | --- |
| CompareStrategiesTest | Divergence in ordered runtime IDs, element counts or execution strategy |
| ResolveContextTest | Absolute paths escaping the intended scope or an incorrect parent |
| EvaluateLiveTest | Leaked bindings, password exposure, mixed result contracts or ignored cancellation |
| InvokeLimitsTest | View selection errors, missing bindings, stale plans or traversal budget failures |
| FindStaleRootTest | Returning an old result after the provider exits |
| EvaluateNestedValuesTest | Flattened array members, dropped empty sequences or lost live references |
| RejectInvalidLocatorTest | Partial results from invalid locators or a poisoned plan cache |

## SAP coverage

The [SAP tests](../tests/G4.Xpath.Sap.UnitTests/DriverCompatibilityTests.cs) use a session tree in memory. They run 76 locators with and without the direct strategies and compare the ordered identifiers with an independent XPath 1.0 evaluation. The [relative step tests](../tests/G4.Xpath.Sap.UnitTests/XPathResolverTests.cs) cover paths from an element. The suite does not start SAP GUI.

The [connection tests](../tests/G4.Xpath.Sap.UnitTests/SapGuiTests.cs) search stand-ins for SAP GUI Scripting objects through late binding. They need neither SAP GUI nor a driver. The [reference tests](../tests/G4.Xpath.Sap.UnitTests/ComScopeTests.cs) use real Windows COM objects to prove that a search releases what it reads.

Three [simulator tests](../tests/G4.Xpath.Sap.UnitTests/SapSimulatorTests.cs) attach to a separate 32-bit program, press a button and check that only the result stays usable. Set `G4_SAP_SIMULATOR_PATH` to `Sap.DriverServer.Simulator.exe` to run them. The connection has not been tested with a real SAP system.

## Swing coverage

The [Swing tests](../tests/G4.Xpath.Swing.UnitTests/XPathLocatorTests.cs) use a control tree in memory. They compare 39 locators with an independent XPath 1.0 evaluation. The suite does not start a Java application.

## Run the tests

1. Run `dotnet restore` in the solution directory.
2. Run `dotnet build -c Release --no-restore`.
3. Run `dotnet test -c Release --no-build` on a Windows interactive desktop.
