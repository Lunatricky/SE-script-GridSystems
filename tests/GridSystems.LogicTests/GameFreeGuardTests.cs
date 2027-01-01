using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class GameFreeGuardTests
    {
        const int MinimumLinkedFiles = 19;

        [Fact]
        public void Detector_flags_using_VRageMath()
        {
            Assert.NotNull(GameFreeGuard.FindGameNamespaceUse("using VRageMath;\n"));
        }

        [Fact]
        public void Detector_ignores_commented_using_VRageMath()
        {
            Assert.Null(GameFreeGuard.FindGameNamespaceUse("// using VRageMath;\n"));
        }

        [Fact]
        public void Detector_ignores_VRageMath_inside_a_string()
        {
            Assert.Null(GameFreeGuard.FindGameNamespaceUse("string s = \"VRageMath.\";\n"));
        }

        [Fact]
        public void Detector_ignores_Vector3D_as_an_enum_member()
        {
            Assert.Null(GameFreeGuard.FindGameNamespaceUse("enum ParamType { Vector3D }\n"));
        }

        [Fact]
        public void Detector_flags_using_static_and_alias()
        {
            Assert.NotNull(GameFreeGuard.FindGameNamespaceUse("using static VRageMath.MathHelper;\n"));
            Assert.NotNull(GameFreeGuard.FindGameNamespaceUse("using VM = VRageMath;\n"));
        }

        [Fact]
        public void Detector_flags_qualified_Sandbox_use()
        {
            Assert.NotNull(GameFreeGuard.FindGameNamespaceUse("Sandbox.ModAPI.Ingame.IMyTerminalBlock block;\n"));
        }

        [Fact]
        public void Detector_ignores_ParamType_Vector3D()
        {
            Assert.Null(GameFreeGuard.FindGameNamespaceUse("ParamType t = ParamType.Vector3D;\n"));
        }

        [Fact]
        public void Detector_reads_single_quoted_Compile_Include()
        {
            List<string> includes = GameFreeGuard.ReadCompileIncludes(
                "<Compile Include='..\\..\\Shared\\EscortProtocol.cs' Link='Linked\\Shared\\EscortProtocol.cs' />");
            Assert.Single(includes);
            Assert.Equal("..\\..\\Shared\\EscortProtocol.cs", includes[0]);
        }

        [Fact]
        public void Linked_game_free_files_use_no_game_namespace()
        {
            string csproj = GameFreeGuard.FindLogicTestsCsproj(AppDomain.CurrentDomain.BaseDirectory);
            Assert.False(string.IsNullOrEmpty(csproj), "GridSystems.LogicTests.csproj was not found from the test output folder");

            string projectDir = Path.GetDirectoryName(csproj);
            string text = File.ReadAllText(csproj);
            List<string> linked = ReadLinkedCompileIncludes(text, projectDir);
            Assert.True(linked.Count >= MinimumLinkedFiles,
                "Expected at least " + MinimumLinkedFiles + " linked files, found " + linked.Count);

            int i;
            for (i = 0; i < linked.Count; i++)
            {
                string path = linked[i];
                Assert.True(File.Exists(path), "Linked file missing: " + path);
                string source = File.ReadAllText(path);
                string hit = GameFreeGuard.FindGameNamespaceUse(source);
                Assert.True(hit == null, path + " " + hit);
            }
        }

        static List<string> ReadLinkedCompileIncludes(string csprojText, string projectDir)
        {
            List<string> linked = new List<string>();
            List<string> includes = GameFreeGuard.ReadCompileIncludes(csprojText);
            int i;
            for (i = 0; i < includes.Count; i++)
            {
                string include = includes[i];
                string combined = Path.GetFullPath(Path.Combine(projectDir, include.Replace('\\', Path.DirectorySeparatorChar)));
                string projectFull = Path.GetFullPath(projectDir);
                if (!combined.StartsWith(projectFull, StringComparison.OrdinalIgnoreCase))
                    linked.Add(combined);
            }
            return linked;
        }
    }
}
