"""원통형 조립용 설비. 모든 치수는 단위 상자에 맞춘 화면용 값이다.

    blender --background --factory-startup --python tools/blender/build_cylinder_line.py

회전체의 축은 블렌더 y, 유니티 z. 부품 중심에서 회전하고 무대에서 크기를 정한다.
"""
import math
from pathlib import Path

import bmesh
import bpy

OUT = Path(__file__).resolve().parents[2] / "unity/BatteryFactory/Assets/Resources/Models/cylinder_line.fbx"


def turn(bm, profile, sides=24, x=0.0, z=0.0):
    """단차와 모따기를 포함한 축 단면을 돌린다."""
    uv = bm.loops.layers.uv.verify()
    rings = []
    for y, radius in profile:
        rings.append([bm.verts.new((x + radius * math.cos(math.tau * i / sides), y,
                                    z + radius * math.sin(math.tau * i / sides))) for i in range(sides)])
    for k, (a, b) in enumerate(zip(rings, rings[1:])):
        for i in range(sides):
            j = (i + 1) % sides
            face = bm.faces.new((a[i], a[j], b[j], b[i]))
            for loop, (u, v) in zip(face.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))):
                loop[uv].uv = (u / sides * 4, profile[v][0] + 0.5)
    for ring in (rings[0], rings[-1]):
        face = bm.faces.new(ring)
        for loop in face.loops:
            loop[uv].uv = (loop.vert.co.x + 0.5, loop.vert.co.z + 0.5)


def block(bm, dims, center, bevel):
    vertices = bmesh.ops.create_cube(bm, size=1)["verts"]
    for v in vertices:
        v.co = tuple(v.co[i] * dims[i] + center[i] for i in range(3))
    edges = {e for v in vertices for e in v.link_edges}
    bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=1, affect="EDGES", profile=0.5)


def bed(bm):
    block(bm, (1, 1, 0.8), (0, 0, -0.1), 0.045)
    block(bm, (0.97, 0.97, 0.2), (0, 0, 0.4), 0.02)
    for y in (-0.492, 0.492):
        block(bm, (0.83, 0.016, 0.14), (0, y, -0.12), 0.006)


def slide(bm):
    block(bm, (1, 0.93, 1), (0, 0, 0), 0.045)
    for side in (1, -1):
        block(bm, (0.84, 0.045, 0.78), (0, side * 0.4775, 0), 0.018)


def blade(bm):
    # 양쪽 날 가운데가 접촉선이다.
    block(bm, (1, 0.66, 1), (0, 0.17, 0), 0.018)
    tip = []
    for z in (-0.5, 0.5):
        for x, y in ((-0.46, -0.16), (0.46, -0.16), (0, -0.5)):
            tip.append(bm.verts.new((x, y, z)))

    for face in ((0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)):
        bm.faces.new([tip[i] for i in face])


def roller(bm):
    turn(bm, [(-0.5, 0.32), (-0.49, 0.35), (-0.49, 0.47), (-0.47, 0.5),
              (0.47, 0.5), (0.49, 0.47), (0.49, 0.35), (0.5, 0.32)], 28)
    for side in (-1, 1):
        for i in range(4):
            angle = math.pi * i / 2
            turn(bm, [(side * 0.489, 0.03), (side * 0.5, 0.03)], 6,
                 0.405 * math.cos(angle), 0.405 * math.sin(angle))


def head(bm):
    turn(bm, [(-0.5, 0.18), (-0.44, 0.22), (-0.3, 0.22), (-0.15, 0.45),
              (-0.10, 0.5), (0.28, 0.5), (0.31, 0.45), (0.38, 0.45),
              (0.38, 0.32), (0.5, 0.32)])


def pin(bm):
    turn(bm, [(-0.5, 0.44), (-0.494, 0.5), (0.494, 0.5), (0.5, 0.44)], 20)


def spool(bm):
    turn(bm, [(-0.5, 0.16), (-0.5, 0.49), (-0.495, 0.5), (0.495, 0.5),
              (0.5, 0.49), (0.5, 0.16)], 40)


def part(build):
    name = "cyl_" + build.__name__
    bm = bmesh.new()
    build(bm)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(3.2) < math.radians(32)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    mesh.calc_loop_triangles()
    assert all(abs(v - 1) < 0.005 for v in obj.dimensions), (name, obj.dimensions)
    print(name, len(mesh.loop_triangles))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (bed, slide, blade, roller, head, pin, spool):
        part(build)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT), object_types={"MESH"}, use_mesh_modifiers=True,
                             mesh_smooth_type="OFF", axis_forward="Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, bake_anim=False)


if __name__ == "__main__":
    main()
