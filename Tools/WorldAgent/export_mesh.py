"""Run in offline Blender background mode. Export evaluated visible meshes only."""
import bpy
import math
import re
import sys
from pathlib import Path
from mathutils import Vector


def export(path):
    graph = bpy.context.evaluated_depsgraph_get()
    lines, used = [], set()
    for source in sorted(bpy.context.scene.objects, key=lambda obj: obj.name):
        if source.type != 'MESH' or source.hide_render:
            continue
        name = re.sub('[^a-z0-9_-]', '_', source.name.lower())[:32]
        if not name or name in used:
            raise ValueError('Mesh IDs must be unique after normalization')
        used.add(name)
        obj = source.evaluated_get(graph)
        mesh = obj.to_mesh()
        try:
            mesh.calc_loop_triangles()
            if not (3 <= len(mesh.vertices) <= 4096 and 1 <= len(mesh.loop_triangles) <= 8192):
                raise ValueError(f'{name}: simplify this mesh')
            pivot = obj.matrix_world.translation
            rgb = ''.join(f'{round(max(0,min(c,1))*255):02X}' for c in source.color[:3])
            lines.append(f'mesh {name} {rgb} {pivot.x:.6g} {pivot.z:.6g} {pivot.y:.6g} 0 0 0 1 1 1')
            for v in mesh.vertices:
                p = obj.matrix_world @ v.co - pivot
                lines.append(f'v {p.x:.6g} {p.z:.6g} {p.y:.6g}')
            flip = obj.matrix_world.to_3x3().determinant() > 0
            for face in mesh.loop_triangles:
                a, b, c = face.vertices
                if flip:
                    b, c = c, b
                lines.append(f'f {a} {b} {c}')
            lines.append('end')
            surface = source.get('world_surface', 'plain')
            if surface not in ('plain','stone','wood','grass','sand','brick','metal'):
                raise ValueError('Invalid world_surface')
            if surface != 'plain':
                lines.append(f'surface {name} {surface}')
        finally:
            obj.to_mesh_clear()
    text = '\n'.join(lines)+'\n'
    if sum(s.startswith(('mesh ', 'surface ')) for s in lines) > 32 or not used or len(used) > 24 or len(text) > 261900:
        raise ValueError('Scene is empty or too large')
    path.write_text(text, encoding='ascii', newline='\n')


if __name__ == '__main__':
    export(Path(sys.argv[sys.argv.index('--')+1]))
