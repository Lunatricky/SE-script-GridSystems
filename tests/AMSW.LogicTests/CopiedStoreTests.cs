using System;
using System.Runtime.Serialization;
using NSubstitute;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Ingame;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        public class CopiedStoreTests
        {
            [Fact]
            public void CopiedStore_returns_true_when_storage_id_differs_from_Me()
            {
                Program program = CreateProgram(111, "I|222\nrest");
                Assert.True(program.CopiedStore());
            }

            [Fact]
            public void CopiedStore_returns_false_when_storage_id_matches_Me()
            {
                Program program = CreateProgram(111, "I|111\nrest");
                Assert.False(program.CopiedStore());
            }

            [Fact]
            public void Igc_setup_succeeds()
            {
                Program program = CreateProgram(111, "I|111\nrest");
                IMyGridProgram gridProgram = program;
                IMyIntergridCommunicationSystem igc = Substitute.For<IMyIntergridCommunicationSystem>();
                gridProgram.IGC_ContextGetter = delegate { return igc; };
                Assert.Same(igc, program.IGC);
                Console.WriteLine("IGC setup: yes");
            }

            static Program CreateProgram(long entityId, string storage)
            {
                Program program = (Program)FormatterServices.GetUninitializedObject(typeof(Program));
                IMyGridProgram gridProgram = program;

                Sandbox.ModAPI.Ingame.IMyProgrammableBlock me = Substitute.For<Sandbox.ModAPI.Ingame.IMyProgrammableBlock>();
                me.EntityId.Returns(entityId);

                gridProgram.Me = me;
                gridProgram.Storage = storage;
                return program;
            }
        }
    }

    // xUnit v2 does not discover a public nested class inside internal Program.
    // These facts call the nested tests so the suite still runs under dotnet test.
    public class CopiedStoreDiscoveryTests
    {
        readonly Program.CopiedStoreTests _inner = new Program.CopiedStoreTests();

        [Fact]
        public void CopiedStore_returns_true_when_storage_id_differs_from_Me()
        {
            _inner.CopiedStore_returns_true_when_storage_id_differs_from_Me();
        }

        [Fact]
        public void CopiedStore_returns_false_when_storage_id_matches_Me()
        {
            _inner.CopiedStore_returns_false_when_storage_id_matches_Me();
        }

        [Fact]
        public void Igc_setup_succeeds()
        {
            _inner.Igc_setup_succeeds();
        }
    }
}
