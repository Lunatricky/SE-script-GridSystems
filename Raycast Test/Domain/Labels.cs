using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        // Explicit label map (no enum ToString on output text).
        static string TypeLabel(MyDetectedEntityType t)
        {
            switch (t)
            {
                case MyDetectedEntityType.Asteroid: return "asteroid";
                case MyDetectedEntityType.Planet: return "planet";
                case MyDetectedEntityType.LargeGrid: return "large grid";
                case MyDetectedEntityType.SmallGrid: return "small grid";
                case MyDetectedEntityType.CharacterHuman: return "player";
                case MyDetectedEntityType.CharacterOther: return "character";
                case MyDetectedEntityType.FloatingObject: return "floating object";
                case MyDetectedEntityType.Meteor: return "meteor";
                case MyDetectedEntityType.Missile: return "missile";
                case MyDetectedEntityType.None: return "none";
                default: return "unknown";
            }
        }
    }
}
