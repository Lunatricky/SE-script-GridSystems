using System.Text;

namespace IngameScript
{
    partial class Program
    {
        // Cached Echo (rebuilt only on change, echoed every run) and the copyable results:
        // Custom Data section [Raycast Test Results] (Run, S1..Sn) and Storage (H| run line, R| result lines).
        readonly StringBuilder _sb = new StringBuilder();
        string _echo = "";

        void BuildEcho()
        {
            _sb.Clear();
            _sb.Append("Raycast Test\n").Append(_status).Append(TxNl);
            if (_runHead.Length > 0) _sb.Append(_runHead).Append(TxNl);
            foreach (var r in _rows) _sb.Append(r).Append(TxNl);
            _sb.Append("Args: scan, scan <m>, stop, clear");
            _echo = _sb.ToString();
        }

        void WriteResultsIni()
        {
            _ini.Put("Results", "Run", _runHead.Length > 0 ? _runHead : "(none yet)");
            for (var i = 0; i < _rows.Count; i++) _ini.Put("Results", "S" + (i + 1), _rows[i]);
        }

        string SaveResults()
        {
            _sb.Clear();
            if (_runHead.Length > 0) _sb.Append("H|").Append(_runHead).Append(TxNl);
            foreach (var r in _rows) _sb.Append("R|").Append(r).Append(TxNl);
            return _sb.ToString();
        }

        void LoadResults()
        {
            foreach (var line in (Storage ?? "").Split('\n'))
            {
                if (line.StartsWith("H|")) _runHead = line.Substring(2);
                else if (line.StartsWith("R|")) _rows.Add(line.Substring(2));
            }
        }
    }
}
