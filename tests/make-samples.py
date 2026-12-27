"""Writes one small sample per format into the folder given as the first argument (standard library only)."""
import json, math, os, struct, sys, zipfile, zlib

out = sys.argv[1]
os.makedirs(out, exist_ok=True)
path = lambda name: os.path.join(out, name)

# A 40 x 30 x 20 L-bracket: asymmetric, so a wrong axis or a mirrored view is obvious.
profile = [(0, 0), (40, 0), (40, 8), (10, 8), (10, 20), (0, 20)]
n = len(profile)
V = [(x, 0, z) for x, z in profile] + [(x, 30, z) for x, z in profile]
caps = [(0, 1, 2), (0, 2, 3), (0, 3, 5), (3, 4, 5)]
F = list(caps) + [(a + n, c + n, b + n) for a, b, c in caps]
for i in range(n):
    j = (i + 1) % n
    F += [(i, i + n, j + n), (i, j + n, j)]


def text(name, body):
    with open(path(name), "w", encoding="utf-8", newline="\n") as f:
        f.write(body)


def stl_ascii():
    s = "solid bracket\n"
    for t in F:
        s += "facet normal 0 0 0\nouter loop\n" + "".join("vertex %g %g %g\n" % V[i] for i in t) + "endloop\nendfacet\n"
    return s + "endsolid bracket\n"


def stl_binary():
    return b"\0" * 80 + struct.pack("<I", len(F)) + b"".join(
        struct.pack("<12fH", 0, 0, 0, *V[a], *V[b], *V[c], 0) for a, b, c in F)


text("ascii.stl", stl_ascii())
for name in ("binary.stl", "UPPER.STL", "حامل طابعة.stl"):
    open(path(name), "wb").write(stl_binary())
text("model.obj", "".join("v %g %g %g\n" % v for v in V) + "".join("f %d %d %d\n" % tuple(i + 1 for i in t) for t in F))
text("model.off", "OFF\n%d %d 0\n" % (len(V), len(F)) + "".join("%g %g %g\n" % v for v in V) + "".join("3 %d %d %d\n" % t for t in F))
text("model.ply", "ply\nformat ascii 1.0\nelement vertex %d\nproperty float x\nproperty float y\nproperty float z\n"
     "element face %d\nproperty list uchar int vertex_indices\nend_header\n" % (len(V), len(F))
     + "".join("%g %g %g\n" % v for v in V) + "".join("3 %d %d %d\n" % t for t in F))
text("model.amf", '<?xml version="1.0"?><amf unit="millimeter"><object id="0"><mesh><vertices>'
     + "".join("<vertex><coordinates><x>%g</x><y>%g</y><z>%g</z></coordinates></vertex>" % v for v in V) + "</vertices><volume>"
     + "".join("<triangle><v1>%d</v1><v2>%d</v2><v3>%d</v3></triangle>" % t for t in F) + "</volume></mesh></object></amf>")
text("model.wrl", "#VRML V2.0 utf8\nShape { appearance Appearance { material Material { diffuseColor 0.8 0.5 0.2 } } geometry IndexedFaceSet { coord Coordinate { point [ "
     + ", ".join("%g %g %g" % v for v in V) + " ] } coordIndex [ " + ", ".join("%d, %d, %d, -1" % t for t in F) + " ] } }\n")

# 3MF: a plain one, and one laid out the way Bambu Studio and OrcaSlicer write it (mesh in a second model part, p:path).
CORE = 'xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02"'
PROD = 'xmlns:p="http://schemas.microsoft.com/3dmanufacturing/production/2015/06"'
mesh = ("<mesh><vertices>" + "".join('<vertex x="%g" y="%g" z="%g"/>' % v for v in V) + "</vertices><triangles>"
        + "".join('<triangle v1="%d" v2="%d" v3="%d"/>' % t for t in F) + "</triangles></mesh>")
TYPES = ('<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
         '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
         '<Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/></Types>')
