namespace IngameScript
{
    // Test-only stand-in for the generated AMSW/Version.cs stamp.
    // This project skips stamp generation (RootNamespace is not IngameScript)
    // but still compiles AMSW/Program.cs, which references GsStamp.
    // The script Version.cs is not compiled here, so this does not collide
    // when a script build has already generated the real stamp.
    partial class Program
    {
        const string GsStamp = "GS:test";
    }
}
