using System;
using System.Collections.Generic;
using System.Text;
using VRageMath;

namespace IngameScript
{
    class GpsStore
    {
        const string LibrarySection = "GPS Library";
        const string LibraryHeader = "[GPS Library]";

        List<GpsWaypoint> items = new List<GpsWaypoint>();

        public int Count => items.Count;

        public GpsWaypoint Get(int index)
        {
            if (index < 0 || index >= items.Count)
                return null;
            return items[index];
        }

        public void LoadText(string text)
        {
            items.Clear();
            if (Hlp.E(text))
                return;

            int header = FindLine(text, 0, LibraryHeader);
            if (header < 0)
                return;

            int i = LinePast(text, header);
            while (i < text.Length)
            {
                int contentEnd;
                string newline, raw = TakeLine(text, ref i, out contentEnd, out newline), trimmed = raw.Trim();
                if (IsSectionHeader(trimmed))
                    break;

                string key, value;
                int number;
                if (!TryNumberKey(trimmed, out key, out value, out number))
                    continue;

                string name;
                double x, y, z;
                if (!TryParsePoint(value, out name, out x, out y, out z))
                    continue;

                GpsWaypoint wp = new GpsWaypoint();
                wp.Name = name;
                wp.Position = new Vector3D(x, y, z);
                wp.Key = number;
                InsertSorted(wp);
            }
        }

        public static string AddPoint(string text, string gpsLine)
        {
            if (gpsLine == null || gpsLine.Length == 0)
                return null;
            if (text == null)
                text = "";
            if (FindLine(text, 0, LibraryHeader) < 0)
                return AppendLibrary(text, gpsLine);

            int maxKey, numbered;
            bool haveCount;
            if (!ScanLibrary(text, 0, out maxKey, out numbered, out haveCount))
                return null;
            return WriteLibrary(text, haveCount, numbered + 1, maxKey + 1, gpsLine, 0);
        }

        public static string RemoveKey(string text, int keyNumber)
        {
            if (Hlp.E(text) || keyNumber <= 0)
                return null;
            if (FindLine(text, 0, LibraryHeader) < 0)
                return null;

            int maxKey, numbered;
            bool haveCount;
            if (!ScanLibrary(text, keyNumber, out maxKey, out numbered, out haveCount))
                return null;
            return WriteLibrary(text, haveCount, numbered - 1, 0, null, keyNumber);
        }

