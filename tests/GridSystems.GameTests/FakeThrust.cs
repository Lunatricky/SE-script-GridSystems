using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using VRage.Game;
using VRage.Game.Components.Interfaces;
using VRage.Game.ModAPI.Ingame;
using VRage.ObjectBuilders;
using VRageMath;

namespace GridSystems.GameTests
{
    // Thruster stand-in. ApplyVelocityControl reads orientation and writes the override percentage.
    sealed class FakeThrust : IMyThrust
    {
        public MatrixD Orient;
        public float MaxForce;
        float _pct;
        float _newtons;

        public FakeThrust(MatrixD orient, float maxForce)
        {
            Orient = orient;
            MaxForce = maxForce;
        }

        public Vector3D PushDir { get { return -Orient.Forward; } }

        public float ThrustOverride { get { return _newtons; } set { _newtons = value; } }
        public float ThrustOverridePercentage { get { return _pct; } set { _pct = value; } }
        public float MaxThrust { get { return MaxForce; } }
        public float MaxEffectiveThrust { get { return MaxForce; } }
        public float CurrentThrust { get { return MaxForce * _pct; } }
        public float CurrentThrustPercentage { get { return _pct; } }
        public Vector3I GridThrustDirection { get { return Vector3I.Zero; } }
        public bool Enabled { get { return true; } set { } }
        public void RequestEnable(bool enable) { }
        public string CustomName { get { return ""; } set { } }
        public string CustomNameWithFaction { get { return ""; } }
        public string DetailedInfo { get { return ""; } }
        public string CustomInfo { get { return ""; } }
        public string CustomData { get { return ""; } set { } }
        public bool ShowOnHUD { get { return false; } set { } }
        public bool ShowInTerminal { get { return false; } set { } }
        public bool ShowInToolbarConfig { get { return false; } set { } }
        public bool ShowInInventory { get { return false; } set { } }
        public bool HasLocalPlayerAccess() { return true; }
        public bool HasPlayerAccess(long playerId, MyRelationsBetweenPlayerAndBlock defaultNoUser) { return true; }
        public bool HasNobodyPlayerAccessToBlock() { return true; }
        public bool HasPlayerAccessWithNobodyCheck(long playerId, bool isForPB) { return true; }
        public void SetCustomName(string text) { }
        public void SetCustomName(StringBuilder text) { }
        public void GetActions(List<ITerminalAction> resultList, Func<ITerminalAction, bool> collect) { }
        public void SearchActionsOfName(string name, List<ITerminalAction> resultList, Func<ITerminalAction, bool> collect) { }
        public ITerminalAction GetActionWithName(string name) { return null; }
        public ITerminalProperty GetProperty(string id) { return null; }
        public void GetProperties(List<ITerminalProperty> resultList, Func<ITerminalProperty, bool> collect) { }
        public bool IsSameConstructAs(IMyTerminalBlock other) { return true; }
        public SerializableDefinitionId BlockDefinition { get { return default(SerializableDefinitionId); } }
        public IMyCubeGrid CubeGrid { get { return null; } }
        public string DefinitionDisplayNameText { get { return ""; } }
        public float DisassembleRatio { get { return 0f; } }
        public string DisplayNameText { get { return ""; } }
        public bool IsBeingHacked { get { return false; } }
        public bool IsFunctional { get { return true; } }
        public bool IsWorking { get { return true; } }
        public Vector3I Max { get { return Vector3I.Zero; } }
        public float Mass { get { return 1f; } }
        public Vector3I Min { get { return Vector3I.Zero; } }
        public int NumberInGrid { get { return 0; } }
        public MyBlockOrientation Orientation { get { return default(MyBlockOrientation); } }
        public long OwnerId { get { return 0; } }
        public Vector3I Position { get { return Vector3I.Zero; } }
        public string GetOwnerFactionTag() { return ""; }
        public MyRelationsBetweenPlayerAndBlock GetPlayerRelationToOwner() { return MyRelationsBetweenPlayerAndBlock.Owner; }
        public MyRelationsBetweenPlayerAndBlock GetUserRelationToOwner(long playerId, MyRelationsBetweenPlayerAndBlock defaultNoUser) { return MyRelationsBetweenPlayerAndBlock.Owner; }
        public void UpdateIsWorking() { }
        public void UpdateVisual() { }
        public IMyEntityComponentContainer Components { get { return null; } }
        public long EntityId { get { return 1; } }
        public string Name { get { return ""; } }
        public string DisplayName { get { return ""; } }
        public bool HasInventory { get { return false; } }
        public int InventoryCount { get { return 0; } }
        public bool Closed { get { return false; } }
        public BoundingBoxD WorldAABB { get { return default(BoundingBoxD); } }
        public BoundingBoxD WorldAABBHr { get { return default(BoundingBoxD); } }
        public MatrixD WorldMatrix { get { return Orient; } }
        public BoundingSphereD WorldVolume { get { return default(BoundingSphereD); } }
        public BoundingSphereD WorldVolumeHr { get { return default(BoundingSphereD); } }
        public IMyInventory GetInventory() { return null; }
        public IMyInventory GetInventory(int index) { return null; }
        public Vector3D GetPosition() { return Orient.Translation; }
    }
}