rels = lambda target: ('<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                       '<Relationship Target="%s" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/></Relationships>' % target)
with zipfile.ZipFile(path("plain.3mf"), "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr("[Content_Types].xml", TYPES)
    z.writestr("_rels/.rels", rels("/3D/3dmodel.model"))
    z.writestr("3D/3dmodel.model", '<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" %s><resources><object id="1" type="model">%s</object></resources>'
               '<build><item objectid="1"/></build></model>' % (CORE, mesh))
with zipfile.ZipFile(path("bambu-style.3mf"), "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr("[Content_Types].xml", TYPES)
    z.writestr("_rels/.rels", rels("/3D/3dmodel.model"))
    z.writestr("3D/3dmodel.model", '<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" %s %s requiredextensions="p"><resources>'
               '<object id="2" type="model"><components><component p:path="/3D/Objects/object_1.model" objectid="1" transform="1 0 0 0 1 0 0 0 1 0 0 0"/>'
               '<component p:path="/3D/Objects/object_1.model" objectid="1" transform="1 0 0 0 1 0 0 0 1 60 0 0"/></components></object></resources>'
               '<build><item objectid="2" transform="1 0 0 0 1 0 0 0 1 100 100 0"/></build></model>' % (CORE, PROD))
    z.writestr("3D/_rels/3dmodel.model.rels", rels("/3D/Objects/object_1.model"))
    z.writestr("3D/Objects/object_1.model", '<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" %s %s><resources><object id="1" type="model">%s</object></resources><build/></model>'
               % (CORE, PROD, mesh))

# 3MF with a red material, and one that carries a green preview picture the way slicers save it
RED = '<basematerials id="5"><base name="red" displaycolor="#E02020"/></basematerials><object id="1" type="model" pid="5" pindex="0">%s</object>' % mesh
chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
green = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", 8, 8, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress((b"\0" + b"\x20\xc0\x20" * 8) * 8)) + chunk(b"IEND", b""))
for name, picture in (("colored.3mf", None), ("picture.3mf", green)):
    with zipfile.ZipFile(path(name), "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", TYPES)
        z.writestr("_rels/.rels", rels("/3D/3dmodel.model") if not picture else rels("/3D/3dmodel.model").replace("</Relationships>",
            '<Relationship Target="/Metadata/plate_1.png" Id="rel1" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/thumbnail"/></Relationships>'))
        z.writestr("3D/3dmodel.model", '<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" %s><resources>%s</resources><build><item objectid="1"/></build></model>' % (CORE, RED))
        if picture:
            z.writestr("Metadata/plate_1.png", picture)

# glTF binary
pos = b"".join(struct.pack("<3f", v[0], v[2], -v[1]) for v in V)
idx = b"".join(struct.pack("<3H", *t) for t in F)
idx += b"\0" * (-len(idx) % 4)
ys = [(v[0], v[2], -v[1]) for v in V]
doc = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0}],
       "materials": [{"pbrMetallicRoughness": {"baseColorFactor": [0.2, 0.5, 0.8, 1], "metallicFactor": 0}}],
       "meshes": [{"primitives": [{"attributes": {"POSITION": 0}, "indices": 1, "material": 0}]}],
       "buffers": [{"byteLength": len(pos) + len(idx)}],
       "bufferViews": [{"buffer": 0, "byteLength": len(pos)}, {"buffer": 0, "byteOffset": len(pos), "byteLength": len(idx)}],
       "accessors": [{"bufferView": 0, "componentType": 5126, "count": len(V), "type": "VEC3",
                      "min": [min(p[k] for p in ys) for k in range(3)], "max": [max(p[k] for p in ys) for k in range(3)]},
                     {"bufferView": 1, "componentType": 5123, "count": len(F) * 3, "type": "SCALAR"}]}
j = json.dumps(doc).encode()
j += b" " * (-len(j) % 4)
body = struct.pack("<II", len(j), 0x4E4F534A) + j + struct.pack("<II", len(pos + idx), 0x004E4942) + pos + idx
open(path("model.glb"), "wb").write(struct.pack("<4sII", b"glTF", 2, 12 + len(body)) + body)

