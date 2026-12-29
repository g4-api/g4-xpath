using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using G4.Xpath.Sap.Com;

namespace G4.Xpath.Sap.UnitTests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
[SupportedOSPlatform("windows")]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class ComScopeTests
{
    [TestMethod(DisplayName = "Verify a scope releases what it owns and keeps what it handed over.")]
    public void DisposeTest()
    {
        // Arrange: two real COM objects that are part of Windows.
        var released = NewComObject();
        var kept = NewComObject();
        var scope = new ComScope();
        scope.Add(released);
        scope.Add(kept);

        // Act: hand one object over and close the scope.
        var result = scope.Detach(kept);
        scope.Dispose();

        // Assert: only the object that was handed over still answers.
        Assert.ThrowsExactly<InvalidComObjectException>(() => GetCount(released));
        Assert.AreEqual(expected: 0, GetCount(result));
        Assert.AreEqual(expected: 0, Marshal.ReleaseComObject(result));
    }

    [TestMethod(DisplayName = "Verify an object that the caller also holds survives the scope.")]
    public void DetachSharedTest()
    {
        // Arrange: the caller owns the object, and the scope never received it.
        var source = NewComObject();
        var scope = new ComScope();

        // Act: request it twice as a result, as when an expression repeats an element.
        var first = scope.Detach(source);
        var second = scope.Detach(source);
        scope.Dispose();

        // Assert: the caller has its own reference and one for each result.
        Assert.AreSame(source, first);
        Assert.AreSame(source, second);
        Assert.AreEqual(expected: 2, Marshal.ReleaseComObject(source));
        Assert.AreEqual(expected: 1, Marshal.ReleaseComObject(source));
        Assert.AreEqual(expected: 0, Marshal.ReleaseComObject(source));
    }

    [TestMethod(DisplayName = "Verify closing a scope accepts an object that the caller already released.")]
    public void DisposeReleasedTest()
    {
        // Arrange: the scope and the caller share one wrapper, and the caller released it completely.
        var source = NewComObject();
        var scope = new ComScope();
        scope.Add(source);
        Marshal.FinalReleaseComObject(source);

        // Act: close the scope twice.
        scope.Dispose();
        scope.Dispose();

        // Assert: no error reached the caller.
        Assert.ThrowsExactly<InvalidComObjectException>(() => GetCount(source));
    }

    [TestMethod(DisplayName = "Verify an entry that no program shares is reported as missing.")]
    public void GetObjectMissingTest()
    {
        // Act: read the real table of this computer.
        var source = RunningObjects.GetObject($"G4-Missing-{Guid.NewGuid():N}");

        // Assert: a missing entry is a normal result.
        Assert.IsNull(source);
    }

    // Reads a property through late binding, which fails when the wrapper is released.
    private static int GetCount(object source)
    {
        return Convert.ToInt32(ComMembers.GetProperty(source, name: "Count"));
    }

    // Creates a dictionary object of the Windows script library.
    private static object NewComObject()
    {
        var type = Type.GetTypeFromProgID("Scripting.Dictionary", throwOnError: true)!;

        return Activator.CreateInstance(type)!;
    }
}
