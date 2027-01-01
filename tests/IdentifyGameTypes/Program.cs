using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IdentifyGameTypes
{
    static class Program
    {
        static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.Error.WriteLine("Usage: IdentifyGameTypes <dll-directory> [type-full-name ...]");
                return 1;
            }

            string dir = args[0];
            if (!Directory.Exists(dir))
            {
                Console.Error.WriteLine("Directory not found: " + dir);
                return 1;
            }

            List<string> wanted = new List<string>();
            if (args.Length == 1)
            {
                wanted.Add("VRage.Game.ModAPI.Ingame.Utilities.MyIni");
                wanted.Add("VRageMath.Vector3D");
                wanted.Add("Sandbox.ModAPI.Ingame.MyGridProgram");
                wanted.Add("Sandbox.ModAPI.Ingame.IMyGridProgram");
                wanted.Add("Sandbox.ModAPI.Ingame.IMyProgrammableBlock");
                wanted.Add("Sandbox.ModAPI.Ingame.IMyIntergridCommunicationSystem");
            }
            else
            {
                for (int i = 1; i < args.Length; i++)
                    wanted.Add(args[i]);
            }

            string[] files = Directory.GetFiles(dir, "*.dll");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            int found = 0;
            for (int w = 0; w < wanted.Count; w++)
            {
                string typeName = wanted[w];
                bool hit = false;
                for (int f = 0; f < files.Length; f++)
                {
                    string assembly;
                    if (TryFindType(files[f], typeName, out assembly))
                    {
                        Console.WriteLine(typeName + " -> " + Path.GetFileName(files[f]) + " (assembly " + assembly + ")");
                        hit = true;
                        found++;
                        break;
                    }
                }
                if (!hit)
                    Console.WriteLine(typeName + " -> NOT FOUND");
            }

            return found == wanted.Count ? 0 : 2;
        }

        static bool TryFindType(string path, string fullName, out string assemblyName)
        {
            assemblyName = null;
            try
            {
                using (FileStream stream = File.OpenRead(path))
                using (PEReader pe = new PEReader(stream))
                {
                    if (!pe.HasMetadata)
                        return false;
                    MetadataReader reader = pe.GetMetadataReader();
                    assemblyName = reader.GetString(reader.GetAssemblyDefinition().Name);
                    foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
                    {
                        TypeDefinition type = reader.GetTypeDefinition(handle);
                        string name = reader.GetString(type.Name);
                        string ns = reader.GetString(type.Namespace);
                        string current = string.IsNullOrEmpty(ns) ? name : ns + "." + name;
                        if (current == fullName)
                            return true;
                    }
                }
            }
            catch (BadImageFormatException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            return false;
        }
    }
}
