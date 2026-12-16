namespace WindowsWorkspaceManager.Core.Tabs;

/// <summary>
/// One virtual tab group (ADR-0003): an ordered set of foreign top-level
/// windows sharing a floating tab bar. Membership is by HWND only — no
/// reparenting ever happens. Pure model (unit-tested); visibility/activation
/// side effects live in the App's TabGroupController.
/// </summary>
public sealed class TabGroup
{
    private readonly List<nint> _members = new();

    public TabGroup(nint firstMember)
    {
        _members.Add(firstMember);
        ActiveHandle = firstMember;
    }

    public Guid Id { get; } = Guid.NewGuid();

    public IReadOnlyList<nint> Members => _members;

    public nint ActiveHandle { get; set; }

    public int Count => _members.Count;

    public bool Contains(nint handle) => _members.Contains(handle);

    /// <returns>false if already a member.</returns>
    public bool Add(nint handle)
    {
        if (handle == 0 || _members.Contains(handle)) return false;
        _members.Add(handle);
        return true;
    }

    /// <returns>false if not a member.</returns>
    public bool Remove(nint handle) => _members.Remove(handle);
}