# DXF: 3D faces, and a 2D drawing with the entities that laser and CNC drawings use
pair = lambda *a: "".join("%s\n%s\n" % (a[i], a[i + 1]) for i in range(0, len(a), 2))
dxf = lambda ents: pair(0, "SECTION", 2, "ENTITIES") + ents + pair(0, "ENDSEC", 0, "EOF")
face = lambda a, b, c: pair(0, "3DFACE", 8, "0", 10, a[0], 20, a[1], 30, a[2], 11, b[0], 21, b[1], 31, b[2], 12, c[0], 22, c[1], 32, c[2], 13, c[0], 23, c[1], 33, c[2])
text("faces.dxf", dxf("".join(face(V[a], V[b], V[c]) for a, b, c in F)))
text("drawing.dxf", dxf(pair(0, "LINE", 8, "0", 10, 0, 20, 0, 30, 0, 11, 40, 21, 0, 31, 0) + pair(0, "CIRCLE", 8, "0", 10, 20, 20, 15, 30, 0, 40, 6)
     + pair(0, "ARC", 8, "0", 10, 40, 20, 10, 30, 0, 40, 10, 50, 270, 51, 90)
     + pair(0, "LWPOLYLINE", 8, "0", 90, 3, 70, 0, 10, 40, 20, 20, 10, 0, 20, 20, 10, 0, 20, 0)))


def step(solid_color=True):
    """A faceted B-rep STEP file (AP214) of the bracket, in millimetres."""
    L = []
    def add(s):
        L.append(s)
        return "#%d" % len(L)
    pt = [add("CARTESIAN_POINT('',(%.4f,%.4f,%.4f))" % v) for v in V]
    vx = [add("VERTEX_POINT('',%s)" % p) for p in pt]
    edges = {}
    def edge(a, b):
        key = (min(a, b), max(a, b))
        if key not in edges:
            p, q = V[key[0]], V[key[1]]
            d = [q[k] - p[k] for k in range(3)]
            length = math.sqrt(sum(k * k for k in d))
            direction = add("DIRECTION('',(%.9f,%.9f,%.9f))" % tuple(k / length for k in d))
            line = add("LINE('',%s,%s)" % (pt[key[0]], add("VECTOR('',%s,%.9f)" % (direction, 1.0))))
            edges[key] = add("EDGE_CURVE('',%s,%s,%s,.T.)" % (vx[key[0]], vx[key[1]], line))
        return add("ORIENTED_EDGE('',*,*,%s,%s)" % (edges[key], ".T." if a < b else ".F."))
    loops = [list(range(n)), [i + n for i in reversed(range(n))]] + [[i, i + n, (i + 1) % n + n, (i + 1) % n] for i in range(n)]
    faces = []
    for loop in loops:
        e = [edge(loop[i], loop[(i + 1) % len(loop)]) for i in range(len(loop))]
        N = [0, 0, 0]
        for i in range(len(loop)):
            p, q = V[loop[i]], V[loop[(i + 1) % len(loop)]]
            N = [N[0] + (p[1] - q[1]) * (p[2] + q[2]), N[1] + (p[2] - q[2]) * (p[0] + q[0]), N[2] + (p[0] - q[0]) * (p[1] + q[1])]
        length = math.sqrt(sum(k * k for k in N))
        N = [k / length for k in N]
        ref = [V[loop[1]][k] - V[loop[0]][k] for k in range(3)]
        rl = math.sqrt(sum(k * k for k in ref))
        axis = add("AXIS2_PLACEMENT_3D('',%s,%s,%s)" % (pt[loop[0]], add("DIRECTION('',(%.9f,%.9f,%.9f))" % tuple(N)), add("DIRECTION('',(%.9f,%.9f,%.9f))" % tuple(k / rl for k in ref))))
        bound = add("FACE_OUTER_BOUND('',%s,.T.)" % add("EDGE_LOOP('',(%s))" % ",".join(e)))
        faces.append(add("ADVANCED_FACE('',(%s),%s,.T.)" % (bound, add("PLANE('',%s)" % axis))))
    solid = add("MANIFOLD_SOLID_BREP('bracket',%s)" % add("CLOSED_SHELL('',(%s))" % ",".join(faces)))
    mm, rad, sr = add("(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.))"), add("(NAMED_UNIT(*)PLANE_ANGLE_UNIT()SI_UNIT($,.RADIAN.))"), add("(NAMED_UNIT(*)SI_UNIT($,.STERADIAN.)SOLID_ANGLE_UNIT())")
    tol = add("UNCERTAINTY_MEASURE_WITH_UNIT(LENGTH_MEASURE(1.E-5),%s,'','')" % mm)
    ctx = add("(GEOMETRIC_REPRESENTATION_CONTEXT(3)GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT((%s))GLOBAL_UNIT_ASSIGNED_CONTEXT((%s,%s,%s))REPRESENTATION_CONTEXT('',''))" % (tol, mm, rad, sr))
    rep = add("ADVANCED_BREP_SHAPE_REPRESENTATION('',(%s),%s)" % (solid, ctx))
    app = add("APPLICATION_CONTEXT('automotive design')")
    prod = add("PRODUCT('bracket','bracket','',(%s))" % add("PRODUCT_CONTEXT('',%s,'mechanical')" % app))
    form = add("PRODUCT_DEFINITION_FORMATION('','',%s)" % prod)
    pdef = add("PRODUCT_DEFINITION('design','',%s,%s)" % (form, add("PRODUCT_DEFINITION_CONTEXT('part definition',%s,'design')" % app)))
    add("SHAPE_DEFINITION_REPRESENTATION(%s,%s)" % (add("PRODUCT_DEFINITION_SHAPE('','',%s)" % pdef), rep))
    if solid_color:
        fill = add("FILL_AREA_STYLE('',(%s))" % add("FILL_AREA_STYLE_COLOUR('',%s)" % add("COLOUR_RGB('',0.85,0.35,0.15)")))
        side = add("SURFACE_STYLE_USAGE(.BOTH.,%s)" % add("SURFACE_SIDE_STYLE('',(%s))" % add("SURFACE_STYLE_FILL_AREA(%s)" % fill)))
        add("MECHANICAL_DESIGN_GEOMETRIC_PRESENTATION_REPRESENTATION('',(%s),%s)" % (add("STYLED_ITEM('color',(%s),%s)" % (add("PRESENTATION_STYLE_ASSIGNMENT((%s))" % side), solid)), ctx))
    data = "".join("#%d=%s;\n" % (i + 1, s) for i, s in enumerate(L))
    return ("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION((''),'2;1');\nFILE_NAME('','2026-01-01T00:00:00',(''),(''),'','','');\n"
            "FILE_SCHEMA(('AUTOMOTIVE_DESIGN { 1 0 10303 214 1 1 1 1 }'));\nENDSEC;\nDATA;\n" + data + "ENDSEC;\nEND-ISO-10303-21;\n")


