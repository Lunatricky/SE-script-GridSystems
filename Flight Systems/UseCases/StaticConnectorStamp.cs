using Sandbox.ModAPI.Ingame;
using System.Text;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    // Exact custom-data lines, plus the [Connector] Static flag visitors read.
    class StaticConnectorStamp
    {
        const string FlightSection = "Flight Systems",
            ConnectorSection = "Connector",
            StaticKey = "Static";

        static MyIni parsed = new MyIni();
        static StringBuilder built = new StringBuilder();

        public static void StripLegacyLines(IMyTerminalBlock block)
        {
            if (Hlp.D(block))
                return;
            RemoveExactLineFrom(block, "FS_DOCK=Me");
            RemoveExactLineFrom(block, "FS_DOCK=Other");
            RemoveExactLineFrom(block, "FS_STATIC=1");
        }

        // Own-grid connectors only. An arm on a rotor is left alone.
        public static void WriteStatic(IMyTerminalBlock block, bool on)
        {
            if (Hlp.D(block))
                return;

            string data = Hlp.Cd(block), next = TryWriteIni(data, on);
            if (next == null)
                next = WriteStaticInPlace(data, on);
            if (next != data)
                block.CustomData = next;
        }

        public static bool ReadsStatic(string data)
        {
            if (Hlp.E(data))
                return false;

            parsed.Clear();
            if (parsed.TryParse(data) && parsed.ContainsKey(ConnectorSection, StaticKey))
                return parsed.Get(ConnectorSection, StaticKey).ToBoolean(false);

            return ManualStatic(data);
        }

        static string TryWriteIni(string data, bool on)
        {
            parsed.Clear();
            if (!parsed.TryParse(data))
                return null;

            if (!parsed.ContainsSection(FlightSection))
                parsed.AddSection(FlightSection);
            parsed.Set(ConnectorSection, StaticKey, on ? "true" : "false");
            var written = parsed.ToString();
            // ToString drops lines that are not ini keys. [FS_pad] and the trigger line have to stay.
            if (DropsKeptLines(data, written))
                return null;
            return written;
        }

        static bool DropsKeptLines(string before, string after)
        {
            int i = 0;
            while (i <= before.Length)
            {
                int nl = before.IndexOf('\n', i), end = nl < 0 ? before.Length : nl, contentEnd = end;
                if (contentEnd > i && before[contentEnd - 1] == '\r')
                    contentEnd--;
                if (contentEnd > i)
                {
                    var line = before.Substring(i, contentEnd - i);
                    if (!IsStaticAssignment(line) && !HasExactLine(after, line))
                        return true;
                }
                if (nl < 0)
                    break;
                i = nl + 1;
            }
            return false;
        }

        static string WriteStaticInPlace(string data, bool on)
        {
            var assignment = on ? "Static=true" : "Static=false";
            built.Clear();
            bool started = false, inConnector = false, sawConnector = false, wroteStatic = false;
            int i = 0;
            while (i <= data.Length)
            {
                int nl = data.IndexOf('\n', i), end = nl < 0 ? data.Length : nl, contentEnd = end;
                if (contentEnd > i && data[contentEnd - 1] == '\r')
                    contentEnd--;
                // No trailing newline. Do not invent a blank line past the last one.
                if (contentEnd == i && nl < 0)
                    break;

                string line = data.Substring(i, contentEnd - i), trimmed = line.Trim();
                var section = trimmed.Length > 1 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']';
                if (section)
                {
                    if (inConnector && !wroteStatic)
                    {
                        AppendBuilt(assignment, ref started);
                        wroteStatic = true;
                    }
                    inConnector = trimmed == "[Connector]";
                    if (inConnector)
                        sawConnector = true;
                    AppendBuilt(line, ref started);
                }
                else if (inConnector && IsStaticAssignment(trimmed))
                {
                    AppendBuilt(assignment, ref started);
                    wroteStatic = true;
                }
                else
                    AppendBuilt(line, ref started);

                if (nl < 0)
                    break;
                i = nl + 1;
            }

            if (sawConnector && !wroteStatic)
                AppendBuilt(assignment, ref started);
            if (!sawConnector)
            {
                if (started)
                    built.Append('\n');
                built.Append("[Flight Systems]\n\n[Connector]\n");
                built.Append(assignment);
            }
            return built.ToString();
        }

        static void AppendBuilt(string line, ref bool started)
        {
            if (started)
                built.Append('\n');
            started = true;
            built.Append(line);
        }

        static bool ManualStatic(string data)
        {
            var inConnector = false;
            int i = 0;
            while (i <= data.Length)
            {
                int nl = data.IndexOf('\n', i), end = nl < 0 ? data.Length : nl, contentEnd = end;
                if (contentEnd > i && data[contentEnd - 1] == '\r')
                    contentEnd--;
                var line = contentEnd > i ? data.Substring(i, contentEnd - i).Trim() : "";
                if (line.Length > 1 && line[0] == '[' && line[line.Length - 1] == ']')
                    inConnector = line == "[Connector]";
                else if (inConnector && IsStaticAssignment(line))
                    return StaticValueTrue(line);
                if (nl < 0)
                    break;
                i = nl + 1;
            }
            return false;
        }

        static bool IsStaticAssignment(string line)
        {
            if (Hlp.E(line) || line.Length < 7)
                return false;
            return line.StartsWith("Static=") || line.StartsWith("static=") || line.StartsWith("STATIC=");
        }

        static bool StaticValueTrue(string line)
        {
            int eq = line.IndexOf('=');
            if (eq < 0 || eq + 1 >= line.Length)
                return false;
            var value = line.Substring(eq + 1).Trim();
            return value == "true" || value == "True" || value == "TRUE";
        }

        static void RemoveExactLineFrom(IMyTerminalBlock block, string line)
        {
            var data = Hlp.Cd(block);
            if (!HasExactLine(data, line))
                return;
            var stripped = data;
            while (HasExactLine(stripped, line))
                stripped = RemoveExactLine(stripped, line);
            if (stripped != data)
                block.CustomData = stripped;
        }

        public static bool HasExactLine(string data, string line)
        {
            if (Hlp.E(data) || Hlp.E(line))
                return false;

            int i = 0;
            while (i <= data.Length)
            {
                int nl = data.IndexOf('\n', i), end = nl < 0 ? data.Length : nl, contentEnd = end;
                if (contentEnd > i && data[contentEnd - 1] == '\r')
                    contentEnd--;
                if (contentEnd - i == line.Length && LineEquals(data, i, line))
                    return true;
                if (nl < 0)
                    break;
                i = nl + 1;
            }
            return false;
        }

        public static void AppendLine(IMyTerminalBlock block, string line)
        {
            if (Hlp.D(block) || Hlp.E(line))
                return;
            var data = Hlp.Cd(block);
            if (HasExactLine(data, line))
                return;
            block.CustomData = AppendExactLine(data, line);
        }

        public static void RemoveLine(IMyTerminalBlock block, string line)
        {
            if (Hlp.D(block))
                return;
            RemoveExactLineFrom(block, line);
        }

        static bool LineEquals(string data, int start, string line)
        {
            for (int c = 0; c < line.Length; c++)
            {
                if (char.ToUpperInvariant(data[start + c]) != char.ToUpperInvariant(line[c]))
                    return false;
            }
            return true;
        }

        static string AppendExactLine(string data, string line)
        {
            if (Hlp.E(data))
                return line;
            if (data[data.Length - 1] == '\n')
                return data + line;
            return data + "\n" + line;
        }

        static string RemoveExactLine(string data, string line)
        {
            if (Hlp.E(data) || !HasExactLine(data, line))
                return data;

            int i = 0;
            while (i <= data.Length)
            {
                int nl = data.IndexOf('\n', i), end = nl < 0 ? data.Length : nl, contentEnd = end;
                if (contentEnd > i && data[contentEnd - 1] == '\r')
                    contentEnd--;
                if (contentEnd - i == line.Length && string.Compare(data, i, line, 0, line.Length, Hlp.OC) == 0)
                {
                    if (nl < 0)
                    {
                        int cut = i;
                        if (cut > 0 && data[cut - 1] == '\n')
                        {
                            cut--;
                            if (cut > 0 && data[cut - 1] == '\r')
                                cut--;
                        }
                        return data.Substring(0, cut);
                    }
                    return data.Substring(0, i) + data.Substring(nl + 1);
                }
                if (nl < 0)
                    break;
                i = nl + 1;
            }
            return data;
        }
    }
}
