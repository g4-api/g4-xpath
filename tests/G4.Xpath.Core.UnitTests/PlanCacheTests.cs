using G4.Xpath.Core.Planning;

namespace G4.Xpath.Core.UnitTests;

[TestClass]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class PlanCacheTests
{
    [TestMethod(DisplayName = "Verify an equal key reuses the stored plan.")]
    public void GetPlanHitTest()
    {
        // Arrange: store one plan.
        var cache = new PlanCache<string>(capacity: 2);
        var first = cache.GetPlan(key: "a", newPlan: () => "plan", isHit: out var isFirstHit);

        // Act: request the key again with a compiler that must not run.
        var second = cache.GetPlan(
            key: "a",
            newPlan: () => throw new InvalidOperationException("The plan was compiled twice."),
            isHit: out var isSecondHit
        );

        // Assert: only the first request compiled.
        Assert.IsFalse(isFirstHit);
        Assert.IsTrue(isSecondHit);
        Assert.AreSame(first, second);
    }

    [TestMethod(DisplayName = "Verify a full cache removes its oldest plan.")]
    public void GetPlanEvictionTest()
    {
        // Arrange: exceed the capacity by one plan.
        var cache = new PlanCache<string>(capacity: 2);
        cache.GetPlan(key: "a", newPlan: () => "a", isHit: out _);
        cache.GetPlan(key: "b", newPlan: () => "b", isHit: out _);
        cache.GetPlan(key: "c", newPlan: () => "c", isHit: out _);

        // Act: request the newest key first, because a miss changes the cache.
        cache.GetPlan(key: "c", newPlan: () => "c", isHit: out var isNewestHit);
        cache.GetPlan(key: "a", newPlan: () => "a", isHit: out var isOldestHit);

        // Assert: the newest plan stayed and the oldest one was removed.
        Assert.IsTrue(isNewestHit);
        Assert.IsFalse(isOldestHit);
    }

    [TestMethod(DisplayName = "Verify a failed compilation stores nothing and evicts nothing.")]
    public void GetPlanFailureTest()
    {
        // Arrange: fill the cache with a working plan.
        var cache = new PlanCache<string>(capacity: 1);
        cache.GetPlan(key: "a", newPlan: () => "a", isHit: out _);

        // Act: request a plan that does not compile.
        Assert.ThrowsExactly<FormatException>(
            action: () => cache.GetPlan(
                key: "b",
                newPlan: () => throw new FormatException(),
                isHit: out _
            )
        );
        cache.GetPlan(key: "a", newPlan: () => "a", isHit: out var isHit);

        // Assert: the working plan is still available.
        Assert.IsTrue(isHit);
    }

    [TestMethod(DisplayName = "Verify a capacity of zero compiles every request.")]
    public void GetPlanDisabledTest()
    {
        // Arrange: a cache without capacity.
        var cache = new PlanCache<string>(capacity: 0);
        cache.GetPlan(key: "a", newPlan: () => "a", isHit: out _);

        // Act: repeat the request.
        cache.GetPlan(key: "a", newPlan: () => "a", isHit: out var isHit);

        // Assert: nothing was stored.
        Assert.IsFalse(isHit);
    }
}
