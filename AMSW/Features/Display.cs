using System.Text;

namespace IngameScript
{
    partial class Program
    {
        // No LCD output (the worker runs on its own): a short cached Echo in the PB's detailed info only.
        readonly StringBuilder _sb = new StringBuilder(128);
        string _lastText = "";
        bool _displayDirty = Yes;

        string Note() { return _state >= MinerState.Digging && _state <= MinerState.BackingOut ? _shaftNote : _dockNote; }

        void UpdateDisplay()
        {
            _sb.Clear();
            _sb.Ap("AMSW ").Ap(MinerLabels.StateLabel(_state));
            if (_rtb != RtbReason.None) _sb.Ap(" RTB ").Ap(MinerLabels.RtbLabel(_rtb));
            _sb.Ap(TxNl);
            if (_cfg.BadCustomData) _sb.Ap("Bad CD\n");
            AppendStuck(_sb);
            var n = Note();
            if (n.Length > 0) _sb.Ap(n).Ap(TxNl);
            _lastText = _sb.ToString();
            Echo(_lastText);
        }
    }
}
