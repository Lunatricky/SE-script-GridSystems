using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    partial class Program
    {
        const string S = "GimbalCockpit";
        readonly MyIni ini = new MyIni();

        string cockpitTag, referenceTag, groupName, lcdTag;
        bool requirePilot, enableGyros, enableThrusters, thrustShipFrame;
        double deadzoneDeg, kp, kd, maxGyroRpm, dampenerGain;

        void LoadConfig()
        {
            MyIniParseResult res;
            if (!ini.TryParse(Me.CustomData, out res)) { ini.Clear(); lastMsg = "CustomData parse error, using defaults"; }
            cockpitTag = ini.Get(S, "CockpitTag").ToString("[Gimbal Cockpit]");
            referenceTag = ini.Get(S, "ReferenceTag").ToString("[Gimbal Ref]");
            groupName = ini.Get(S, "GroupName").ToString("Gimbal Cockpit");
            requirePilot = ini.Get(S, "RequirePilot").ToBoolean(true);
            enableGyros = ini.Get(S, "EnableGyros").ToBoolean(true);
            enableThrusters = ini.Get(S, "EnableThrusters").ToBoolean(true);
            thrustShipFrame = ini.Get(S, "ThrustFrame").ToString("Cockpit").Trim().ToUpper() == "SHIP";
            deadzoneDeg = ini.Get(S, "DeadzoneDeg").ToDouble(1.0);
            kp = ini.Get(S, "Kp").ToDouble(4.0);
            kd = ini.Get(S, "Kd").ToDouble(1.5);
            maxGyroRpm = ini.Get(S, "MaxGyroRpm").ToDouble(30.0);
            dampenerGain = ini.Get(S, "DampenerGain").ToDouble(1.0);
            lcdTag = ini.Get(S, "LcdTag").ToString("[Gimbal LCD]");
            SaveConfig();
        }

        void SaveConfig()
        {
            ini.Set(S, "CockpitTag", cockpitTag);
            ini.Set(S, "ReferenceTag", referenceTag);
            ini.Set(S, "GroupName", groupName);
            ini.Set(S, "RequirePilot", requirePilot);
            ini.Set(S, "EnableGyros", enableGyros);
            ini.Set(S, "EnableThrusters", enableThrusters);
            ini.Set(S, "ThrustFrame", thrustShipFrame ? "Ship" : "Cockpit");
            ini.Set(S, "DeadzoneDeg", deadzoneDeg);
            ini.Set(S, "Kp", kp);
            ini.Set(S, "Kd", kd);
            ini.Set(S, "MaxGyroRpm", maxGyroRpm);
            ini.Set(S, "DampenerGain", dampenerGain);
            ini.Set(S, "LcdTag", lcdTag);
            ini.SetComment(S, "CockpitTag", "Name tag of the seat on the gimbal subgrid");
            ini.SetComment(S, "ReferenceTag", "Name tag of the main-grid controller (Remote Control best)");
            ini.SetComment(S, "GroupName", "Optional group holding the cockpit and/or reference");
            ini.SetComment(S, "RequirePilot", "Only steer while someone sits in the gimbal cockpit");
            ini.SetComment(S, "ThrustFrame", "Cockpit = WASD follows where the ball faces, Ship = main grid axes");
            ini.SetComment(S, "DeadzoneDeg", "Angle error ignored, in degrees");
            ini.SetComment(S, "Kp", "PD gains: Kp turns harder toward the cockpit, Kd damps overshoot");
            ini.SetComment(S, "MaxGyroRpm", "Gyro rate cap (RPM)");
            ini.SetComment(S, "DampenerGain", "Braking strength of the script's dampeners (1/s)");
            ini.SetComment(S, "LcdTag", "Optional status LCD name tag");
            string t = ini.ToString();
            if (Me.CustomData != t) Me.CustomData = t;
        }
    }
}
