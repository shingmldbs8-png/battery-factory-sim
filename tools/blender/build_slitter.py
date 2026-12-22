"""롤프레스·슬리터 확대 무대의 설비 모델 만들기 (docs/design/13_visual_pilot.md 13.4).

    blender --background --factory-startup --python tools/blender/build_slitter.py

결과: unity/BatteryFactory/Assets/Resources/Models/slitter.fbx (부품마다 메시 하나)
치수는 화면용으로 정한 값이며 어떤 제조사 도면도 쓰지 않았다.
회전하는 부품은 원점이 축 위에 있고, 유니티에서 축이 z 방향을 향한다.
"""
import math
from pathlib import Path

import bmesh
import bpy

OUT = Path(__file__).resolve().parents[2] / "unity/BatteryFactory/Assets/Resources/Models/slitter.fbx"


def finish(bm, name, sharp=32):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(3.2) < math.radians(sharp)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)


def lathe(bm, profile, seg=64, cx=0., cz=0., around=6., caps=True):
    """(축 위치, 반지름) 목록을 y축 둘레로 돌린다. 무늬 u = 둘레, v = 축 방향."""
    uv = bm.loops.layers.uv.verify()
    rings = []
    for y, r in profile:
        rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * i / seg), y, cz + r * math.sin(2 * math.pi * i / seg)))
                      for i in range(seg)])
    run = 0.
    for k in range(len(rings) - 1):
        step = math.dist(profile[k], profile[k + 1])
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
            for loop, (u, v) in zip(f.loops, ((i, 0), (i + 1, 0), (i + 1, 1), (i, 1))):
                loop[uv].uv = (u / seg * around, (run + v * step) * 1.5)
        run += step
    for ring in (rings[0], rings[-1]) if caps else ():
        f = bm.faces.new(ring)
        for loop in f.loops:
            loop[uv].uv = (loop.vert.co.x, loop.vert.co.z)


def bar(r, y0, y1, c=.01):
    """모서리를 깎은 둥근 막대의 단면."""
    return [(y0, r - c), (y0 + c, r), (y1 - c, r), (y1, r - c)]


def box(bm, x0, x1, y0, y1, z0, z1, bevel=.02, seg=2):
    r = bmesh.ops.create_cube(bm, size=1)
    for v in r["verts"]:
        v.co = ((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0))
    edges = {e for v in r["verts"] for e in v.link_edges}
    bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=seg, affect="EDGES", profile=.5)


def bolts(bm, n, ring, r, y0, y1, start=0.):
    for i in range(n):
        a = start + 2 * math.pi * i / n
        lathe(bm, bar(r, y0, y1, r * .25), 6, ring * math.cos(a), ring * math.sin(a))


def part(name, build):
    bm = bmesh.new()
    build(bm)
    finish(bm, name)


def nip_roll(bm):
    # 지름 0.9, 몸통 길이 1.9. 양 끝에 단차와 축
    lathe(bm, [(-1.12, .11), (-1.10, .13), (-.98, .13), (-.98, .20), (-.955, .22), (-.955, .39), (-.95, .435), (-.935, .45),
               (.935, .45), (.95, .435), (.955, .39), (.955, .22), (.98, .20), (.98, .13), (1.10, .13), (1.12, .11)], 80)
    for s in (-1, 1):
        bolts(bm, 6, .30, .032, *sorted((s * .95, s * .985)))


def knife(bm, thick, bevel_to):
    # 가장자리로 갈수록 얇아지는 원형 칼 + 가운데 누름 링
    t = thick / 2
    lathe(bm, [(-t - .02, .10), (-t - .02, .115), (-t, .12), (-t, .27), (bevel_to - .0015, .31), (bevel_to + .0015, .31),
               (t, .27), (t, .12), (t + .02, .115), (t + .02, .10)], 60)
    for s in (-1, 1):
        bolts(bm, 6, .085, .012, *sorted((s * t, s * (t + .032))))


def knife_shaft(bm):
    lathe(bm, bar(.05, -.86, 1.12, .012), 28)
    # 칼 사이 간격 링 (칼 자리 z = -0.55, 0, 0.55)
    for a, b in ((-.76, -.60), (-.50, -.05), (.05, .50), (.60, .76)):
        lathe(bm, bar(.078, a, b, .008), 28)
    lathe(bm, bar(.088, -.84, -.77, .012), 6)


def shaft(bm):
    lathe(bm, bar(.055, -.86, 1.12, .014), 40)
    lathe(bm, bar(.085, -.84, -.76, .012), 40)


def core(bm):
    # 감김 심: 두께가 있는 관 (폭 0.62)
    lathe(bm, [(-.31, .125), (-.31, .152), (-.302, .16), (.302, .16), (.31, .152), (.31, .125), (.29, .12), (-.29, .12), (-.31, .125)][:-1], 64)


def wide_core(bm):
    lathe(bm, [(-.72, .125), (-.72, .152), (-.712, .16), (.712, .16), (.72, .152), (.72, .125)], 64)


