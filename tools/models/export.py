"""
Writes the models of build.py to the file the mod embeds. Run it after changing build.py, from the repository:

    /Applications/Blender.app/Contents/MacOS/Blender -b -P tools/models/export.py

Ballistics.Core.MeshFile reads the file. The numbers are little-endian, and a text is its length in one byte followed
by UTF-8.
"""
import os
import struct
import sys

import bpy

sys.dont_write_bytecode = True
FOLDER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, FOLDER)
import build

OUT = os.path.join(FOLDER, "..", "..", "src", "Ballistics.Mod", "Models", "bunker.bin")
VERSION = 1


def text(value):
    data = value.encode("utf-8")
    return struct.pack("<B", len(data)) + data


def turned(v):
    """Blender's coordinates as the mod's: depth changes sign."""
    return (v[0], v[1], -v[2])


def texture_place(position, normal):
    """Metres across the face, seen along whichever axis it faces most. A material scales it to its texture."""
    x, y, z = (abs(n) for n in normal)
    if x >= y and x >= z:
        return (position[1], position[2])
    if y >= z:
        return (position[0], position[2])
    return (position[0], position[1])


def part_bytes(model, obj):
    mesh = obj.data
    mesh.calc_loop_triangles()
    normals = mesh.corner_normals
    vertices, indices, seen = [], [], {}
    for triangle in mesh.loop_triangles:
        corners = []
        for loop in triangle.loops:
            position = mesh.vertices[mesh.loops[loop].vertex_index].co
            normal = normals[loop].vector
            place = texture_place(position, triangle.normal)
            vertex = tuple(round(n, 6) for n in (*turned(position), *turned(normal), *place))
            if vertex not in seen:
                seen[vertex] = len(vertices)
                vertices.append(vertex)
            corners.append(seen[vertex])
        # Changing the depth's sign mirrors the triangle, so its corners go round the other way.
        indices += [corners[0], corners[2], corners[1]]

    data = text(model) + text(obj["part"]) + text(obj["surface"])
    data += struct.pack("<i", len(vertices))
    for vertex in vertices:
        data += struct.pack("<8f", *vertex)
    data += struct.pack("<i", len(indices))
    data += struct.pack(f"<{len(indices)}i", *indices)
    print(f"{model:11} {obj['part']:10} {obj['surface']:12} {len(vertices):5} vertices {len(indices) // 3:5} triangles")
    return data


def main():
    bpy.ops.wm.read_homefile(use_empty=True)
    collection = bpy.context.scene.collection
    parts, markers = [], []
    for model in build.build():
        parts += [part_bytes(model.name, obj) for obj in build.to_objects(model, collection)]
        for prop, position, direction, side, size in model.markers:
            data = text(model.name) + text(prop)
            data += struct.pack("<10f", *position, *direction, *side, size)
            markers.append(data)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as out:
        out.write(b"BALM" + struct.pack("<i", VERSION))
        out.write(struct.pack("<i", len(parts)) + b"".join(parts))
        out.write(struct.pack("<i", len(markers)) + b"".join(markers))
    print(f"Wrote {len(parts)} parts and {len(markers)} markers, {os.path.getsize(OUT)} bytes")


main()
