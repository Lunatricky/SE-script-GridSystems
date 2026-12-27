using System;
using System.Text;
using VRageMath;

namespace IngameScript
{
    // Current shaft only. The mother owns the lattice and sends the next cell.
    sealed class VeinPlanner
    {
        public Vector3D OriginHit;
        public Vector3D DigDir;
        public Vector3D RightAxis;
        public Vector3D UpAxis;
        public Vector3D MotherUp;
        public double SpacingX = 3.2;
        public double SpacingY = 3.2;
        public bool HexPacking = true;
        public double RowShiftX, ColShiftY;
        public double StandoffDist = 16.0;
        public double SafeStandoff = 16.0;
        public double MaxDepth = 10.0;

        public int CurrentQ;
        public int CurrentR;
        public int ShaftIndex;
        public double MinOreStartDepth = -9999.0;
        public double MaxOreEndDepth = -9999.0;

        bool _hasFrame;
        bool _hasShaft;

        public bool HasOreStartDepth { get { return MinOreStartDepth > -9000.0; } }
        public bool HasOreEndDepth { get { return MaxOreEndDepth > -9000.0; } }
        public bool HasPlan { get { return _hasFrame && DigDir.LengthSquared() > 0.5; } }
        public bool HasShaft { get { return HasPlan && _hasShaft && ShaftIndex > 0; } }

        public double EffectiveSearchDepth
        {
            get { return HasOreEndDepth && MaxOreEndDepth > MaxDepth ? MaxOreEndDepth : MaxDepth; }
        }

        public void NoteOreDepth(double depth)
        {
            if (depth <= -9000.0) return;
            if (!HasOreStartDepth || depth < MinOreStartDepth)
                MinOreStartDepth = depth;
            if (!HasOreEndDepth || depth > MaxOreEndDepth)
                MaxOreEndDepth = depth;
        }

        public void Clear()
        {
            _hasFrame = false;
            _hasShaft = false;
            OriginHit = Vector3D.Zero;
            DigDir = Vector3D.Zero;
            RightAxis = Vector3D.Zero;
            UpAxis = Vector3D.Zero;
            MotherUp = Vector3D.Zero;
            CurrentQ = 0;
            CurrentR = 0;
            ShaftIndex = 0;
            MinOreStartDepth = -9999.0;
            MaxOreEndDepth = -9999.0;
            SafeStandoff = 16.0;
        }

        public bool MatchesTarget(Vector3D hit, Vector3D digDir)
        {
            if (!HasPlan || digDir.LengthSquared() < 0.01) return false;
            Vector3D nd = Vector3D.Normalize(digDir);
            return Vector3D.DistanceSquared(OriginHit, hit) <= 4.0 && Vector3D.Dot(DigDir, nd) > 0.999;
        }

        public void SetMotherUp(Vector3D motherUp)
        {
            MotherUp = motherUp.LengthSquared() > 1e-4 ? Vector3D.Normalize(motherUp) : Vector3D.Zero;
            if (DigDir.LengthSquared() > 0.5) ComputeAxes();
        }

        void ComputeAxes()
        {
            if (MotherUp.LengthSquared() > 1e-4)
            {
                Vector3D projUp = MotherUp - DigDir * Vector3D.Dot(MotherUp, DigDir);
                if (projUp.LengthSquared() > 1e-4)
                {
                    UpAxis = Vector3D.Normalize(projUp);
                    RightAxis = Vector3D.Normalize(Vector3D.Cross(DigDir, UpAxis));
                    return;
                }
            }
            Vector3D upRef = Math.Abs(Vector3D.Dot(DigDir, Vector3D.Up)) < 0.9 ? Vector3D.Up : Vector3D.Right;
            RightAxis = Vector3D.Normalize(Vector3D.Cross(DigDir, upRef));
            UpAxis = Vector3D.Normalize(Vector3D.Cross(RightAxis, DigDir));
        }

        public void Reset(Vector3D hit, Vector3D digDir, double spacingX, double spacingY, bool hexPacking, double standoff, double maxDepth, Vector3D motherUp)
        {
            OriginHit = hit;
            DigDir = Vector3D.Normalize(digDir);
            SpacingX = spacingX > 1.5 ? spacingX : 3.2;
            SpacingY = spacingY > 1.5 ? spacingY : 3.2;
            HexPacking = hexPacking;
            StandoffDist = standoff > 6.0 ? standoff : 16.0;
            MaxDepth = maxDepth >= 5.0 ? maxDepth : 10.0;
            MotherUp = motherUp.LengthSquared() > 1e-4 ? Vector3D.Normalize(motherUp) : Vector3D.Zero;
            ComputeAxes();
            CurrentQ = 0;
            CurrentR = 0;
            ShaftIndex = 0;
            _hasFrame = true;
            _hasShaft = false;
            MinOreStartDepth = -9999.0;
            MaxOreEndDepth = -9999.0;
            SafeStandoff = StandoffDist;
        }

        public void Assign(int q, int r, int index)
        {
            CurrentQ = q;
            CurrentR = r;
            ShaftIndex = index > 0 ? index : 1;
            _hasFrame = true;
            _hasShaft = true;
        }

        public void ClearShaft()
        {
            _hasShaft = false;
            ShaftIndex = 0;
        }

