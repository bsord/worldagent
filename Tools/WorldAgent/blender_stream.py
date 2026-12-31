"""Offline Blender probe. Emit one independently computed band per stdout record."""
import bmesh
import json
import math
from mathutils import Vector


def patches(count=24, sides=9):
    mesh = bmesh.new()
    previous = []
    try:
        for row in range(count+1):
            fraction = row/count
            ring = []
            for j in range(sides):
                angle = 2*math.pi*j/sides + 1.2*fraction
                radius = .17 + .055*math.cos(3*angle-4*fraction)
                co = Vector((radius*math.cos(angle), radius*math.sin(angle),
                             .5*(fraction-.5)))
                ring.append(mesh.verts.new(co))
            mesh.verts.index_update()
            if row:
                faces = []
                for i in range(sides):
                    j = (i+1)%sides
                    for corners in [(previous[i],previous[j],ring[i]),
                                    (previous[j],ring[j],ring[i])]:
                        tri = mesh.faces.new(corners)
                        # Reverse winding when exchanging Blender Y/Z for Unity.
                        faces.extend(v.index for v in reversed(list(tri.verts)))
                vertices = previous+ring if row == 1 else ring
                points = [round(x,6) for v in vertices for x in (v.co.x,v.co.z,v.co.y)]
                patch = dict(requestId="probe", revision=0, id="surface", sequence=row-1,
                             final=row==count, points=points, faces=faces, color=None, pose=None)
                if row == 1:
                    patch.update(color="71CDDE", pose=[0,0,1.25,0,0,0,1,1,1])
                yield patch
            previous = ring
    finally:
        mesh.free()


if __name__ == "__main__":
    for patch in patches():
        print("PATCH " + json.dumps(patch, separators=(',', ':')), flush=True)