text("colored.step", step(True))
text("NoColor.STP", step(False))

# G-code: a printed ring with an arc-based outer wall and infill, plus a CNC file without an E axis
g, e = ["M83", "G90", "G21"], 0
for layer in range(1, 41):
    z = 0.2 * layer
    g += ["G1 Z%.2f F600" % z, ";TYPE:Outer wall", "G0 X35 Y20", "G2 X35 Y20 I-15 J0 E1.5", ";TYPE:Inner wall", "G0 X30 Y20"]
    g += ["G1 X%.3f Y%.3f E.05" % (20 + 10 * math.cos(k * math.pi / 30), 20 + 10 * math.sin(k * math.pi / 30)) for k in range(1, 61)]
    g += [";TYPE:Sparse infill"]
    for k in range(0, 360, 12):
        a = math.radians(k + layer * 6)
        g += ["G0 X%.3f Y%.3f" % (20 + 10 * math.cos(a), 20 + 10 * math.sin(a)), "G1 X%.3f Y%.3f E.1" % (20 + 15 * math.cos(a), 20 + 15 * math.sin(a))]
text("ring.gcode", "\n".join(g))
text("pocket.nc", "\n".join(["(pocket)", "G21 G90", "G0 X0 Y0 Z5"] + [w for d in range(1, 5) for w in (
    "G1 Z-%d F100" % d, "X40", "Y20", "G3 X30 Y30 R10", "G1 X0", "Y0")]))

# Files that must be refused with a clear message, never a crash
open(path("bad-empty.stl"), "wb").close()
open(path("bad-noise.step"), "wb").write(bytes((i * 37) % 251 for i in range(4000)))
open(path("bad-noise.3mf"), "wb").write(b"PK\3\4" + bytes((i * 91) % 256 for i in range(3000)))
open(path("bad-truncated.stl"), "wb").write(stl_binary()[:400])
open(path("bad-unsupported.sldprt"), "wb").write(b"\xd0\xcf\x11\xe0" + b"\0" * 500)
text("bad-nomoves.gcode", "; nothing here\nM104 S0\n")
