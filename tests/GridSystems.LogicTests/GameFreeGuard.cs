using System;
using System.IO;
using System.Text;

namespace GridSystems.LogicTests
{
    static class GameFreeGuard
    {
        static readonly string[] GameNamespaces = new string[]
        {
            "VRageMath",
            "VRageRender",
            "VRage",
            "Sandbox",
            "SpaceEngineers",
            "Malware"
        };

        public static string FindGameNamespaceUse(string source)
        {
            if (source == null) return null;
            string stripped = StripCommentsAndStrings(source);
            int i = 0;
            int line = 1;
            while (i < stripped.Length)
            {
                if (stripped[i] == '\n')
                {
                    line++;
                    i++;
                    continue;
                }

                if (IsUsingAt(stripped, i))
                {
                    string hit = MatchUsing(stripped, i);
                    if (hit != null) return "line " + line + ": " + hit;
                }

                string qualified = MatchQualified(stripped, i);
                if (qualified != null) return "line " + line + ": " + qualified;

                i++;
            }
            return null;
        }

        public static string StripCommentsAndStrings(string source)
        {
            StringBuilder sb = new StringBuilder(source.Length);
            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    sb.Append(' ');
                    sb.Append(' ');
                    i += 2;
                    while (i < source.Length && source[i] != '\n')
                    {
                        sb.Append(' ');
                        i++;
                    }
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    sb.Append(' ');
                    sb.Append(' ');
                    i += 2;
                    while (i < source.Length)
                    {
                        if (source[i] == '\n') sb.Append('\n');
                        else sb.Append(' ');
                        if (source[i] == '*' && i + 1 < source.Length && source[i + 1] == '/')
                        {
                            sb.Append(' ');
                            i += 2;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    sb.Append(' ');
                    sb.Append(' ');
                    i += 2;
                    while (i < source.Length)
                    {
                        if (source[i] == '"')
                        {
                            if (i + 1 < source.Length && source[i + 1] == '"')
                            {
                                sb.Append(' ');
                                sb.Append(' ');
                                i += 2;
                                continue;
                            }
                            sb.Append(' ');
                            i++;
                            break;
                        }
                        if (source[i] == '\n') sb.Append('\n');
                        else sb.Append(' ');
                        i++;
                    }
                    continue;
                }

                if (c == '"')
                {
                    sb.Append(' ');
                    i++;
                    while (i < source.Length)
                    {
                        if (source[i] == '\\' && i + 1 < source.Length)
                        {
                            sb.Append(' ');
                            if (source[i + 1] == '\n') sb.Append('\n');
                            else sb.Append(' ');
                            i += 2;
                            continue;
                        }
                        if (source[i] == '"')
                        {
                            sb.Append(' ');
                            i++;
                            break;
                        }
                        if (source[i] == '\n') sb.Append('\n');
                        else sb.Append(' ');
                        i++;
                    }
                    continue;
                }

                if (c == '\'')
                {
                    sb.Append(' ');
                    i++;
                    while (i < source.Length)
                    {
                        if (source[i] == '\\' && i + 1 < source.Length)
                        {
                            sb.Append(' ');
                            sb.Append(' ');
                            i += 2;
                            continue;
                        }
                        if (source[i] == '\'')
                        {
                            sb.Append(' ');
                            i++;
                            break;
                        }
                        if (source[i] == '\n') sb.Append('\n');
                        else sb.Append(' ');
                        i++;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        static bool IsUsingAt(string text, int i)
        {
            if (!StartsWithWord(text, i, "using")) return false;
            if (i > 0 && IsIdentChar(text[i - 1])) return false;
            return true;
        }

        static string MatchUsing(string text, int i)
        {
            int p = i + 5;
            p = SkipWs(text, p);
            if (StartsWithWord(text, p, "static"))
            {
                p += 6;
                p = SkipWs(text, p);
            }
            int aliasEnd = ReadIdentPath(text, p);
            int afterAlias = SkipWs(text, aliasEnd);
            if (afterAlias < text.Length && text[afterAlias] == '=')
            {
                p = SkipWs(text, afterAlias + 1);
            }
            string ns = ReadNamespaceHead(text, p);
            if (ns != null) return "using " + ns;
            return null;
        }

        static string MatchQualified(string text, int i)
        {
            if (i > 0 && IsIdentChar(text[i - 1])) return null;
            string ns = ReadNamespaceHead(text, i);
            if (ns == null) return null;
            int after = i + ns.Length;
            if (after < text.Length && text[after] == '.') return ns + ".";
            return null;
        }

        static string ReadNamespaceHead(string text, int i)
        {
            int n;
            for (n = 0; n < GameNamespaces.Length; n++)
            {
                string name = GameNamespaces[n];
                if (StartsWithWord(text, i, name)) return name;
            }
            return null;
        }

        static bool StartsWithWord(string text, int i, string word)
        {
            if (i < 0 || i + word.Length > text.Length) return false;
            int k;
            for (k = 0; k < word.Length; k++)
            {
                if (text[i + k] != word[k]) return false;
            }
            int after = i + word.Length;
            if (after < text.Length && IsIdentChar(text[after])) return false;
            return true;
        }

        static int ReadIdentPath(string text, int i)
        {
            int p = i;
            while (p < text.Length && (IsIdentChar(text[p]) || text[p] == '.')) p++;
            return p;
        }

        static int SkipWs(string text, int i)
        {
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\r' || text[i] == '\n'))
                i++;
            return i;
        }

        static bool IsIdentChar(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
        }

        // Reads every <Compile Include="..."> and <Compile Include='...'> path from csproj text.
        public static System.Collections.Generic.List<string> ReadCompileIncludes(string csprojText)
        {
            System.Collections.Generic.List<string> includes = new System.Collections.Generic.List<string>();
            if (csprojText == null) return includes;
            string marker = "<Compile Include=";
            int at = 0;
            while (at < csprojText.Length)
            {
                int start = csprojText.IndexOf(marker, at, StringComparison.Ordinal);
                if (start < 0) break;
                start += marker.Length;
                if (start >= csprojText.Length) break;
                char quote = csprojText[start];
                if (quote != '"' && quote != '\'')
                {
                    at = start;
                    continue;
                }
                int end = csprojText.IndexOf(quote, start + 1);
                if (end < 0) break;
                includes.Add(csprojText.Substring(start + 1, end - start - 1));
                at = end + 1;
            }
            return includes;
        }

        public static string FindLogicTestsCsproj(string startDir)
        {
            string dir = startDir;
            while (!string.IsNullOrEmpty(dir))
            {
                string direct = Path.Combine(dir, "GridSystems.LogicTests.csproj");
                if (File.Exists(direct)) return direct;
                string nested = Path.Combine(dir, "tests", "GridSystems.LogicTests", "GridSystems.LogicTests.csproj");
                if (File.Exists(nested)) return nested;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return null;
        }
    }
}
