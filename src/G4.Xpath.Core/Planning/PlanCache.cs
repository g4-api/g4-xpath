namespace G4.Xpath.Core.Planning;

/// <summary>
/// Keeps a bounded number of compiled plans, so a repeated locator is compiled once.
/// </summary>
/// <typeparam name="TPlan">The library's own plan type.</typeparam>
/// <remarks>
/// A plan holds no live element and no variable value. All members are safe to call from several threads.
/// </remarks>
internal sealed class PlanCache<TPlan> where TPlan : class
{
    #region *** Fields       ***

    // Zero turns every lookup into a new compilation.
    private readonly int _capacity;

    // Insertion order gives bounded, deterministic eviction.
    private readonly Queue<string> _keys = new();

    // Compilation, lookup and eviction all run under this dictionary's lock.
    private readonly Dictionary<string, TPlan> _plans = [];

    #endregion

    #region *** Constructors ***

    /// <summary>
    /// Creates an empty cache with a fixed size.
    /// </summary>
    /// <param name="capacity">The number of plans to keep. Zero disables reuse.</param>
    internal PlanCache(int capacity)
    {
        _capacity = capacity;
    }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Returns the plan stored under a key, or compiles and stores it.
    /// </summary>
    /// <param name="key">The text that identifies the expression and its static context.</param>
    /// <param name="newPlan">Compiles the plan. An exception leaves the cache unchanged.</param>
    /// <param name="isHit">True when a stored plan was reused.</param>
    /// <returns>The plan for the key.</returns>
    internal TPlan GetPlan(string key, Func<TPlan> newPlan, out bool isHit)
    {
        // Hold the lock while compiling, so equal requests at the same time compile once.
        lock (_plans)
        {
            // A hit reuses the compiled selector and skips the compiler.
            isHit = _plans.TryGetValue(key, out var existing);
            if (isHit)
            {
                return existing!;
            }

            // Compile before storing the key, so a failed plan never evicts a working one.
            var plan = newPlan();

            // The plan works for this call even when reuse is disabled.
            if (_capacity <= 0)
            {
                return plan;
            }

            // Remove the oldest plan first, so the cache never exceeds its capacity.
            if (_plans.Count >= _capacity)
            {
                _plans.Remove(_keys.Dequeue());
            }

            // Record the key and the plan together, so eviction always finds its entry.
            _keys.Enqueue(key);
            _plans.Add(key, plan);

            // The caller runs the plan outside the lock, so other searches do not wait for it.
            return plan;
        }
    }

    #endregion
}
