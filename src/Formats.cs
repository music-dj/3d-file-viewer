using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class Formats
{
    public static readonly string[] Print = { "stl", "3mf", "obj", "amf", "ply", "gcode", "gco", "g" };
    public static readonly string[] Cad = { "step", "stp", "iges", "igs", "brep", "brp", "xbf", "fcstd", "ifc", "dxf", "nc", "ngc" };
    public static readonly string[] Scene = { "glb", "gltf", "fbx", "dae", "3ds", "off", "wrl", "vrml", "x", "drc", "usd", "usda", "usdc", "usdz", "abc" };
    public static readonly string[] Data = { "vtk", "vtp", "vtu", "pts", "pcd", "las", "laz" };
    public static readonly string[] All = Print.Concat(Cad).Concat(Scene).Concat(Data).ToArray();

    static readonly HashSet<string> gcode = new HashSet<string> { "gcode", "gco", "g", "nc", "ngc" };
    static readonly HashSet<string> cad = new HashSet<string> { "step", "stp", "iges", "igs", "brep", "brp", "xbf", "fcstd" };
    static readonly HashSet<string> yUp = new HashSet<string> { "glb", "gltf", "fbx", "dae", "wrl", "vrml", "x", "usd", "usda", "usdc", "usdz", "abc", "ifc" };

    public static string Ext(string path) { return Path.GetExtension(path).TrimStart('.').ToLowerInvariant(); }
    public static bool IsKnown(string path) { return Array.IndexOf(All, Ext(path)) >= 0; }
    public static bool IsGCode(string path) { return gcode.Contains(Ext(path)); }
    public static bool IsCad(string path) { return cad.Contains(Ext(path)); }
    public static bool IsZUp(string path) { return !yUp.Contains(Ext(path)); }

    static string Glob(IEnumerable<string> e) { return string.Join(";", e.Select(x => "*." + x)); }

    public static string DialogFilter
    {
        get
        {
            return "3D files|" + Glob(All) + "|3D printing|" + Glob(Print) + "|Engineering and CAD|" + Glob(Cad) +
                   "|Scenes and models|" + Glob(Scene) + "|Point clouds and VTK|" + Glob(Data) + "|All files|*.*";
        }
    }
}
