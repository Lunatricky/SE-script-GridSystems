using System;
using VRageMath;

namespace IngameScript
{
    static class AmsProtocol
    {
        public const string DefaultTag = "AMS_V1";

        public const string MsgReg = "REG";
        public const string MsgJob = "JOB";
        public const string MsgAck = "ACK";
        public const string MsgStat = "STAT";
        public const string MsgDockReq = "DREQ";
        public const string MsgDockBcn = "DBCN";
        public const string MsgRecall = "RCL";
        public const string MsgStop = "STP";

        public static string FmtD(double v)
        {
            return v.ToString("0.###");
        }

        public static bool TryParseDouble(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return double.TryParse(s, out v);
        }

        public static bool TryParseLong(string s, out long v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return long.TryParse(s, out v);
        }

        public static bool TryParseInt(string s, out int v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return int.TryParse(s, out v);
        }

        public static string SanitizeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Miner";
            string r = s.Replace('|', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();
            return r.Length > 24 ? r.Substring(0, 24) : (r.Length == 0 ? "Miner" : r);
        }

        public static string EncodeReg(int seq, long workerPbId, long workerGridId, long dockConnId, int stateCode, int battPct, int h2Pct, int drillPct, string name)
        {
            return MsgReg + "|" + seq + "|" + workerPbId + "|" + workerGridId + "|" + dockConnId + "|" + stateCode + "|" + battPct + "|" + h2Pct + "|" + drillPct + "|" + SanitizeName(name);
        }

        public static string EncodeJob(int seq, int jobId, long motherPbId, Vector3D hit, Vector3D dir, double maxDepth, double standoff, long motherConnId)
        {
            return MsgJob + "|" + seq + "|" + jobId + "|" + motherPbId + "|"
                + FmtD(hit.X) + "|" + FmtD(hit.Y) + "|" + FmtD(hit.Z) + "|"
                + FmtD(dir.X) + "|" + FmtD(dir.Y) + "|" + FmtD(dir.Z) + "|"
                + FmtD(maxDepth) + "|" + FmtD(standoff) + "|" + motherConnId;
        }

        public static string EncodeAck(int seq, int jobId, long workerGridId, int stateCode)
        {
            return MsgAck + "|" + seq + "|" + jobId + "|" + workerGridId + "|" + stateCode;
        }

        public static string EncodeStat(int seq, long workerGridId, int stateCode, int rtbCode, int shaftIdx, double depthM, int drillPct, int battPct, int h2Pct)
        {
            return MsgStat + "|" + seq + "|" + workerGridId + "|" + stateCode + "|" + rtbCode + "|" + shaftIdx + "|" + FmtD(depthM) + "|" + drillPct + "|" + battPct + "|" + h2Pct;
        }

        public static string EncodeDockReq(int seq, long workerGridId, int rtbCode)
        {
            return MsgDockReq + "|" + seq + "|" + workerGridId + "|" + rtbCode;
        }

        public static string EncodeDockBcn(int seq, Vector3D pos, Vector3D fwd, Vector3D up, Vector3D vel, double angSpeed, int readyFlag)
        {
            return MsgDockBcn + "|" + seq + "|"
                + FmtD(pos.X) + "|" + FmtD(pos.Y) + "|" + FmtD(pos.Z) + "|"
                + FmtD(fwd.X) + "|" + FmtD(fwd.Y) + "|" + FmtD(fwd.Z) + "|"
                + FmtD(up.X) + "|" + FmtD(up.Y) + "|" + FmtD(up.Z) + "|"
                + FmtD(vel.X) + "|" + FmtD(vel.Y) + "|" + FmtD(vel.Z) + "|"
                + FmtD(angSpeed) + "|" + readyFlag;
        }

        public static string EncodeCmd(string kind, int seq, long targetWorkerPbId)
        {
            return kind + "|" + seq + "|" + targetWorkerPbId;
        }

        public static string StateCodeLabel(int code)
        {
            switch (code)
            {
                case 0: return "Idle";
                case 1: return "Docked";
                case 2: return "Undocking";
                case 3: return "Transit";
                case 4: return "Aligning";
                case 5: return "Boring";
                case 6: return "Mining";
                case 7: return "Ejecting";
                case 8: return "BackingOut";
                case 9: return "ReqDock";
                case 10: return "ToMother";
                case 11: return "Approach";
                case 12: return "Shadowing";
                case 13: return "FinalDock";
                case 14: return "Stopped";
                default: return "Unknown";
            }
        }

        public static string RtbCodeLabel(int code)
        {
            switch (code)
            {
                case 0: return "None";
                case 1: return "Cargo Full";
                case 2: return "Vein Exhausted";
                case 3: return "No Ore Found";
                case 4: return "Low Battery";
                case 5: return "Low Hydrogen";
                case 6: return "Block Damaged";
                case 7: return "Recalled";
                case 8: return "Stuck";
                case 9: return "Manual Dock";
                default: return "RTB";
            }
        }
    }
}