        public void Serialize(StringBuilder sb)
        {
            if (!HasPlan) return;
            sb.Append("S|")
              .Append(AmsProtocol.FmtD(OriginHit.X)).Append('|')
              .Append(AmsProtocol.FmtD(OriginHit.Y)).Append('|')
              .Append(AmsProtocol.FmtD(OriginHit.Z)).Append('|')
              .Append(DigDir.X.ToString("0.#####")).Append('|')
              .Append(DigDir.Y.ToString("0.#####")).Append('|')
              .Append(DigDir.Z.ToString("0.#####")).Append('|')
              .Append(AmsProtocol.FmtD(SpacingX)).Append('|')
              .Append(AmsProtocol.FmtD(SpacingY)).Append('|')
              .Append(HexPacking ? 1 : 0).Append('|')
              .Append(AmsProtocol.FmtD(StandoffDist)).Append('|')
              .Append(AmsProtocol.FmtD(MaxDepth)).Append('|')
              .Append(CurrentQ).Append('|')
              .Append(CurrentR).Append('|')
              .Append(ShaftIndex).Append('|')
              .Append(_hasShaft ? 1 : 0).Append('|')
              .Append(AmsProtocol.FmtD(MinOreStartDepth)).Append('|')
              .Append(AmsProtocol.FmtD(MaxOreEndDepth)).Append('|')
              .Append(AmsProtocol.FmtD(SafeStandoff)).Append('|')
              .Append(AmsProtocol.FmtD(RowShiftX)).Append('|').Append(AmsProtocol.FmtD(ColShiftY)).Append('\n');
        }

        public bool DeserializeLine(string line)
        {
            string[] p = line.Split('|');
            if (p.Length < 18 || p[0] != "S") return false;
            double ox, oy, oz, dx, dy, dz, sx, sy, standoff, maxDepth, minOre, maxOre, safe;
            int hex, q, r, idx, hasShaft;
            if (!AmsProtocol.TryParseDouble(p[1], out ox)) return false;
            if (!AmsProtocol.TryParseDouble(p[2], out oy)) return false;
            if (!AmsProtocol.TryParseDouble(p[3], out oz)) return false;
            if (!AmsProtocol.TryParseDouble(p[4], out dx)) return false;
            if (!AmsProtocol.TryParseDouble(p[5], out dy)) return false;
            if (!AmsProtocol.TryParseDouble(p[6], out dz)) return false;
            if (!AmsProtocol.TryParseDouble(p[7], out sx)) return false;
            if (!AmsProtocol.TryParseDouble(p[8], out sy)) return false;
            if (!AmsProtocol.TryParseInt(p[9], out hex)) return false;
            if (!AmsProtocol.TryParseDouble(p[10], out standoff)) return false;
            if (!AmsProtocol.TryParseDouble(p[11], out maxDepth)) return false;
            if (!AmsProtocol.TryParseInt(p[12], out q)) return false;
            if (!AmsProtocol.TryParseInt(p[13], out r)) return false;
            if (!AmsProtocol.TryParseInt(p[14], out idx)) return false;
            if (!AmsProtocol.TryParseInt(p[15], out hasShaft)) return false;
            if (!AmsProtocol.TryParseDouble(p[16], out minOre)) return false;
            if (!AmsProtocol.TryParseDouble(p[17], out maxOre)) return false;
            Vector3D dir = new Vector3D(dx, dy, dz);
            if (dir.LengthSquared() < 0.01) return false;
            OriginHit = new Vector3D(ox, oy, oz);
            DigDir = Vector3D.Normalize(dir);
            SpacingX = sx > 1.5 ? sx : 3.2;
            SpacingY = sy > 1.5 ? sy : 3.2;
            HexPacking = hex != 0;
            StandoffDist = standoff > 6.0 ? standoff : 16.0;
            MaxDepth = maxDepth >= 5.0 ? maxDepth : 10.0;
            CurrentQ = q;
            CurrentR = r;
            ShaftIndex = idx;
            _hasFrame = true;
            _hasShaft = hasShaft != 0 && idx > 0;
            MinOreStartDepth = minOre > -9000.0 ? minOre : -9999.0;
            MaxOreEndDepth = maxOre > -9000.0 ? maxOre : -9999.0;
            SafeStandoff = StandoffDist;
            if (p.Length >= 19 && AmsProtocol.TryParseDouble(p[18], out safe) && safe > SafeStandoff && safe <= 150.0)
                SafeStandoff = safe;
            double rs, cs;
            RowShiftX = p.Length >= 20 && AmsProtocol.TryParseDouble(p[19], out rs) ? rs : 0.0;
            ColShiftY = p.Length >= 21 && AmsProtocol.TryParseDouble(p[20], out cs) ? cs : 0.0;
            ComputeAxes();
            return true;
        }

        public Vector3D CurrentEntryPos()
        {
            double x, y;
            if (HexPacking)
            {
                x = SpacingX * (CurrentQ + 0.5 * CurrentR);
                if ((CurrentR & 1) != 0) x += RowShiftX;
                y = SpacingY * (0.8660254 * CurrentR);
                if ((CurrentQ & 1) != 0) y += ColShiftY;
            }
            else
            {
                x = SpacingX * CurrentQ;
                if ((CurrentR & 1) != 0) x += RowShiftX;
                y = SpacingY * CurrentR;
                if ((CurrentQ & 1) != 0) y += ColShiftY;
            }
            return OriginHit + RightAxis * x + UpAxis * y;
        }

        public bool ExpandSafeStandoff(double requiredStandoff)
        {
            double clamped = FlightMath.Clamp(requiredStandoff, StandoffDist, 150.0);
            if (clamped > SafeStandoff + 0.25)
            {
                SafeStandoff = clamped;
                return true;
            }
            return false;
        }

        public Vector3D CurrentStandoffPos()
        {
            double s = SafeStandoff > StandoffDist ? SafeStandoff : StandoffDist;
            return CurrentEntryPos() - DigDir * s;
        }
    }
}
