using System.Runtime.CompilerServices;
using System.Text;

namespace SmartObjectDiffKit;

/// <summary>
/// Holds the mutable state of a single comparison.
/// </summary>
internal sealed class ComparisonContext
{
    private readonly int _maxDepth;
    private readonly int _maxDifferences;
    private List<Difference>? _differences;
    private Dictionary<ObjectPair, PairState>? _pairs;
    private List<ObjectPair>? _pairsEqualInTrial;
    private int _trialDepth;

    public ComparisonContext(int maxDepth, int maxDifferences)
    {
        _maxDepth = maxDepth;
        _maxDifferences = maxDifferences;
    }

    /// <summary>Gets the path of the value being compared.</summary>
    public StringBuilder Path { get; } = new(64);

    public IReadOnlyList<Difference> Differences => _differences ?? (IReadOnlyList<Difference>)[];
    public int VisitedObjects { get; private set; }
    public int ComparedProperties { get; private set; }
    public int ComparedCollections { get; private set; }
    public int MaxDepthReached { get; private set; }
    public bool IsDepthLimitReached { get; private set; }
    public bool IsDifferenceLimitReached => DifferenceCount >= _maxDifferences;

    /// <summary>
    /// Gets a value indicating whether the outcome is settled and the remaining values can be skipped.
    /// </summary>
    public bool IsStopped { get; private set; }

    /// <summary>
    /// Gets a value indicating whether two values are only being tested for equality, without reporting differences.
    /// </summary>
    public bool IsTrial => _trialDepth > 0;

    private int DifferenceCount => _differences?.Count ?? 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void CountVisited(int depth, int count = 1)
    {
        VisitedObjects += count;
        if (depth > MaxDepthReached)
            MaxDepthReached = depth;
    }

    public void CountProperty() => ComparedProperties++;

    public void CountCollection() => ComparedCollections++;

    /// <summary>
    /// Checks the depth limit, recording that part of the graph was skipped when the depth exceeds it.
    /// </summary>
    public bool CanDescendTo(int depth)
    {
        if (depth <= _maxDepth)
            return true;

        IsDepthLimitReached = true;
        return false;
    }

    public void AddDifference(object? oldValue, object? newValue, DifferenceType type, DifferenceSeverity severity, int depth)
    {
        if (IsTrial)
        {
            IsStopped = true;
            return;
        }

        var path = Path.Length > 0 ? Path.ToString() : "(root)";
        AddDifference(new Difference(path, oldValue, newValue, oldValue?.GetType(), newValue?.GetType(), type, severity, depth));
    }

    /// <summary>
    /// Starts comparing a pair of objects. Returns false when the pair needs no further work, either because it is
    /// already being compared (a cycle) or because its earlier result has been reused.
    /// </summary>
    public bool TryEnterPair(object expected, object actual, int depth)
    {
        _pairs ??= [];
        var pair = new ObjectPair(expected, actual);

        if (_pairs.TryGetValue(pair, out var state) && TryReuse(state, depth))
            return false;

        _pairs[pair] = new PairState(PairStatus.InProgress, depth, DifferenceCount, 0, Path.Length);
        return true;
    }

    public void ExitPair(object expected, object actual)
    {
        var pair = new ObjectPair(expected, actual);
        var state = _pairs![pair];
        var differenceCount = DifferenceCount - state.FirstDifference;
        var isDifferent = IsTrial ? IsStopped : differenceCount > 0;

        _pairs[pair] = state with
        {
            Status = isDifferent ? PairStatus.Different : PairStatus.Equal,
            DifferenceCount = differenceCount
        };

        if (IsTrial && !isDifferent)
            (_pairsEqualInTrial ??= []).Add(pair);
    }

    public Trial BeginTrial()
    {
        _trialDepth++;
        return new Trial(
            _pairsEqualInTrial?.Count ?? 0, Path.Length, VisitedObjects, ComparedProperties, ComparedCollections, MaxDepthReached);
    }

    /// <summary>
    /// Ends a trial and returns whether the values were equal.
    /// </summary>
    public bool EndTrial(Trial trial)
    {
        var isEqual = !IsStopped;
        IsStopped = false;
        Path.Length = trial.PathLength;

        if (!isEqual)
        {
            // Pairs found equal during a failed trial may have relied on the values under trial being equal.
            if (_pairsEqualInTrial is not null)
            {
                for (var i = trial.EqualPairCount; i < _pairsEqualInTrial.Count; i++)
                    _pairs!.Remove(_pairsEqualInTrial[i]);

                _pairsEqualInTrial.RemoveRange(trial.EqualPairCount, _pairsEqualInTrial.Count - trial.EqualPairCount);
            }

            VisitedObjects = trial.VisitedObjects;
            ComparedProperties = trial.ComparedProperties;
            ComparedCollections = trial.ComparedCollections;
            MaxDepthReached = trial.MaxDepthReached;
        }

        if (--_trialDepth == 0)
            _pairsEqualInTrial?.Clear();

        return isEqual;
    }

    private void AddDifference(Difference difference)
    {
        (_differences ??= []).Add(difference);
        IsStopped = IsDifferenceLimitReached;
    }

    private bool TryReuse(PairState state, int depth)
    {
        if (state.Status == PairStatus.InProgress)
            return true;

        // Closer to the root, more of the graph is within the depth limit than when the result was recorded.
        if (depth < state.Depth && IsDepthLimitReached)
            return false;

        if (state.Status == PairStatus.Equal)
            return true;

        if (IsTrial)
        {
            // The recorded difference may lie beyond the depth limit when seen from here.
            if (depth > state.Depth)
                return false;

            IsStopped = true;
            return true;
        }

        // A trial only establishes that the pair differs, not where.
        if (state.DifferenceCount == 0)
            return false;

        RepeatDifferences(state, depth);
        return true;
    }

    /// <summary>
    /// Reports the differences of a pair again under the current path. Copying them, rather than comparing the
    /// pair again, keeps the work proportional to the size of the report in heavily shared graphs.
    /// </summary>
    private void RepeatDifferences(PairState state, int depth)
    {
        var path = Path.ToString();
        var end = state.FirstDifference + state.DifferenceCount;

        for (var i = state.FirstDifference; i < end && !IsStopped; i++)
        {
            var original = _differences![i];
            var newDepth = original.Depth - state.Depth + depth;
            if (!CanDescendTo(newDepth))
                continue;

            AddDifference(new Difference(
                path + original.PropertyPath.Substring(state.PathLength),
                original.OldValue,
                original.NewValue,
                original.OldType,
                original.NewType,
                original.DifferenceType,
                original.Severity,
                newDepth));
        }
    }

    internal readonly record struct Trial(
        int EqualPairCount, int PathLength, int VisitedObjects, int ComparedProperties, int ComparedCollections, int MaxDepthReached);

    private enum PairStatus : byte
    {
        InProgress,
        Equal,
        Different
    }

    private readonly record struct PairState(PairStatus Status, int Depth, int FirstDifference, int DifferenceCount, int PathLength);

    private readonly struct ObjectPair(object expected, object actual) : IEquatable<ObjectPair>
    {
        private readonly object _expected = expected;
        private readonly object _actual = actual;

        public bool Equals(ObjectPair other) =>
            ReferenceEquals(_expected, other._expected) && ReferenceEquals(_actual, other._actual);

        public override bool Equals(object? obj) => obj is ObjectPair other && Equals(other);

        public override int GetHashCode() =>
            unchecked((RuntimeHelpers.GetHashCode(_expected) * 397) ^ RuntimeHelpers.GetHashCode(_actual));
    }
}
