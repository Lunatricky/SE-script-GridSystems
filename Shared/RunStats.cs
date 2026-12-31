using System.Text;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Runtime readout for the new Grid Systems scripts, in Flight Systems' Echo format ("Local Max" / "Average",
    // Runtime in Ms, Instructions). Cheap: no allocation per run (task names are existing strings); text is written only
    // when the cached Echo is rebuilt. Tick at the end of Main: runtime = Runtime.LastRunTimeMs (the previous run),
    // instructions = this run so far. Average = rolling (exponential, 1/32 per run). Peak = the highest of the current
    // and the previous 200-run window, so it decays after at most 400 runs and never drops to 0 at a window reset.
    class RunStats
    {
        double _avgMs, _avgI, _pk, _pkI, _oldPk, _oldPkI;
        string _pkTask = "", _oldPkTask = "";
        int _n;
        bool _any;

        public void Tick(IMyGridProgramRuntimeInfo rt, string task)
        {
            var ms = rt.LastRunTimeMs;
            double ins = rt.CurrentInstructionCount;
            if (!_any) { _avgMs = ms; _avgI = ins; _any = true; }
            else { _avgMs += (ms - _avgMs) / 32; _avgI += (ins - _avgI) / 32; }
            if (ms > _pk) { _pk = ms; _pkTask = task; }
            if (ins > _pkI) _pkI = ins;
            if (++_n < 200) return;
            _oldPk = _pk; _oldPkI = _pkI; _oldPkTask = _pkTask;
            _pk = 0; _pkI = 0; _n = 0;
        }

        public void Append(StringBuilder sb)
        {
            var cur = _pk >= _oldPk;
            var task = cur ? _pkTask : _oldPkTask;
            sb.Append("\nLocal Max\n");
            if (task != null && task.Length > 0) sb.Append("Task: ").Append(task).Append('\n');
            sb.Append("Runtime: ").Append((cur ? _pk : _oldPk).ToString("F4")).Append(" Ms\nInstructions: ")
                .Append((_pkI > _oldPkI ? _pkI : _oldPkI).ToString("0")).Append("\n\nAverage\nRuntime: ")
                .Append(_avgMs.ToString("F4")).Append(" Ms\nInstructions: ").Append(_avgI.ToString("0")).Append('\n');
        }
    }
}