        public bool Near(Vector3D pos)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (Vector3D.DistanceSquared(items[i].Position, pos) < 1)
                    return true;
            }
            return false;
        }

        public string NextMarkName()
        {
            if (!HasName("New GPS"))
                return "New GPS";
            int n = 2;
            while (HasName("New GPS " + n))
                n++;
            return "New GPS " + n;
        }

        public static int NearestMeter(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

        static string TakeLine(string text, ref int i, out int contentEnd, out string newline)
        {
            contentEnd = i;
            while (contentEnd < text.Length && text[contentEnd] != '\n' && text[contentEnd] != '\r')
                contentEnd++;
            var raw = text.Substring(i, contentEnd - i);
            int n = contentEnd;
            if (n < text.Length && text[n] == '\r')
                n++;
            if (n < text.Length && text[n] == '\n')
                n++;
            newline = text.Substring(contentEnd, n - contentEnd);
            i = n;
            return raw;
        }

        static bool ScanLibrary(string text, int mustFind, out int maxKey, out int numbered, out bool haveCount)
        {
            maxKey = 0;
            numbered = 0;
            haveCount = false;
            var found = mustFind <= 0;
            int header = FindLine(text, 0, LibraryHeader);
            if (header < 0)
                return false;

            int i = LinePast(text, header);
            while (i < text.Length)
            {
                int contentEnd;
                string newline, raw = TakeLine(text, ref i, out contentEnd, out newline), trimmed = raw.Trim();
                if (IsSectionHeader(trimmed))
                    break;

                string key, value;
                if (!SplitKey(trimmed, out key, out value))
                    continue;
                if (IsCount(key))
                {
                    haveCount = true;
                    continue;
                }

                int number;
                if (!int.TryParse(key, out number) || number <= 0)
                    continue;
                numbered++;
                if (number > maxKey)
                    maxKey = number;
                if (number == mustFind)
                    found = true;
            }
            return found;
        }

        static string WriteLibrary(string text, bool haveCount, int newCount, int newKey, string gpsLine, int dropKey)
        {
            var sb = new StringBuilder(text.Length + 48);
            bool inSection = false, dropped = dropKey <= 0, wrotePoint = gpsLine == null;
            int i = 0;
            while (i < text.Length)
            {
                int contentEnd;
                string newline, raw = TakeLine(text, ref i, out contentEnd, out newline), trimmed = raw.Trim();
                if (!inSection)
                {
                    sb.Append(raw);
                    sb.Append(newline);
                    if (trimmed == LibraryHeader)
                    {
                        inSection = true;
                        if (!haveCount)
                        {
                            sb.Append("Count=");
                            sb.Append(newCount);
                            sb.Append('\n');
                        }
                    }
                    continue;
                }

                if (IsSectionHeader(trimmed))
                {
                    AppendPoint(sb, newKey, gpsLine, ref wrotePoint);
                    if (!dropped || !wrotePoint)
                        return null;
                    sb.Append(raw);
                    sb.Append(newline);
                    if (i < text.Length)
                        sb.Append(text, i, text.Length - i);
                    return sb.ToString();
                }

                string key, value;
                if (SplitKey(trimmed, out key, out value) && IsCount(key))
                {
                    sb.Append("Count=");
                    sb.Append(newCount);
                    if (newline.Length == 0)
                        sb.Append('\n');
                    else
                        sb.Append(newline);
                    continue;
                }

                int number;
                if (!dropped && SplitKey(trimmed, out key, out value) && int.TryParse(key, out number) && number == dropKey)
                {
                    dropped = true;
                    continue;
                }

                sb.Append(raw);
                sb.Append(newline);
            }

            if (inSection)
                AppendPoint(sb, newKey, gpsLine, ref wrotePoint);
            if (!dropped || !wrotePoint)
                return null;
            return sb.ToString();
        }

        static string AppendLibrary(string text, string gpsLine)
        {
            var sb = new StringBuilder(text.Length + gpsLine.Length + 32);
            if (text.Length > 0)
            {
                sb.Append(text);
                if (text[text.Length - 1] != '\n')
                    sb.Append('\n');
            }
            sb.Append(LibraryHeader);
            sb.Append("\nCount=1\n1=");
            sb.Append(gpsLine);
            sb.Append('\n');
            return sb.ToString();
        }

        static void AppendPoint(StringBuilder sb, int newKey, string gpsLine, ref bool wrotePoint)
        {
            if (wrotePoint || gpsLine == null)
                return;
            sb.Append(newKey);
            sb.Append('=');
            sb.Append(gpsLine);
            sb.Append('\n');
            wrotePoint = true;
        }

        static bool TryParsePoint(string line, out string name, out double x, out double y, out double z)
        {
            name = "";
            x = 0;
            y = 0;
            z = 0;
            if (Hlp.E(line))
                return false;

            var parts = line.Split(':');
            if (parts.Length < 5 || parts[0] != "GPS")
                return false;

            name = parts[1].Trim();
            if (name.Length == 0)
                return false;
            if (!double.TryParse(parts[2].Trim(), out x))
                return false;
            if (!double.TryParse(parts[3].Trim(), out y))
                return false;
            if (!double.TryParse(parts[4].Trim(), out z))
                return false;
            return true;
        }

        static bool SplitKey(string trimmed, out string key, out string value)
        {
            key = "";
            value = "";
            int eq = trimmed.IndexOf('=');
            if (eq <= 0)
                return false;
            key = trimmed.Substring(0, eq).Trim();
            value = trimmed.Substring(eq + 1).Trim();
            return key.Length > 0;
        }

        static bool TryNumberKey(string trimmed, out string key, out string value, out int number)
        {
            key = "";
            value = "";
            number = 0;
            if (!SplitKey(trimmed, out key, out value))
                return false;
            if (IsCount(key))
                return false;
            return int.TryParse(key, out number) && number > 0;
        }

        static bool IsCount(string key) => Hlp.Eq(key, "Count");

        static bool IsSectionHeader(string trimmed)
        {
            return trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']';
        }

        void InsertSorted(GpsWaypoint wp)
        {
            int at = items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Key > wp.Key)
                {
                    at = i;
                    break;
                }
            }
            items.Insert(at, wp);
        }

        public bool HasName(string name)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Name == name)
                    return true;
            }
            return false;
        }

        static int FindLine(string text, int from, string marker)
        {
            int i = from;
            if (i < 0)
                i = 0;
            while (i < text.Length)
            {
                int contentEnd = i;
                while (contentEnd < text.Length && text[contentEnd] != '\n' && text[contentEnd] != '\r')
                    contentEnd++;
                if (LineEquals(text, i, contentEnd, marker))
                    return i;
                i = contentEnd;
                if (i < text.Length && text[i] == '\r')
                    i++;
                if (i < text.Length && text[i] == '\n')
                    i++;
            }
            return -1;
        }

        static bool LineEquals(string text, int start, int end, string marker)
        {
            while (start < end && text[start] == ' ')
                start++;
            while (end > start && text[end - 1] == ' ')
                end--;
            if (end - start != marker.Length)
                return false;
            for (int i = 0; i < marker.Length; i++)
            {
                if (text[start + i] != marker[i])
                    return false;
            }
            return true;
        }

        static int LinePast(string text, int lineStart)
        {
            int i = lineStart;
            while (i < text.Length && text[i] != '\n' && text[i] != '\r')
                i++;
            if (i < text.Length && text[i] == '\r')
                i++;
            if (i < text.Length && text[i] == '\n')
                i++;
            return i;
        }
    }
}
