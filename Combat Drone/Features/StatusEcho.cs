using System.Text;

namespace IngameScript
{
    partial class Program
    {
        // Cached Echo: the text is rebuilt only when the status changes and echoed on every run,
        // so the PB's Detailed Info does not jump.
        readonly StringBuilder _echoSb = new StringBuilder();
        string _echo = "";

        void BuildStatus()
        {
            _echoSb.Clear();
            _echoSb.Append("Combat Drone\nNo mission yet (dock hand-off only)\n");
            if (_handNote.Length > 0) _echoSb.Append(_handNote).Append('\n');
            _echo = _echoSb.ToString();
        }

        void EchoStatus()
        {
            Echo(_echo);
        }
    }
}
