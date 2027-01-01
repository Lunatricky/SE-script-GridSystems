namespace IngameScript
{
    partial class Program
    {
        // Copy stamp for the new Grid Systems scripts: Storage line 1 is "I|<this PB's EntityId>".
        // A pasted, projected or blueprinted copy has another EntityId, so it must start fresh (no bindings, no state).
        // (AMS has its own CopiedStore with an extra fallback for its old saves.)
        bool CopiedStorage()
        {
            var s = Storage ?? "";
            var nl = s.IndexOf('\n');
            var first = (nl < 0 ? s : s.Substring(0, nl)).Trim();
            return first.StartsWith("I|") && first != StampLine();
        }

        string StampLine() { return "I|" + Me.EntityId; }
    }
}
