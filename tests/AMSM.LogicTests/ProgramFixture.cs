using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using NSubstitute;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Builds Program without the constructor. Field initializers do not run, so each path
        // fills only the fields it uses. Readonly fields are set through reflection.
        sealed class ProgramFixture
        {
            public Program Program;
            public IMyGridProgram GridProgram;
            public Sandbox.ModAPI.Ingame.IMyProgrammableBlock Me;
            public IMyCubeGrid Grid;
            public Sandbox.ModAPI.Ingame.IMyGridTerminalSystem Gts;
            public IMyIntergridCommunicationSystem Igc;
            public IMyBroadcastListener Broadcast;
            public IMyUnicastListener Unicast;
            public MotherSettings Cfg;
            public MotherBlocks Blocks;
            public MotherLidar Lidar;
            public WorkerRegistry Registry;
            public ShaftPlan Plan;
            public RepeatIgcSender Tx;
            public IgcDedup Dedup;
            public SeatHold Hold;
            public List<VeinMark> Veins;
            public Queue<MyIGCMessage> BroadcastQueue;
            public Queue<MyIGCMessage> UnicastQueue;
            public Dictionary<long, Sandbox.ModAPI.Ingame.IMyTerminalBlock> BlocksById;

            public static ProgramFixture Create(long entityId, string storage)
            {
                ProgramFixture fx = new ProgramFixture();
                fx.Program = (Program)FormatterServices.GetUninitializedObject(typeof(Program));
                fx.GridProgram = fx.Program;
                fx.Cfg = new MotherSettings();
                fx.Blocks = new MotherBlocks();
                fx.Lidar = new MotherLidar();
                fx.Registry = new WorkerRegistry();
                fx.Plan = new ShaftPlan();
                fx.Tx = new RepeatIgcSender();
                fx.Dedup = new IgcDedup(64);
                fx.Veins = new List<VeinMark>(40);
                fx.BroadcastQueue = new Queue<MyIGCMessage>();
                fx.UnicastQueue = new Queue<MyIGCMessage>();
                fx.BlocksById = new Dictionary<long, Sandbox.ModAPI.Ingame.IMyTerminalBlock>();

                fx.Grid = Substitute.For<IMyCubeGrid>();
                fx.Grid.EntityId.Returns(333);
                fx.Grid.CustomName.Returns("Mother");

                fx.Me = Substitute.For<Sandbox.ModAPI.Ingame.IMyProgrammableBlock>();
                fx.Me.EntityId.Returns(entityId);
                fx.Me.CubeGrid.Returns(fx.Grid);
                fx.Me.GetPosition().Returns(new Vector3D(0, 0, 0));

                fx.Gts = Substitute.For<Sandbox.ModAPI.Ingame.IMyGridTerminalSystem>();
                fx.Gts.GetBlockWithId(Arg.Any<long>()).Returns(ci =>
                {
                    Sandbox.ModAPI.Ingame.IMyTerminalBlock block;
                    long id = ci.Arg<long>();
                    if (fx.BlocksById.TryGetValue(id, out block)) return block;
                    return null;
                });

                fx.Hold = new SeatHold(fx.Gts, fx.Me, "AMSM");

                fx.Broadcast = Substitute.For<IMyBroadcastListener>();
                fx.Broadcast.HasPendingMessage.Returns(ci => fx.BroadcastQueue.Count > 0);
                fx.Broadcast.AcceptMessage().Returns(ci => fx.BroadcastQueue.Dequeue());

                fx.Unicast = Substitute.For<IMyUnicastListener>();
                fx.Unicast.HasPendingMessage.Returns(ci => fx.UnicastQueue.Count > 0);
                fx.Unicast.AcceptMessage().Returns(ci => fx.UnicastQueue.Dequeue());

                fx.Igc = Substitute.For<IMyIntergridCommunicationSystem>();
                fx.Igc.RegisterBroadcastListener(Arg.Any<string>()).Returns(fx.Broadcast);
                fx.Igc.UnicastListener.Returns(fx.Unicast);

                fx.GridProgram.Me = fx.Me;
                fx.GridProgram.Storage = storage ?? "";
                fx.GridProgram.GridTerminalSystem = fx.Gts;
                fx.GridProgram.IGC_ContextGetter = delegate { return fx.Igc; };
                fx.GridProgram.Echo = delegate { };

                Set(fx.Program, "_cfg", fx.Cfg);
                Set(fx.Program, "_blocks", fx.Blocks);
                Set(fx.Program, "_lidar", fx.Lidar);
                Set(fx.Program, "_registry", fx.Registry);
                Set(fx.Program, "_plan", fx.Plan);
                Set(fx.Program, "_tx", fx.Tx);
                Set(fx.Program, "_dedup", fx.Dedup);
                Set(fx.Program, "_hold", fx.Hold);
                Set(fx.Program, "_veins", fx.Veins);
                Set(fx.Program, "_blkX", new System.Collections.Generic.List<double>(16));
                Set(fx.Program, "_blkY", new System.Collections.Generic.List<double>(16));
                Set(fx.Program, "_blkW", new System.Collections.Generic.List<WorkerEntry>(16));
                Set(fx.Program, "_blkOwner", new System.Collections.Generic.List<long>(16));
                fx.Program._shaftAllowed = new bool[0];
                fx.Program._unicastListener = fx.Unicast;
                fx.Program._lastAction = "Ready";
                Set(fx.Program, "_jobCounter", 1);
                Set(fx.Program, "_rate", new double[Program.OreCount]);
                return fx;
            }

            public void SetMePosition(double x, double y, double z)
            {
                Me.GetPosition().Returns(new Vector3D(x, y, z));
            }

            public static void Set(object target, string name, object value)
            {
                FieldInfo field = FindField(target.GetType(), name);
                if (field == null) throw new InvalidOperationException("missing field " + name);
                field.SetValue(target, value);
            }

            public static T Get<T>(object target, string name)
            {
                FieldInfo field = FindField(target.GetType(), name);
                if (field == null) throw new InvalidOperationException("missing field " + name);
                return (T)field.GetValue(target);
            }

            static FieldInfo FindField(Type type, string name)
            {
                while (type != null)
                {
                    FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    if (field != null) return field;
                    type = type.BaseType;
                }
                return null;
            }
        }
    }
}