def guide_roll(bm):
    lathe(bm, [(-.86, .025), (-.85, .035), (-.78, .035), (-.78, .08), (-.77, .09), (.77, .09), (.78, .08), (.78, .035), (1.10, .035), (1.12, .025)], 40)


def flange(bm):
    # 옆판에 붙는 베어링 집 (앞면이 -축 방향)
    lathe(bm, [(-.10, .085), (-.10, .10), (-.085, .115), (-.05, .12), (-.045, .165), (-.035, .175), (0., .175)], 48)
    bolts(bm, 6, .148, .014, -.062, -.04)


def bearing_block(bm):
    # 압착 롤 축을 받치는 블록. 가운데 둥근 뚜껑
    box(bm, -.21, .21, -.09, .09, -.21, .21, .025)
    lathe(bm, [(-.135, .10), (-.13, .135), (-.12, .145), (-.08, .145)], 48)
    lathe(bm, [(.08, .145), (.12, .145), (.13, .135), (.135, .10)], 48)
    for x in (-.165, .165):
        for z in (-.165, .165):
            lathe(bm, bar(.022, -.115, -.08, .005), 6, x, z)


def nip_frame(bm):
    # 앞뒤 한 벌씩 쓰는 문 모양 틀 (롤 끝이 보이게 가늘게)
    for x in (-.30, .30):
        box(bm, x - .075, x + .075, -.08, .08, 0, 2.02, .02)
    box(bm, -.375, .375, -.09, .09, 1.95, 2.16, .03)
    box(bm, -.46, .46, -.12, .12, -.01, .10, .02)
    lathe_z(bm, .075, 2.16, 2.34)
    lathe_z(bm, .045, 2.34, 2.46)


def lathe_z(bm, r, z0, z1):
    """세로 원통 (누름 실린더)."""
    before = set(bm.verts)
    lathe(bm, bar(r, z0, z1, .01), 32)
    for v in set(bm.verts) - before:
        v.co = (v.co.x, v.co.z, v.co.y)


def back_plate(bm):
    box(bm, -3.3, 3.3, 0, .12, 0, 2.28, .04)
    box(bm, -3.42, 3.42, -.05, .17, 0, .16, .03)
    for x in (-3.14, -1.15, 1.92, 3.14):
        for z in (.32, 2.12):
            lathe(bm, bar(.032, -.022, .02, .006), 6, x, z)
    # 켜짐 표시 상자
    box(bm, 1.98, 2.30, -.05, .02, 1.02, 1.28, .015)


def bed(bm):
    box(bm, -3.6, 3.6, -1.45, 1.45, -.24, 0, .035)
    # 부품을 고정하는 홈 (윗면의 낮은 줄)
    for y in (-.95, .95):
        box(bm, -3.4, 3.4, y - .035, y + .035, -.02, .012, .004, 1)


def wound_roll(bm):
    # 감긴 전극: 반지름 1, 길이 1 (유니티에서 크기를 바꿔 쓴다)
    lathe(bm, [(-.5, .30), (-.5, .985), (-.49, 1.), (.49, 1.), (.5, .985), (.5, .30)], 96, around=12.)


def wound_rings(bm):
    # 감긴 롤 옆면에 보이는 호일 겹
    for s in (-1, 1):
        for i in range(7):
            r = .38 + i * .095
            a, b = s * .49, s * .504
            lathe(bm, [(a, r - .012), (b, r - .012), (b, r + .012), (a, r + .012)], 36, caps=False)


def scrap_bin(bm):
    # 자투리 받는 통 (위가 열림)
    t = .025
    x0, x1, y0, y1, h = -.26, .26, -.15, .15, .30
    box(bm, x0, x1, y0, y1, 0, t, .008, 1)
    box(bm, x0, x1, y0, y0 + t, 0, h, .008, 1)
    box(bm, x0, x1, y1 - t, y1, 0, h, .008, 1)
    box(bm, x0, x0 + t, y0, y1, 0, h, .008, 1)
    box(bm, x1 - t, x1, y0, y1, 0, h, .008, 1)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    part("nip_roll", nip_roll)
    part("knife_upper", lambda bm: knife(bm, .024, .010))
    part("knife_lower", lambda bm: knife(bm, .040, -.018))
    for f in (knife_shaft, shaft, core, wide_core, guide_roll, flange, bearing_block, nip_frame, back_plate, bed, scrap_bin, wound_roll, wound_rings):
        part(f.__name__, f)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT), object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="OFF",
                             axis_forward="Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, bake_anim=False)
    total = 0
    for o in bpy.data.objects:
        o.data.calc_loop_triangles()
        total += len(o.data.loop_triangles)
        print(f"MODEL {o.name:14} 삼각형 {len(o.data.loop_triangles):6}  크기 {[round(d, 2) for d in o.dimensions]}")
    print("MODEL 합계", total, "파일", OUT.stat().st_size // 1024, "KB")


main()
