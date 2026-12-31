"""Two offline import fixtures. Never executed by Unity or by the model."""
import bpy
import math
import sys
from pathlib import Path

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
from export_mesh import export


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def surface(name, rows, color, pos):
    n = len(rows[0])
    quads = [(i*n+j, i*n+(j+1)%n, (i+1)*n+(j+1)%n, (i+1)*n+j)
             for i in range(len(rows)-1) for j in range(n)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(sum(rows, []), [], quads)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = pos
    obj.color = (*color, 1)


clear()
# Folded, fluted vessel with a rolled rim and recessed interior.
rows = []
for i, (z,r) in enumerate([(-.23,.002),(-.23,.115),(-.198,.12),(-.125,.18),
                           (-.022,.19),(.074,.145),(.13,.085),(.18,.092),
                           (.202,.119),(.202,.09),(.15,.063),(.06,.08),(-.05,.109),(-.09,.002)]):
    row = []
    for j in range(16):
        a = j*math.pi/8 + min(i,8)*.098
        d = r*(.86 if j%2 and 2 < i < 8 else 1)
        row.append((d*math.cos(a),d*math.sin(a),z))
    rows.append(row)
surface('fluted', rows, (.11,.78,.74), (0,1.12,-.015))
bpy.context.view_layer.update()
export(here.parents[1]/'Assets/WorldCreation/Resources/Sculpture.txt')

clear()
# A completely different topology with two independently editable parts.
for side in [-1,1]:
    bpy.ops.mesh.primitive_torus_add(major_segments=13, minor_segments=5, major_radius=.15,
        minor_radius=.032, location=(side*.105,1.23,.012), rotation=(math.pi/2,0,side*.65))
    obj = bpy.context.object
    obj.name = 'link_l' if side < 0 else 'link_r'
    obj.color = (.98,.55,.16,1) if side < 0 else (.4,.48,.96,1)
bpy.context.view_layer.update()
export(here/'links.txt')
