namespace Cryptex.Compiler;

/// <summary>
///     A list whose elements all have one kind. It may be found later than the list itself, as for an empty list. All
///     lists that share elements are joined, so a kind that is found for one is known for all of them.
/// </summary>
internal sealed class ListKind(ValueKind? element = null) : ValueKind
{
    private const int LONGEST_NAME = 4;

    private ListKind? m_joined;
    private ValueKind? m_element = element;
    private bool m_mayHoldNil;

    /// <summary><c>null</c> while it is not known.</summary>
    internal ValueKind? Element => Root.m_element;

    /// <summary>Whether an element can be <see cref="Tree.Nil" />.</summary>
    internal bool MayHoldNil => Root.m_mayHoldNil;

    private ListKind Root
    {
        get
        {
            var root = this;
            while (root.m_joined is not null)
            {
                // Makes the way shorter for the next time.
                if (root.m_joined.m_joined is { } further)
                    root.m_joined = further;
                root = root.m_joined;
            }

            return root;
        }
    }

    /// <summary>Demands that an element has this kind.</summary>
    /// <param name="kind">The kind that the elements have to have.</param>
    /// <param name="hasChanged">Set to <c>true</c> if this was not known before.</param>
    internal bool TrySetElement(ValueKind kind, ref bool hasChanged)
    {
        var root = Root;
        if (root.m_element is not null)
            return TryJoin(root.m_element, kind, ref hasChanged);
        if (!CanHold(root, kind))
            return false;

        root.m_element = kind;
        hasChanged = true;
        return true;
    }

    internal void AddNil(ref bool hasChanged)
    {
        var root = Root;
        hasChanged |= !root.m_mayHoldNil;
        root.m_mayHoldNil = true;
    }

    /// <summary>Demands that two kinds are the same.</summary>
    /// <returns><c>false</c> if they cannot be. Nothing has changed then.</returns>
    internal static bool TryJoin(ValueKind left, ValueKind right, ref bool hasChanged)
    {
        // No recursion, because the source decides how deep lists are nested.
        List<(ListKind Left, ListKind Right)> pairs = [];
        while (left is ListKind leftList && right is ListKind rightList)
        {
            var (leftRoot, rightRoot) = (leftList.Root, rightList.Root);
            if (leftRoot == rightRoot)
                (left, right) = (Integer, Integer);
            else
            {
                pairs.Add((leftRoot, rightRoot));
                if (leftRoot.m_element is null || rightRoot.m_element is null)
                {
                    if ((leftRoot.m_element is { } inner && !CanHold(rightRoot, inner)) || (rightRoot.m_element is { } other && !CanHold(leftRoot, other)))
                        return false;
                    (left, right) = (Integer, Integer);
                }
                else
                    (left, right) = (leftRoot.m_element, rightRoot.m_element);
            }
        }

        if (left != right)
            return false;

        foreach (var (kept, joined) in pairs)
        {
            kept.m_element ??= joined.m_element;
            kept.m_mayHoldNil |= joined.m_mayHoldNil;
            joined.m_joined = kept;
            hasChanged = true;
        }

        return true;
    }

    // A list that contains itself has no kind that could be written down.
    private static bool CanHold(ListKind list, ValueKind? element)
    {
        while (element is ListKind inner)
        {
            if (inner.Root == list)
                return false;
            element = inner.Element;
        }

        return true;
    }

    public override string ToString()
    {
        var name = "List";
        var element = Element;
        for (var i = 0; i < LONGEST_NAME && element is ListKind inner; i++)
        {
            name += " of List";
            element = inner.Element;
        }

        return element is null or ListKind ? name : $"{name} of {element}";
    }
}
