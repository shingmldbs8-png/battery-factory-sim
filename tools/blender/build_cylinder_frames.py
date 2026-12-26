"""원통형 조립 틀. 좌표와 크기는 유니티 무대의 화면용 값이다. 축은 무대 z, 앞은 -z.
블렌더에서 내보낸 뒤 같은 부품을 조립해 무대의 미리보기를 그린다.
"""
import math
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/BatteryFactory/Assets/Resources/Models/cylinder_frames.fbx"
PREVIEW = ROOT / ".codex_check/preview"
parts = {}
models = {}
colors = {"copper": (.82,.46,.23), "panel": (.35, .39, .44), "steel": (.78, .80, .83), "iron": (.46, .51, .56), "red": (1, .08, .03),
          "black": (.10, .11, .12), "white": (.86, .87, .88), "blue": (.10, .62, 1.0),
          "gold": (.96, .68, .12), "film": (.74, .76, .79), "graphite": (.25, .25, .27), "edge": (.32, .34, .37), "foil": (.62, .34, .18)}


def xyz(p):
    return p[0], p[2], p[1]


def mesh(key):
    if key not in parts:
        parts[key] = bmesh.new()
    return parts[key]


def box(key, pos, size, bevel=.008):
    bm = mesh(key)
    verts = bmesh.ops.create_cube(bm, size=1)["verts"]
    for v in verts:
        v.co = tuple(a + b*c for a, b, c in zip(xyz(pos), xyz(size), v.co))
    edges = {e for v in verts for e in v.link_edges}
    result = bmesh.ops.bevel(bm, geom=list(edges), offset=min(bevel, min(size)*.32), segments=2, affect="EDGES")
    uv = bm.loops.layers.uv.verify()
    for f in {f for v in result["verts"] if v.is_valid for f in v.link_faces}:
        f.normal_update()
        for loop in f.loops:
            x, y, z = loop.vert.co
            loop[uv].uv = (x if abs(f.normal.x) < .7 else y, z if abs(f.normal.z) < .7 else y)


def turn(key, pos, profile, n=32, axis=2, caps=True):
    """축 방향 단면. 곡면은 둘레를 따라 결이 이어진다."""
    bm = mesh(key)
    uv = bm.loops.layers.uv.verify()
    last = None
    run = 0
    for d, r in profile:
        ring = []
        for j in range(n):
            a = j*math.tau/n
            v = [r*math.cos(a), r*math.sin(a)]
            v.insert(axis, d)
            ring.append(bm.verts.new(xyz([a+b for a, b in zip(pos, v)])))
        if last is None:
            if caps:
                bm.faces.new(ring)
            first = ring
        else:
            step = math.dist((d, r), prev)
            for j in range(n):
                k = (j+1) % n
                face = bm.faces.new((last[j], last[k], ring[k], ring[j]))
                for loop, (u, v) in zip(face.loops, ((j, 0), (j+1, 0), (j+1, 1), (j, 1))):
                    loop[uv].uv = (u/n*3, (run+v*step)*2)
            run += step
        last, prev = ring, (d, r)
    if caps:
        bm.faces.new(last)
    else:
        for j in range(n):
            k = (j+1) % n
            bm.faces.new((last[j], last[k], first[k], first[j]))


def bar(key, pos, r, length, axis=2, n=24):
    d = length/2
    b = min(.007, r*.15, d*.3)
    turn(key, pos, [(-d, r-b), (-d+b*.3, r-b*.3), (-d+b, r),
                    (d-b, r), (d-b*.3, r-b*.3), (d, r-b)], n, axis)


def bolt(key, x, y, z, r=.018):
    # 앞면에 파인 6각 홈과 머리의 두 단 모따기
    turn(key, (x, y, z), [(r*.2, r), (-r*.44, r), (-r*.58, r*.94), (-r*.64, r*.83),
                          (-r*.64, r*.48), (-r*.56, r*.4), (-r*.22, r*.4)], 6)


def frame(prefix, back, floor):
    def part(c):
        return prefix + "_" + c

    for i in range(-2, 3):
        x = 1.30*i
        box(part("panel"), (x, floor+1.61, back+.06), (1.296, 3.22, .12), .014)
        for s in (-1, 1):
            for j in range(6):
                bolt(part("iron"), x+s*.59, floor+.10+j*.60, back, .021)
        box(part("white"), (x, floor-.31, back-1.24), (1.292, .49, 2.67), .022)
        box(part("black"), (x, floor-.21, back-2.58), (.31, .038, .05))
        bar(part("iron"), (x, floor-.62, back-2.42), .054, .2, 1)
        bar(part("black"), (x, floor-.71, back-2.42), .112, .065, 1)
    box(part("iron"), (0, floor-.04, back-1.25), (6.64, .11, 2.8), .022)
    box(part("black"), (0, floor+1.5, back+.14), (6.54, 3.18, .08))
    for x in (-2.57, 2.57):
        box(part("steel"), (x, floor+1.61, back-.085), (.17, 3.22, .17))
        for dx in (-.043, .043):
            box(part("black"), (x+dx, floor+1.61, back-.17), (.017, 3.19, .01))
        for y in (floor+.105, floor+3.05):
            box(part("iron"), (x, y, back-.186), (.29, .18, .045))
            for dx in (-.096, .096):
                bolt(part("steel"), x+dx, y, back-.21)
    for y in (floor+.036, floor+3.16):
        box(part("steel"), (0, y, back-.057), (5.0, .10, .12))
        box(part("black"), (0, y, back-.119), (4.96, .017, .009))
    # 배선 덮개와 옆면 감지기
    for x in (-2.88, 2.88):
        box(part("white"), (x, floor+1.58, back-.14), (.39, 3.03, .31), .025)
        for j in range(8):
            box(part("black"), (x, floor+2.16+.052*j, back-.297), (.22, .021, .01))
    box(part("iron"), (2.17, floor+1.36, back-.07), (.38, 2.19, .14), .02)
    for j in range(3):
        y = floor+.68+j*.68
        box(part("black"), (2.17, y, back-.22), (.25, .35, .18), .016)
        box(part("blue"), (2.17, y+.10, back-.316), (.105, .025, .017))
        for dx in (-.083, .083):
            bolt(part("steel"), 2.17+dx, y-.10, back-.31, .015)


def winder():
    frame("wind", .96, -.07)
    # 장력 롤과 풀림 축. 몸통 앞의 너트가 같이 돌아가는 것을 볼 수 있다.
    turn("guide_steel", (0, 0, 0), [(-.745, .018), (-.724, .022), (-.724, .038),
         (-.708, .041), (-.708, .051), (-.706, .054), (-.702, .055), (.71, .055),
         (.713, .054), (.715, .05), (.715, .025), (.965, .025)], 28)
    bar("guide_iron", (0, 0, .92), .068, .082, n=16)
    bolt("guide_black", 0, 0, -.746, .019)
    bolt("guide_black", .029, 0, -.724, .007)
    turn("flange_iron", (0, 0, 0), [(.72, .083), (.765, .10), (.765, .31),
         (.77, .321), (.78, .326), (.80, .326), (.81, .318), (.81, .20), (.965, .20)], 48)
    turn("hub_steel", (0, 0, 0), [(-.79, .043), (-.786, .05), (-.755, .05), (-.755, .086),
         (-.75, .096), (-.742, .098), (-.704, .098), (-.704, .071), (.78, .071)], 36)
    for i in range(6):
        bolt("hub_black", .072*math.cos(i*math.pi/3), .072*math.sin(i*math.pi/3), -.755, .011)
    bolt("hub_black", 0, 0, -.791, .035)
    box("hub_gold", (.064, .018, -.759), (.043, .01, .009))
    box("tray_iron", (0, 0, .095), (1.48, .045, 1.73))
    for x in (-.62, .62):
        bolt("tray_steel", x, 0, -.77, .014)
    # 양쪽 고정대와 축을 따라 물러나는 앞쪽 팔
    bar("wind_iron", (1.15, 1.2, .895), .18, .14)
    box("wind_black", (1.15, .15, -.92), (.27, .424, .44))
    for dx in (-.085, .085):
        bar("wind_steel", (1.15+dx, .28, -.93), .026, .42)
    box("arm_iron", (0, -.50, 0), (.068, 1.02, .078))
    box("arm_black", (0, -.91, 0), (.252, .15, .18))
    for dx in (-.081, .081):
        bolt("arm_steel", dx, -.91, -.09)
    bar("arm_black", (0, 0, 0), .067, .135)
    turn("chuck_steel", (0, 0, 0), [(-.09, .038), (-.085, .05), (-.076, .052),
         (-.046, .052), (-.046, .037), (.09, .037)])
    bolt("chuck_iron", 0, 0, -.09, .026)
    # 칼의 원점은 날 끝. 아래 칼은 z축 둘레로 반 바퀴 돌린다.
    box("knife_black", (0, .136, .02), (.112, .112, 1.54))
    for dx in (-.031, .031):
        bolt("knife_steel", dx, .137, -.75, .015)
    bm = mesh("knife_steel")
    verts = [bm.verts.new((x, z, y)) for z in (-.72, .72)
             for x, y in ((-.003, 0), (.003, 0), (.022, .046), (.022, .093), (-.022, .093), (-.022, .046))]
    for i in range(6):
        j = (i+1) % 6
        bm.faces.new((verts[i], verts[j], verts[j+6], verts[i+6]))
    bm.faces.new(verts[:6])
    bm.faces.new(verts[6:])
    box("drive_black", (0, .035, .09), (.18, .082, 1.74))
    for z in (-.54, .48):
        bar("drive_steel", (0, .223, z), .067, .32, 1)
        for y in (.086, .38):
            box("drive_black", (0, y, z), (.153, .06, .16))
        for side in (-1, 1):
            bar("drive_iron", (side*.089, .235, z), .009, .31, 1, 12)
            for y in (.088, .38):
                bar("drive_iron", (side*.079, y, z), .013, .045, 0, 12)
    for dx in (-.053, .053):
        bolt("drive_steel", dx, .035, -.78)
    bar("tape_gold", (0, 0, 0), .12, .126, n=40)
    bar("tape_steel", (0, 0, .436), .048, 1.05)
    bolt("tape_black", 0, 0, -.09, .032)
    bar("press_steel", (0, 0, 0), .05, .145)
    bar("press_iron", (0, 0, .419), .025, 1.015)
    bolt("press_black", 0, 0, -.089, .019)
    box("press_black", (0, 0, .91), (.14, .14, .105))


def beader():
    # 대표 구성. 뒤쪽 이송로와 가공 자리의 아래 회전대, 위 누름판, 두 받침 롤
    frame("bead", 1.75, -.236)
    box("bead_iron", (0, -.119, 1.056), (6.36, .238, 1.04))
    for x in (-2.3, -1.53, -.76, 0, .76, 1.53, 2.3):
        bolt("bead_steel", x, -.087, .534, .025)
    box("rail_steel", (0, .204, 0), (6.32, .05, .04))
    for x in (-2.38, -1.19, 0, 1.19, 2.38):
        box("rail_black", (x, .084, 0), (.064, .28, .077))
        bolt("rail_steel", x, .20, -.041)
    bar("bead_black", (0, -.16, 0), .297, .146, 1, 40)
    bar("bead_steel", (0, -.09, 0), .236, .094, 1, 40)
    bar("table_iron", (0, 0, 0), .25, .077, n=40)
    bar("table_steel", (0, 0, .038), .187, .024, n=36)
    for i in range(8):
        a = i*math.pi/4
        bolt("table_black", .214*math.sin(a), .214*math.cos(a), -.039)
    for side in (-1, 1):
        x = side*.72
        box("bead_iron", (x, 1.16, 1.616), (.21, 2.78, .266))
        box("bead_black", (x, 1.17, 1.48), (.045, 2.66, .01))
        box("bead_steel", (x, 1.17, 1.45), (.024, 2.66, .055))
        box("bead_black", (x, 2.09, 1.38), (.25, .35, .16))
        for y in (1.98, 2.20):
            bolt("bead_steel", x, y, 1.292, .028)
    box("bead_iron", (0, 2.09, 1.285), (1.58, .17, .178))
    box("bead_iron", (0, 2.09, .58), (.42, .17, 1.47), .018)
    bar("bead_steel", (0, 2.29, 0), .113, .48, 1, 36)
    for y in (1.97, 2.53):
        box("bead_black", (0, y, 0), (.32, .108, .325), .015)
        for x in (-.114, .114):
            bolt("bead_steel", x, y, -.163, .021)
    for x in (-.141, .141):
        bar("bead_steel", (x, 2.3, 0), .012, .56, 1, 12)
        bar("bead_black", (x, 2.25, .814), .013, 1.55, 2, 12)
    # 직선 이송대와 미끄럼 블록, 구동 모터
    for x in (1.27, 1.92):
        box("bead_iron", (x, .68, .03), (.24, 1.82, .38), .018)
        box("bead_black", (x, .53, -.16), (.033, 1.4, .009))
        box("bead_steel", (x, -.17, .03), (.42, .13, .55))
        for y in (.02, .53, 1.04):
            bolt("bead_steel", x, y, -.165, .028)
    box("slide_iron", (1.484, 0, .189), (1.76, .63, .134), .019)
    for y in (-.211, .211):
        box("slide_steel", (1.393, y, .081), (1.57, .062, .097))
        for j in range(9):
            bolt("slide_iron", .66+.18*j, y, .032, .012)
    box("slide_black", (1.991, 0, -.086), (.579, .34, .35), .025)
    for i in range(6):
        box("slide_black", (1.81+.075*i, 0, -.09), (.031, .375, .389))
    box("slide_steel", (1.684, 0, -.086), (.056, .41, .415))
    for y in (-.153, .153):
        bolt("slide_iron", 1.68, y, -.294, .017)
    box("slide_black", (1.47, .312, .02), (.206, .111, .18))
    box("slide_blue", (1.47, .312, -.073), (.101, .025, .011))
    # 포크 양쪽의 베어링 사이에 홈 롤러 축이 끼워진다.
    box("fork_black", (.294, 0, -.008), (.197, .516, .242), .017)
    for s in (-1, 1):
        y = s*.18
        box("fork_black", (.154, y, 0), (.39, .071, .168), .012)
        bar("fork_steel", (0, y, 0), .051, .09, 1)
        bar("fork_iron", (0, s*.225, 0), .047, .036, 1)
        box("fork_iron", (.401, s*.211, .014), (.235, .142, .215), .011)
        for x in (.33, .462):
            bolt("fork_steel", x, s*.211, -.094, .021)
        bolt("fork_steel", .105, y, -.085, .016)
    bar("fork_steel", (0, 0, 0), .034, .48, 1)
    for s in (-1, 1):
        bar("fork_iron", (0, .096*s, 0), .047, .097, 1)
    turn("support_steel", (0, 0, 0), [(-.34, .046), (-.336, .064), (-.328, .069),
         (.327, .069), (.336, .064), (.34, .046)], 32)
    bar("support_iron", (0, 0, 0), .035, .841)
    bolt("support_black", 0, 0, -.422, .029)
    box("post_black", (-.145, .605, 0), (.135, 1.67, .125), .014)
    for y in (.647, 1.407):
        box("post_iron", (-.08, y, 0), (.255, .075, .129))
        bolt("post_steel", -.148, y, -.065, .021)
    box("post_steel", (-.145, -.174, 0), (.24, .12, .21))


def stations():
    frame("station", 1.43, -.40)
    box("station_iron", (0, -.44, -1.74), (6.64, .11, 1.06), .018)
    box("station_white", (0, -.71, -1.71), (6.5, .49, 1.09), .02)
    # 직선 안내대와 공압 이송 블록. 뒤로 나온 팔 끝이 레일에 물린다.
    box("bridge_iron", (0, 0, .40), (4.16, .22, .12), .016)
    for s in (-1, 1):
        box("bridge_steel", (0, s*.066, .314), (3.64, .036, .056))
        for i in range(-6, 7):
            bolt("bridge_iron", i*.28, s*.066, .285, .011)
        x = 2.01*s
        box("bridge_iron", (x, -.85, .41), (.13, 1.86, .14))
        box("bridge_black", (x, -.89, .336), (.031, 1.64, .014))
        box("bridge_steel", (x, -1.72, .4), (.24, .12, .32))
        box("bridge_black", (x, 0, .29), (.18, .24, .09))
        for y in (-.07, .07):
            bolt("bridge_steel", x, y, .24)
    box("truck_black", (0, 0, .252), (.265, .25, .116), .014)
    box("truck_iron", (0, 0, .091), (.193, .123, .38))
    for y in (-.072, .072):
        box("truck_black", (0, y, 0), (.218, .05, .194))
        for x in (-.074, .074):
            bolt("truck_steel", x, y, -.098, .013)
    bar("truck_steel", (0, .175, 0), .071, .19, 1)
    box("truck_black", (0, .276, 0), (.17, .042, .17))
    for x in (-.073, .073):
        bar("truck_iron", (x, .169, 0), .009, .204, 1, 12)
    box("truck_blue", (0, .072, -.099), (.064, .012, .01))
    # 전극의 공급 롤과 감는 롤은 두 줄을 한 축으로 받친다.
    for x in (-1.64, 1.64):
        bar("feed_steel", (x, .092, .18), .055, 2.51)
        bar("feed_iron", (x, .092, 1.14), .21, .16)
        box("feed_black", (x, .092, 1.31), (.41, .42, .23), .025)
        for z in (-1.052, .028):
            bar("feed_steel", (x, .092, z), .124, .057, n=32)
            bolt("feed_black", x, .092, z-.031, .054)
            for i in range(6):
                bolt("feed_iron", x+.09*math.cos(i*math.pi/3), .092+.09*math.sin(i*math.pi/3), z-.031, .013)
    for z in (-.54, .54):
        box("feed_iron", (0, .269, z+.063), (2.64, .119, .572))
        for x in (-1.16, -.42, .42, 1.16):
            box("feed_black", (x, -.09, z+.075), (.147, .61, .32))
            box("feed_steel", (x, -.34, z+.075), (.246, .1, .455))
            bolt("feed_steel", x, .266, z-.224)
    # 초음파 혼과 증폭기, 아래 받침
    box("horn_steel", (0, .059, .015), (.055, .118, .147), .005)
    box("horn_iron", (0, .142, .015), (.154, .068, .182))
    turn("horn_steel", (0, 0, .015), [(.165, .077), (.182, .084), (.207, .084), (.21, .062),
         (.296, .044), (.31, .044), (.318, .081), (.363, .081), (.369, .066), (.433, .066)], 32, 1)
    box("horn_black", (0, .45, .01), (.194, .099, .191))
    for x in (-.065, .065):
        bolt("horn_steel", x, .45, -.087)
    box("anvil_steel", (0, -.047, 0), (.244, .094, .254))
    box("anvil_black", (0, -.406, 0), (.195, .63, .219))
    box("anvil_iron", (0, -.68, 0), (.32, .101, .32))
    for x in (-.068, .068):
        bolt("anvil_steel", x, -.145, -.112)
    # 테이프 롤과 누름 롤
    bar("applicator_steel", (0, 0, 0), .105, .245, n=40)
    bar("applicator_iron", (0, 0, .03), .035, .39)
    bolt("applicator_black", 0, 0, -.166, .028)
    box("bracket_black", (0, .182, .173), (.116, .45, .075))
    box("bracket_iron", (0, .396, .058), (.144, .076, .30))
    box("bracket_iron", (.161, .344, .179), (.39, .094, .068))
    for x in (0, .324):
        bolt("bracket_steel", x, .345, .141, .023)
    bar("reel_gold", (0, 0, 0), .151, .247, n=44)
    bar("reel_steel", (0, 0, .024), .065, .358)
    bolt("reel_black", 0, 0, -.156, .039)
    bolt("reel_black", -.046, .021, -.156, .009)
    # 모이는 빛의 출구가 원점
    turn("optic_steel", (0, 0, 0), [(0, .026), (.004, .031), (.06, .071), (.066, .073),
         (.087, .073), (.09, .056), (.125, .056), (.13, .081), (.173, .081)], 32, 1)
    bar("optic_black", (0, .113, 0), .067, .022, 1)
    box("optic_black", (0, .248, 0), (.188, .18, .19), .016)
    box("optic_iron", (0, .33, 0), (.216, .056, .215))
    box("optic_blue", (0, .275, -.099), (.078, .014, .012))
    for x in (-.061, .061):
        bolt("optic_steel", x, .207, -.096, .014)
    for z in (-.965, .115):
        box("trap_black", (0, -.31, z), (2.86, .17, .353), .02)
        for s in (-1, 1):
            box("trap_iron", (0, -.097, z+s*.155), (2.86, .412, .041))
            box("trap_steel", (0, .116, z+s*.155), (2.88, .038, .052))
            box("trap_iron", (s*1.42, -.097, z), (.038, .412, .319))
        for x in (-1.27, -.64, 0, .64, 1.27):
            bolt("trap_steel", x, -.017, z-.176)
        for x in (-1.06, 1.06):
            bar("trap_iron", (x, .019, z), .085, .431, 1)
            turn("trap_steel", (x, 0, z), [(.168,.085),(.222,.116),(.247,.116),(.247,.099),(.17,.073)], 24, 1, caps=False)
            bar("trap_black", (x, .219, z), .095, .012, 1)
    transfer_parts()


def transfer_parts():
    # 대표 구성. 검사 카메라와 고리 조명, 뒤판 쪽 고정대
    box("camera_black", (0, 0, .251), (.335, .306, .231), .022)
    box("camera_steel", (0, 0, .131), (.306, .291, .041))
    for x in (-.121, .121):
        for y in (-.116, .116):
            bolt("camera_iron", x, y, .108)
    bar("camera_iron", (0, 0, .072), .102, .14, n=40)
    bar("camera_black", (0, 0, -.001), .089, .069, n=40)
    bar("camera_blue", (0, 0, -.038), .053, .012, n=40)
    turn("camera_red", (0, 0, 0), [(.071,.15),(.031,.15),(.022,.143),(.022,.11),(.031,.105),(.071,.105)], 48, caps=False)
    for i in range(16):
        a = i*math.pi/8
        bar("camera_white", (.126*math.cos(a), .126*math.sin(a), .021), .009, .008, n=10)
    box("mast_iron", (0, .615, 0), (.152, 2.01, .193))
    box("mast_black", (0, .61, -.10), (.036, 1.88, .014))
    box("mast_steel", (0, -.335, 0), (.31, .11, .36))
    for y in (0, .4, 1.43):
        bolt("mast_steel", 0, y, -.112)
    # 검사와 접기용 받침 롤
    bar("rest_steel", (0, 0, 0), .069, 1.09, n=32)
    bar("rest_iron", (0, 0, 0), .033, 1.263)
    bolt("rest_black", 0, 0, -.633, .031)
    box("bearing_black", (0, 0, .12), (.153, .102, .38))
    box("bearing_steel", (0, 0, .307), (.185, .15, .068))
    for x in (-.05,.05):
        bolt("bearing_steel", x, 0, -.072)
    # 집게 레일과 교환 가능한 손가락
    box("beam_iron", (0, 0, 0), (3.41, .151, .217), .015)
    for s in (-1,1):
        box("beam_steel", (0, s*.047, -.117), (3.34, .023, .026))
        box("beam_black", (s*1.64, 0, -.01), (.125, .196, .262))
    box("jaw_black", (0, -.343, 0), (.069, .64, .143))
    box("jaw_iron", (0, -.018, -.025), (.115, .176, .239))
    box("jaw_steel", (0, -.57, 0), (.079, .20, .17))
    for y in (-.611,-.53,-.047,.023):
        bolt("jaw_steel", 0, y, -.147 if y>-.1 else -.087,.014)
    box("deck_iron", (0, -.201, 0), (4.84, .39, 1.1), .02)
    box("deck_black", (0, -.033, 0), (4.71, .068, 1.04))
    for i in range(-5,6):
        bolt("deck_steel", i*.43, -.163, -.554,.022)
    for side in (-1, 1):
        box("riser_iron", (side*.634, -.704, .91), (.56, .63, 1.05), .02)
        box("riser_black", (side*.634, -.443, .91), (.58, .105, 1.07))
    for x in (-.8, -.58, .58, .8):
        bolt("riser_steel", x, -.55, .381)
    # 위아래 공구를 받치는 팔
    box("yoke_iron", (0, 0, .826), (.35, .124, 1.21))
    box("yoke_black", (0, 0, .249), (.65, .11, .239))
    for x in (-.24, 0, .24):
        bolt("yoke_steel", x, 0, .127)
    for x in (-.123,.123):
        bar("yoke_steel", (x, .146, .235), .067, .19, 1)
        box("yoke_black", (x, .252, .235), (.15, .048, .159))
        for dx in (-.073, .073):
            bar("yoke_iron", (x+dx,.152,.235), .008, .19, 1, 12)
    box("clamp_black", (0,.036,0), (.082,.072,.079))
    bar("clamp_steel", (0,.091,0), .031,.059,1)
    bolt("clamp_steel", 0,.036,-.041,.014)
    # 대표 구성, 화면용 값. 노칭 머리가 막대 아래 안내판을 따라 앞뒤로 움직인다.
    box("lensrail_iron", (0, 0, -.13), (.154, .048, .37))
    for x in (-.047, .047):
        box("lensrail_steel", (x, -.029, -.171), (.023, .016, .285), .003)
        bolt("lensrail_steel", x, 0, -.316, .012)
    # 두 실린더의 간격과 누름쇠 사이의 차이는 가로 받침으로 잇는다.
    box("clampbar_black", (0, 0, 0), (.35, .046, .18))
    for x in (-.123, .123):
        bolt("clampbar_steel", x, 0, -.091, .013)
    # 접기 금형의 각 축이 닿는 긴 안내 블록
    box("dieguide_iron", (0, 0, 0), (.114, .052, .41))
    for x in (-.032, .032):
        bolt("dieguide_steel", x, 0, -.206, .014)


def seal_parts():
    # 화면용 값. 공통 구동부의 원점은 막대가 나오는 면, 누름쇠의 원점은 아래 면이다.
    box("ram_iron", (0, .21, .76), (.31, .19, 1.36), .019)
    box("ram_black", (0, .21, 1.36), (.52, .43, .14), .016)
    bar("ram_steel", (0, .24, 0), .123, .39, 1, 40)
    for y in (.046, .44):
        box("ram_black", (0, y, 0), (.31, .092, .31), .014)
        for x in (-.103, .103):
            bolt("ram_steel", x, y, -.156)
        bar("ram_iron", (.18, y, .045), .026, .09, 0, 12)
    for x in (-.106, .106):
        bar("ram_iron", (x, .24, -.104), .013, .36, 1, 12)
    for i in range(2):
        bar("ram_black", (.22, .046+i*.394, .73), .014, 1.37, 2, 12)
    box("ram_blue", (0, .049, -.16), (.074, .016, .014))
    turn("socket_steel", (0, 0, 0), [(0, .066), (.006, .074), (.042, .074), (.049, .085),
         (.089, .085), (.098, .073), (.125, .073)], 32, 1)
    box("socket_black", (0, .147, 0), (.216, .096, .198), .012)
    for x in (-.07, .07):
        bolt("socket_steel", x, .147, -.10)
    # 4개 기둥과 위판의 안내 통. 가운데 앞은 열어 둔다.
    for x in (-1.04, 1.04):
        for z in (-.51, .61):
            bar("pressbed_steel", (x, 1.20, z), .064, 2.8, 1, 32)
            for y in (-.033, 2.578):
                bar("pressbed_black", (x, y, z), .119, .102, 1)
                bar("pressbed_iron", (x, y+.059, z), .095, .027, 1)
            bar("platen_steel", (x, .084, z), .106, .214, 1)
            bar("platen_black", (x, .174, z), .115, .035, 1)
        box("platen_iron", (x, .06, .05), (.284, .12, 1.39), .017)
        box("pressbed_iron", (x, 2.49, .05), (.34, .139, 1.45), .017)
        for dx in (-.078, .078):
            bolt("platen_steel", x+dx, .058, -.65, .023)
    box("platen_iron", (0, .06, .106), (2.02, .12, .406), .014)
    box("platen_black", (0, .062, -.10), (1.68, .089, .037))
    box("pressbed_iron", (0, 2.49, .07), (2.22, .139, .44), .02)
    box("pressbed_black", (0, -.205, .04), (2.63, .36, 1.48), .034)
    box("pressbed_iron", (0, -.06, .04), (2.69, .10, 1.53), .022)
    for i in range(-3, 4):
        bolt("platen_steel", i*.25, .062, -.12)
        bolt("pressbed_steel", i*.37, -.18, -.705, .024)
    # 왼쪽은 같은 받침을 반 바퀴 돌려 쓴다. 접촉면은 x=0이다.
    box("shoe_black", (.049, 0, 0), (.098, .407, .163), .012)
    box("shoe_iron", (.196, 0, 0), (.206, .279, .219), .014)
    for y in (-.091, .091):
        for x in (.144, .248):
            bolt("shoe_steel", x, y, -.111)
            bolt("shoe_steel", x, y, .111)
    # 두 전극의 전선 연결부
    box("bus_black", (0, .105, .76), (.31, .19, 1.36), .018)
    bar("bus_steel", (0, .18, 0), .13, .18, 1)
    turn("bus_copper", (0, 0, 0), [(0, .078), (.016, .085), (.064, .085),
         (.069, .11), (.12, .11)], 32, 1)
    for x in (-.1, .1):
        bolt("bus_steel", x, .10, .074)
    # 대표 구성. 건조로 안쪽과 단열 문, 둥근 창, 선반
    for side in (-1, 1):
        x = side*1.12
        box("oven_white", (x, 1.03, .24), (.209, 2.4, 1.8), .033)
        box("oven_iron", (x, 1.03, -.664), (.164, 2.33, .046), .013)
        box("oven_black", (side*1.01, 1.03, .26), (.052, 2.23, 1.65))
        for j in range(7):
            bolt("oven_steel", x, .06+j*.318, -.694, .024)
        for y in (.21, 1.79):
            bar("oven_steel", (x, y, -.758), .067, .309, 1)
            box("oven_black", (x, y, -.724), (.129, .11, .144))
    for y in (-.125, 2.19):
        box("oven_white", (0, y, .23), (2.48, .185, 1.84), .025)
    box("oven_panel", (0, 1, 1.24), (2.15, 2.4, .29))
    for y in (-.049, 1.99):
        box("oven_steel", (0, y, .12), (2.04, .078, 1.37))
        box("oven_black", (0, y, -.571), (1.95, .061, .043))
        for i in range(-5, 6):
            box("oven_iron", (i*.171, y, -.595), (.114, .038, .012))
    for x in (-.73,.73):
        box("oven_iron", (x,-.29,.16), (.24,.21,1.39))
    # 문 가운데 둥근 구멍
    bm = mesh("door_white")
    rings = []
    for z, radial in ((-.086, False), (.086, False), (.086, True), (-.086, True)):
        ring = []
        for i in range(56):
            a = (i+.5)*math.tau/56
            x, y = math.cos(a), math.sin(a)
            f = .49 if radial else 1.09/max(abs(x), abs(y))
            ring.append(bm.verts.new(xyz((1.09+x*f, y*f, z))))
        rings.append(ring)
    for j in range(4):
        for i in range(56):
            bm.faces.new((rings[j-1][i-1], rings[j][i-1], rings[j][i], rings[j-1][i]))
    for sign in (-1,1):
        turn("door_iron", (1.09,0,0), [(sign*z,r) for z,r in ((.075,.61),(.114,.61),(.129,.596),
             (.129,.49),(.11,.463),(.01,.463),(.01,.51))], 56, caps=False)
        for i in range(12):
            a = math.tau*i/12
            bolt("door_steel",1.09+.552*math.sin(a),.552*math.cos(a),sign*.135,.024)
    for y in (-.79,.79):
        box("door_black", (.06,y,0), (.18,.13,.212))
    # 열선은 판 위의 한 줄로 잇는다.
    box("heater_black", (0, 0, .014), (.432, 1.42, .098), .02)
    for x in (-.19,.19):
        box("heater_steel", (x, 0, -.044), (.034, 1.39, .03))
        for y in (-.647,.647):
            bolt("heater_steel", x, y, -.062, .013)
    for i in range(10):
        y = -.585+.13*i
        bar("heater_red", (0,y,-.071), .017, .303, 0, 12)
        if i < 9:
            bar("heater_red", ((-1)**i*.143,y+.065,-.071), .017, .137, 1, 12)
    # 대표 구성. 3개의 정량 펌프와 노즐, 진공 방의 위 틀
    box("pump_black", (0, 0, .98), (.25, .459, .92), .025)
    box("pump_iron", (0, 0, .508), (.24, .38, .068))
    bar("pump_steel", (0,0,.409), .094, .476, 1)
    for y in (-.19,.19):
        bar("pump_black", (0,y,.409), .116, .064, 1)
    box("pump_blue", (0,.144,.31), (.086,.024,.025))
    for i in range(5):
        box("pump_iron", (-.021,.081-i*.036,.312), (.069 if i%2 else .093,.009,.012))
    box("manifold_iron", (0, 0, 0), (2.92,.131,.186), .014)
    for i in range(-5,6):
        bolt("manifold_steel", i*.268,0,-.096,.019)
    box("manifold_black", (0,0,.099), (2.94,.078,.047))
    for x in (-1.51,1.51):
        box("hood_iron", (x, -.91, .02), (.074,1.82,1.16))
        box("hood_black", (x, -.905, -.572), (.087,1.83,.046))
        for i in range(5):
            bolt("hood_steel", x,-.12-i*.392,-.598)
    for z in (-.55,.59):
        box("hood_iron", (0,0,z), (3.09,.062,.075))
        box("hood_black", (0,-1.809,z), (3.07,.035,.067))
    # 이송대와 튜브 공급 롤
    for x in (-.34,.34):
        box("stand_iron", (x,-.185,0), (.096,.27,.132))
        box("stand_steel", (x,-.332,0), (.19,.102,.206))
        bolt("stand_steel", x,-.164,-.068)
    box("stand_black", (0,-.083,0), (.91,.079,.145))
    bar("supply_blue", (0,0,0), .343, .685, n=56)
    bar("supply_steel", (0,0,0), .086,.811)
    bar("supply_iron", (0,0,-.35), .159,.039,n=36)
    for i in range(6):
        a = i*math.tau/6
        bolt("supply_black", .123*math.cos(a),.123*math.sin(a),-.373)
    box("shear_black", (0,0,0), (.139,.183,.815))
    box("shear_steel", (.088,0,0), (.054,.028,.742))
    for y in (-.051,.051):
        bolt("shear_iron",0,y,-.411,.019)
    # 긴 안내 기둥
    box("tower_iron", (0,1.602,0), (.18,3.974,.194), .013)
    box("tower_black", (0,1.602,-.10), (.051,3.91,.021))
    box("tower_steel", (0,-.332,0), (.326,.107,.357))
    for i in range(8):
        bolt("tower_steel",0,.02+i*.47,-.111)
    # 위쪽 뒤판
    box("header_panel", (0,0,0), (6.49,1.30,.118), .017)
    for x in (-2.57,-1.31,0,1.31,2.57):
        box("header_iron", (x,0,-.091), (.125,1.29,.095))
        for y in (-.53,0,.53):
            bolt("header_steel", x,y,-.143)
    # 열을 주는 통로
    for x in (-.62,.62):
        box("gate_white", (x,.77,0), (.245,1.70,.71), .028)
        box("gate_iron", (x,.77,-.362), (.192,1.61,.042))
        for y in (.048,1.46):
            bolt("gate_steel",x,y,-.387,.028)
        for j in range(6):
            box("gate_black", (x,.60+j*.069,-.388), (.113,.025,.016))
    box("gate_black", (0,-.197,0), (1.58,.371,.81), .024)


SEAL_STAGES = ("insert", "bottom", "terminal", "dry", "fill", "vacuum", "cap", "crimp", "sleeve", "plug", "out")


def preview_seal(kind, place):
    # 화면용 값. 캔과 도구가 맞닿는 높이와 절단 방향을 무대와 맞춘다.
    wide = kind not in ("bottom", "cap", "sleeve", "vacuum")
    r = .43125 if wide else .225
    h = 1.5 if kind in ("dry", "fill", "sleeve", "plug", "out") else 1.59
    cut = kind not in ("plug", "sleeve", "out")
    back = 1.22 if kind == "insert" else 0
    floor = -.98 if kind == "terminal" else -.30 if kind == "out" else 0
    place("station", (1.04 if kind == "out" else 0, floor, back))
    if kind in ("insert", "sleeve", "bottom", "terminal"):
        place("header", (0,3.46+floor,1.49+back))
    def shell(x,y,z,r,high,mat,open_front=True,inner=.9):
        bm = mesh("sample_"+mat)
        last = None
        gap = math.radians(58 if open_front else 0)
        for i in range(49):
            a = gap + (math.tau-gap*2)*i/48
            row = [bm.verts.new(xyz((x+rr*math.sin(a),y+dy,z-rr*math.cos(a))))
                   for rr,dy in ((r,0),(r,high),(inner*r,high),(inner*r,0))]
            if last:
                for j in range(4):
                    bm.faces.new((last[j-1],last[j],row[j],row[j-1]))
            else:
                bm.faces.new(row)
            last = row
        bm.faces.new(last)
    def cell(x,y,z,full=True):
        shell(x,y,z,r,h,"steel",cut and full,.944)
        if not full:
            return
        if cut:
            lift = .48 if kind=="insert" else 0
            for j in range(12):
                shell(x,y+.043+lift,z,r*(.91-j*.065),1.31,"film" if j%2 else "edge",True,.932)
            if kind == "fill":
                shell(x,y+.03,z,r*.929,.57,"blue",True,.04)
        if kind in ("dry","cap","crimp","fill","plug","out"):
            shell(x,y+1.39+(.37 if kind=="cap" else 0),z,r*.90,.052,"steel",cut,.115)
    def shaft(x,y0,y1,z=0,rad=.048,mat="steel"):
        bar("sample_"+mat,(x,(y0+y1)/2,z),rad,abs(y1-y0),1)
    def press(y,at):
        place("ram",(0,y,0))
        place("socket",(0,at,0))
        shaft(0,at+.17,y)
    def grips(y):
        for s in (-1,1):
            place("shoe",(s*r,y,0),ry=0 if s>0 else math.pi)
            bar("sample_steel",(s*(r+.29+1.15)/2,y,0),.047,1.15-r-.29,0)
            box("sample_black",(s*1.22,y,.66),(.23,.29,1.55))
    if kind != "out":
        cell(0,0,0)
    if kind == "insert":
        track = 2*r+.17
        shaft(0,-.34,0,track,track+r+.09,"iron")
        shaft(0,0,.24,track,track-r-.026,"black")
        for i in range(1,6):
            a = math.pi*i/3
            x,z = track*math.sin(a),track*(1-math.cos(a))
            cell(x,0,z,False)
            shaft(x,.002,.036,z,r+.055,"black")
        shell(0,.122,0,r+.055,.12,"iron",True,.89)
        shell(0,h,0,r+.05,.107,"steel",True,.91)
        shaft(0,1.84,1.905,0,r*.68)
        press(3.46,1.905)
        for s in (-1,1):
            place("tower",(s*1.77,0,1.43))
        place("beam",(0,3.49,1.43))
        return (-.24,1.515,0),8,8,6.103
    if kind in ("bottom","terminal"):
        grips(.68)
        if wide:
            shaft(0,-.019,.04,0,.15)
            place("socket",(0,-.123,0),rz=math.pi)
            shaft(0,-.123,-.019,0,.068,"copper")
            place("ram",(0,-.79,0),rz=math.pi)
            shaft(0,-.79,-.297)
            return (0,.54,0),-12,-17,4.64
        place("bus",(0,0,0),rz=math.pi)
        press(3.65,1.74)
        shaft(0,.015,1.74,0,.03,"copper")
        for y in (-.07,1.884):
            box("sample_black",(-.98,y,.20),(.217,.161,.194))
            bar("sample_black",(-.511,y,0),.039,.91,0)
            bar("sample_black",(-.96,y,.107),.039,.227)
        place("tower",(-.98,0,.31))
        return (0,.85,0),-10,6,4.58
    if kind=="dry":
        place("oven",(0,-.028,0))
        place("door",(-1.12,1,-.755),ry=math.radians(120))
        for s in (-1,1):
            place("heater",(s*.706,.851,1.036))
        return (-.23,.94,0),-11,9,5.58
    if kind in ("fill","vacuum"):
        place("deck",(0,-.038,0))
        place("hood",(0,1.84,0))
        y = 2.02 if wide else 2.32
        place("manifold",(0,y,0))
        for s in (-1,1):
            place("mast",(s*1.68,0,.21))
            shaft(s*1.68,1.57,2.5,.21)
            shaft(s*1.6,1.84,2.48,.48,.029)
            box("sample_iron",(s*1.57,1.84,.48),(.21,.092,.234))
            box("sample_black",(s*1.68,2.52,.738),(.244,.19,1.4))
            box("sample_black",(s*1.55,y,.067),(.37,.179,.39))
        for x in (-2*r-.11,0,2*r+.11):
            if x:
                cell(x,0,0)
            place("pump",(x,2.29,0))
            place("socket",(x,y-.25,0))
            shaft(x,1.43 if wide else 1.88,y-.25,0,.028)
            shaft(x,-.038,0,0,r+.039,"iron")
            bar("sample_film",(x,2.09,.21),.026,.40)
            shaft(x,2.09,y-.13,.027,.026,"film")
        return (0,1.097,0),-7,9,5.34
    if kind in ("crimp","cap"):
        place("pressbed",(0,-.028,0))
        shaft(0,-.038,0,0,r+.039,"iron")
        grips(.641)
        place("ram",(0,2.52,0))
        if kind=="crimp":
            shell(0,1.52,0,r+.08,.18,"iron",True,.666)
            place("platen",(0,1.7,0))
            shaft(0,1.8,2.52,0,.097)
        else:
            shaft(0,1.812,1.874,0,.096)
            place("socket",(0,1.874,0))
            shaft(0,1.99,2.52)
            tip = Vector((0,1.812,.09))
            axis = Vector((-.68,-.18,-.71)).normalized()
            guide = tip+axis*1.04
            for group,offset in (("socket",.38), ("samplepin",0)):
                if group == "samplepin":
                    bar("samplepin_copper",(0,.19,0),.014,.38,1)
                    bar("samplepin_steel",(0,.8,0),.031,.48,1)
                    finish("samplepin_copper")
                    finish("samplepin_steel")
                before = set(bpy.context.scene.objects)
                place(group,tuple(tip+axis*offset))
                for ob in set(bpy.context.scene.objects)-before:
                    ob.rotation_euler = Vector((0,0,1)).rotation_difference(Vector(xyz(axis))).to_euler()
            box("sample_black",guide,(.18,.173,.18))
            box("sample_iron",(guide.x,guide.y,(1.43+guide.z)/2),(.125,.11,1.43-guide.z))
        return (0,1,0),-13,8,4.68+.58*r
    if kind=="sleeve":
        place("gate")
        for s in (-1,1):
            place("heater",(s*.496,.759,0),ry=s*math.pi/2)
            place("tower",(s*.871,0,.529))
            x = s*(r+.116)
            box("sample_iron",(s*.873,1.53,.014),(.217,.143,1.16))
            box("sample_black",(x,1.53,-.25),(.065,.067,.56))
            bar("sample_steel",((s*.87+x)/2,1.53,-.49),.027,.87-abs(x),0)
            place("clamp",(x+s*.027,1.53,0),rz=s*math.pi/2)
        place("supply",(-1.56,2.24,0))
        bar("sample_steel",(-1.56,2.24,.91),.072,1.08)
        place("shear",(.419,3.137,0),rz=math.pi)
        bar("sample_steel",(.61,3.137,0),.031,.42,0)
        box("sample_iron",(.866,3.137,.231),(.176,.184,.66))
        box("sample_blue",(-.589,3.223,0),(1.078,.014,.68))
        box("sample_blue",(-1.217,2.687,0),(.014,.894,.68))
        bar("sample_steel",(-1.128,3.134,0),.083,.742)
        bar("sample_steel",(-1.128,3.134,.88),.035,1.1)
        bar("sample_steel",(-.05,3.173,0),.045,.75)
        bar("sample_steel",(-.05,3.173,.88),.023,1.1)
        box("sample_blue",(0,3.165,0),(.014,.086,.68))
        shell(0,.10,0,r+.022,1.5,"blue",False,.974)
        return (-.30,1.60,0),-3,0,6.39
    if kind=="plug":
        place("deck")
        place("optic",(-.57,1.86,.05))
        box("sample_iron",(-.57,2.16,.795),(.188,.114,1.29))
        box("sample_black",(-.285,2.16,1.31),(.77,.16,.233))
        ribbon("sample_red",[(-.57,1.86,-.6),(.05,1.47,-.6)],.009,.009)
        press(2.29,1.89)
        shaft(0,1.71,1.89,0,.027)
        shaft(0,1.43,1.47,0,.066,"copper")
        return (0,.98,0),-22,33,4.36
    cell(1.536,.038,-.11)
    bm = mesh("sample_iron")
    for i in range(33):
        u = i/32
        x,y,z = u*2.56,-.24*max(0,4*u-3),.184*math.sin(u*math.tau)
        ang = math.atan(.184*math.tau*math.cos(u*math.tau)/2.56)
        row = []
        for side in (-1,1):
            dx,dz = -math.sin(ang)*side*.54,math.cos(ang)*side*.54
            for dy in (-.08,0) if side < 0 else (0,-.08):
                row.append(bm.verts.new(xyz((x+dx,y+dy,z+dz))))
            if i%4==0:
                box("sample_black",(x+dx,y+.052,z+dz),(.044,.18,.044))
            bar("sample_steel",(x+dx,y+.142,z+dz),.019,.142,0)
        if i:
            for j in range(4):
                bm.faces.new((prev[j-1],prev[j],row[j],row[j-1]))
        prev = row
        if i%8==0:
            place("stand",(x,-.30,z))
            box("sample_iron",(x,(y-.43)/2,z),(.29,y+.27,.178))
    shaft(-.671,-.17,-.01,0,1.14,"black")
    shaft(-.671,-.685,-.17,0,.46,"iron")
    shaft(1.536,0,.038,-.11,r+.039,"black")
    return (1.14,.64,0),-8,23,5.28


# 라인 전용. 부품 치수와 간격은 모두 화면용 값이다. 바닥 중앙이 원점이다.
# 큰 면의 모서리만 두 단으로 다듬고 작은 선은 평면으로 묶어 그린다.
def line_box(key, pos, size, radius=0):
    bm = mesh("line_"+key)
    x, y, z = pos
    w, h, d = (v/2 for v in size)
    if not radius:
        verts = bmesh.ops.create_cube(bm, size=1)["verts"]
        for v in verts:
            v.co = tuple(a+b*c for a, b, c in zip(xyz(pos), xyz(size), v.co))
        return
    r = min(w, h, radius)
    outline = [(x+sx*(w-r)+r*math.cos(a), y+sy*(h-r)+r*math.sin(a))
               for i, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1)))
               for a in (math.pi*i/2, math.pi*(i+.5)/2, math.pi*(i+1)/2)]
    rings = [[bm.verts.new((u, z+dz, v)) for u, v in outline] for dz in (-d, d)]
    for ring in rings:
        bm.faces.new(ring)
    a, b = rings
    for j in range(len(a)):
        bm.faces.new((a[j-1], a[j], b[j], b[j-1]))


def line_round(key, pos, r, length, axis=1, n=12):
    turn("line_"+key, pos, [(-length/2, r), (length/2, r)], n, axis)


# 외함 폭, 작업대 높이, 위판 높이, 깊이
LINE_CASES = {"open": (2.08, .76, 2.42, 1.8), "test": (3, .84, 2.33, 1.8),
              "dry": (2.1, .22, 2.22, 1.9), "age": (2.4, .28, 2.36, 2),
              "charge": (2.2, .18, 2.60, 1.6)}


def line_case(kind):
    w, base, top, d = LINE_CASES[kind]
    closed = kind in ("dry", "age", "charge")
    side, front, mid = w/2-.055, -d/2, (base+top)/2
    def block(c, *args):
        line_box(kind+"_"+c, *args)

    def disc(c, *args):
        line_round(kind+"_"+c, *args)

    # 아래쪽의 받침 발, 문 사이의 고무 줄, 손잡이와 공기 구멍
    block("black", (0, base/2, 0), (w-.07, base-.09, d-.07), .025)
    block("iron", (0, base-.035, 0), (w, .07, d), .016)
    for s in (-1, 1):
        for z in (front+.14, -front-.14):
            disc("black", (s*(side-.10), .04, z), .08, .08, 1, 8)
        block("white", (s*(w/4-.008), (base+.015)/2, 0), (w/2-.042, base-.15 if not closed else base-.11, d-.015), .022)
        if not closed:
            block("black", (s*.14, base-.195, front), (.17, .052, .04), .012)
            for j in range(3):
                block("panel", (s*(side-.24), .2+j*.057, front), (.26, .023, .018))
        block("steel", (s*side, mid, 0), (.095, top-base, .10 if closed else .082))
        for z in (front+.05, -front-.05):
            block("steel", (s*side, mid, z), (.098, top-base, .095))
        block("black", (s*side, mid, front), (.024, top-base-.08, .016))
        block("steel", (s*side, top-.044, 0), (.105, .088, d))
        block("glass", (s*side, mid, front/2), (.028, top-base-.12, -front-.08))
        block("white" if closed else "glass", (s*side, mid, -front/2), (.055, top-base-.1, -front-.08))
        for y in (base+.085, top-.093):
            block("iron", (s*side, y, front-.012), (.103, .135, .032), .012)
            bolt("line_"+kind+"_steel", s*side, y, front-.029, .023)
        if closed:
            block("cover", (s*(side-.045), mid, front-.036), (.15, top-base, .085), .019)
            block("black", (s*(side-.034), mid, front-.098), (.052, .32, .062), .013)
        else:
            block("black", (s*side, mid, front+.29), (.13, .24, .045))
    if closed:
        block("glass", (0, mid, front-.04), (w-.28, top-base-.05, .026))
        block("cover", (0, top-.06, 0), (w, .12, d), .023)
        block("black", (0, top-.058, front-.015), (w-.35, .08, .038))
    else:
        block("white", (0, top-.06, -front-.27), (w, .12, .54), .025)
    if closed:
        for j in range(5):
            block("iron", (0, top+.004, -.13-j*.092), (w*.60, .012, .038))
        for s in (-1, 1):
            block("iron", (s*(side-.13), top+.005, -.26), (.022, .013, .68))
    # 뒤판의 세로 이음선과 두 개의 배선 홈
    block("panel", (0, mid, -front-.06), (w-.14, top-base-.06, .115))
    for s in (-1, 1):
        block("iron", (s*w*.29, mid, -front-.123), (.04, top-base-.12, .024))
    for y in (base+.12, top-.19):
        block("steel", (0, y, -front-.138), (w-.14, .036, .046))
    # 위쪽 공기 순환 장치와 보호 살
    for s in (-1, 1):
        x, z = s*w*.195, -front-.265
        disc("iron", (x, top+.015, z), .213, .038, 1, 16)
        disc("black", (x, top+.04, z), .179, .023, 1, 16)
        for j in range(-2, 3):
            block("steel", (x, top+.057, z+j*.062), (.365-.04*abs(j), .014, .018))
        disc("iron", (x, top+.067, z), .052, .02, 1, 8)


def line_models():
    for kind in LINE_CASES:
        line_case(kind)
    # 신호등과 조작 화면은 설비마다 같은 부품을 옮겨 쓴다.
    b, c = line_box, line_round
    c("tower_black", (0, .029, 0), .10, .058)
    c("tower_steel", (0, .094, 0), .038, .10)
    c("tower_black", (0, .275, 0), .074, .326)
    for i, color in enumerate(("green", "gold", "red")):
        c("tower_"+color, (0, .174+i*.10, 0), .082, .086, 1, 16)
    b("console_steel", (-.035, 0, .154), (.085, .09, .31))
    b("console_black", (0, 0, 0), (.366, .302, .092), .028)
    b("console_blue", (0, .027, -.049), (.301, .185, .012), .012)
    for j in range(3):
        b("console_steel", (-.067+j*.08, .025, -.058), (.038, .055+j*.033, .008))
    for j in range(3):
        b("console_steel", (-.122+j*.062, -.105, -.05), (.04, .025, .015))
    c("console_red", (.114, -.104, -.06), .032, .042, 2, 10)

    # 안내 축과 이송대. 고정 축은 뒤판에 붙이고 이송대만 위아래로 움직인다.
    b("guide_black", (0, 1.56, .685), (.24, 1.52, .21), .028)
    for s in (-1, 1):
        c("guide_steel", (s*.073, 1.56, .545), .029, 1.48, 1, 8)
    for y in (.87, 2.25):
        b("guide_black", (0, y, .55), (.245, .106, .16), .014)
    b("head_iron", (0, .208, .355), (.176, .119, .814), .014)
    b("head_black", (0, .207, .72), (.273, .20, .145), .022)
    b("head_black", (0, .206, 0), (.258, .17, .22), .022)
    b("head_blue", (0, .232, -.113), (.112, .023, .011))
    turn("line_head_steel", (0, 0, 0), [(0, .05), (.015, .062), (.065, .062),
         (.065, .093), (.12, .093), (.126, .087)], 12, 1)

    # 와인더의 지그재그 안내 롤과 받침. 유니티에서 돌아가는 롤 중심과 같은 자리다.
    for x, y in ((-.70, 2.015), (-.73, 1.64), (-.73, 1.255), (-.10, .98), (.53, 1.62)):
        c("web_iron", (x, y, .624), .18, .33, 2)
        c("web_steel", (x, y, -.352), .056, .116, 2)
        c("web_black", (x, y, -.423), .030, .03, 2, 6)
    for s in (-1, 1):
        for j in range(4):
            x, y = -.392+j*.155, (2.10 if s > 0 else 1.25) - s*.164*(j%2)
            c("web_steel", (x, y, .213), .043, 1.14, 2, 10)
            c("web_black", (x, y, -.365), .024, .036, 2, 6)
        path = [(-.70, 2.165) if s > 0 else (-.73, 1.105)]
        for j in range(4):
            x = -.392+j*.155
            y = (2.10 if s > 0 else 1.25) - s*.164*(j%2)
            path.append((x, y+s*(1 if j%2 == 0 else -1)*.046))
        ribbon("line_web_film", [(x, y, 0) for x, y in path], .015, .67)
    for v in mesh("line_web_film").verts:
        v.co.y += .075
    b("web_iron", (-.145, 1.735, .09), (.79, .052, .76))
    # 노칭 뒤 띠의 가장자리 절단선
    for j in range(9):
        b("notch_black", (.018+.065*j, 1.337, -.455), (.019, .016, .137))


def finish(only=None):
    for key in [only] if only else list(parts):
        bm = parts.pop(key)
        name = "cyf_" + key
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        for f in bm.faces:
            f.smooth = True
        for e in bm.edges:
            e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(3.2) < math.radians(32)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        if not key.startswith(("web", "sample", "band", "line_sample_")):
            ob = bpy.data.objects.new(name, me)
            bpy.context.collection.objects.link(ob)
        models[key] = me
        me.calc_loop_triangles()
        print(name, len(me.loop_triangles))



def export():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT), object_types={"MESH"}, use_mesh_modifiers=True,
                             mesh_smooth_type="OFF", axis_forward="Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, bake_anim=False)
    print("FBX", OUT.stat().st_size)


def clear_scene():
    for ob in list(bpy.context.scene.objects):
        bpy.data.objects.remove(ob, do_unlink=True)


def ribbon(key, samples, width, depth):
    # 유니티와 같은 원호와 직선의 단면 네 모서리를 잇는다.
    bm = mesh(key)
    prev = None
    for x, y, angle in samples:
        ring = [bm.verts.new(xyz((x-math.sin(angle)*a, y+math.cos(angle)*a, b)))
                for a, b in ((width/2, depth/2), (-width/2, depth/2),
                             (-width/2, -depth/2), (width/2, -depth/2))]
        if prev:
            for j in range(4):
                bm.faces.new((prev[j-1], prev[j], ring[j], ring[j-1]))
        else:
            bm.faces.new(ring)
        prev = ring
    bm.faces.new(prev)


def preview_station(kind, place):
    # 무대와 같은 자리에서 공구가 닿는 순간을 그린다.
    def connect(a, b, diameter, color="steel"):
        a, b = Vector(xyz(a)), Vector(xyz(b))
        key = "samplewire"+str(len(models))+"_"+color
        bar(key, (0, 0, 0), diameter/2, (b-a).length, n=16)
        finish(key)
        ob = place(key.split("_")[0], xyz((a+b)/2))
        ob.rotation_mode = "QUATERNION"
        ob.rotation_quaternion = (b-a).to_track_quat("Y", "Z")

    if kind in ("tab", "apply", "notch"):
        place("station")
        place("feed")
        if kind == "notch":
            place("trap")
        for i, z in enumerate((-.54, .54)):
            x = -.8128*i
            foil = "sample_foil" if i else "sample_steel"
            coat = "sample_graphite" if i else "sample_black"
            place("bridge", (0, 1.36, z-.23))
            for side in (-1, 1):
                d = .85 if kind == "notch" else .72
                bar(coat, (side*1.64,.092,z-(d-.72)/2), .24, d, n=48)
                bar(foil, (side*1.64,.092,z-d+.354), .229,.012,n=48)
            box(foil, (0,.341,z), (3.28,.018,.72))
            if kind == "notch":
                box(coat, (0,.358,z), (3.28,.016,.72))
                for j in range(28):
                    box(foil, ((j-13.5)*.08,.341,z-.425), (.066 if j < 17 else .08,.018,.13), .001)
                for side in (-1,1):
                    box(foil,(side*1.38,.341,z-.425),(.52,.018,.13))
                x = .23
                place("truck", (x,1.36,z-.23))
                place("optic", (x,.62,z-.428))
                place("lensrail", (x,1.01,z-.23))
                connect((x,1.01,z-.23),(x,1.36,z-.23),.058)
                connect((x,.62,z-.428),(x,.35,z-.428),.009,"red")
                continue
            for s in (-1,1):
                box(coat, ((x+s*1.76)/2,.36,z), (1.52-s*x,.02,.72),.002)
            box("sample_steel", (x,.359,z-.33), (.145,.018,.39))
            z -= .23
            place("anvil", (x,.332,z))
            place("truck", (x,1.36,z))
            for j in (-1,0,1):
                bar("sample_gold", (x,.37,z+j*.06),.022,.006,1)
            if kind == "tab":
                place("horn", (x,.368,z+.018))
                connect((x,.848,z),(x,1.36,z),.065)
            else:
                place("bracket",(x,.486,z))
                place("applicator",(x,.486,z))
                place("reel",(x+.324,.831,z))
                connect((x,.886,z),(x,1.36,z),.058)
                box("sample_gold",(x-.082,.377,z),(.165,.008,.25))
                angle = math.atan2(.345,.324)-math.acos(-.046/math.hypot(.324,.345))
                samples = [(x+.105*math.sin(q),.486-.105*math.cos(q),q)
                           for q in [(angle+math.pi/2)*j/6 for j in range(7)]]
                samples.append((x+.324+.151*math.cos(angle),.831+.151*math.sin(angle),angle+math.pi/2))
                key = "sampletape"+str(i)+"_gold"
                ribbon(key,samples,.007,.25)
                finish(key)
                place(key.split("_")[0],(0,0,z))
        return ((0,.55,0),-26,39,5.38) if kind == "notch" else ((0,.59,0),13,31,5.54)

    scan, pick = kind == "scan", kind == "pick"
    r = .209 if scan else .401
    bottom, top = (.005, 1.32) if scan else ((.007,1.26) if pick else (.043,1.297))
    place("station",(0,0,0 if scan or pick else -.63))
    mid = (top+bottom)/2
    if scan or pick:
        place("deck")
    if not pick:
        for side in (-1,1):
            x,z = side*(r+.069)*.8,(r+.069)*.6
            place("rest",(x,mid,z),math.pi/2)
            place("mast",(x+side*.288,0,z+.216))
            for dy in (-.594,.594):
                place("bearing",(x,mid+dy,z),ry=side*math.atan2(.8,.6))
    for x in ((-.822,.31,1.442) if pick else (0,)):
        h = .33 if pick else 0
        turn("sample_film",(x,mid+h,0),[(bottom-mid,r),(top-mid,r),(top-mid,.047),(bottom-mid,.047)],64,1,False)
        if scan:
            box("sample_gold",(x,mid,-r),(.15,.125,.008))
            continue
        for y in (bottom+h+.104,top+h-.104):
            bar("sample_blue",(x,y,0),r+.003,.1875,1,64)
        if kind == "fold":
            for j in range(3):
                radius = (.36,.29,.22)[j]
                rise = (.006,.045,.07)[j]
                for q in range(18):
                    a = q*math.tau/18
                    bar("sample_foil",(radius*math.sin(a),top+rise/2,radius*math.cos(a)),.024,rise,1,10)
                turn("sample_steel",(0,top+rise,0),[(0,radius),(0,radius-.065),(.065,radius-.065),(.065,radius)],48,1,False)
                connect((0,top+rise+.06,radius-.033),(0,1.98,radius-.033),.038)
            continue
        bm = mesh("sample_foil")
        rings = []
        for j in range(96):
            a = j*math.tau/96
            rad = r*.96*(1-.17*max(0,math.cos(a*6))**2)
            rings.append([bm.verts.new(xyz((x+d*math.sin(a),top+h+y,-d*math.cos(a))))
                          for d,y in ((.047,0),(rad,0),(rad,.0155),(.047,.0155))])
        for j,ring in enumerate(rings):
            for n in range(4):
                bm.faces.new((ring[n-1],ring[n],rings[j-1][n],rings[j-1][n-1]))
        for row in range(5):
            a = row*math.tau/5
            for j in range(11):
                radial = .081+(.28-.081)*j/10
                off = 0 if j in (0,10) else r*(.054 if j%2 else -.054)
                point = (x+math.sin(a)*radial+math.cos(a)*off,top+h+.017,-radial*math.cos(a)+math.sin(a)*off)
                if j:
                    connect(last,point,.015,"gold")
                last = point
        if pick:
            for s in (-1,1):
                place("jaw",(x+s*(r+.0395),mid+h+.84,0))
    if pick:
        y = mid+.33+.84
        place("bridge",(.31,2.30,0))
        place("beam",(.31,y,0))
        for s in (-1,1):
            place("mast",(.31+s*2.01,0,.41))
            place("truck",(.31+s*.71,2.30,0))
            connect((.31+s*.71,2.30,0),(.31+s*.71,y,0),.071)
        return (.31,.99,0),-7,10,4.90
    if scan:
        place("mast",(-1.17,0,.24))
        ob = place("camera",(-.719,mid,-.030))
        for part in bpy.context.scene.objects:
            if part.name.startswith("cyf_camera_"):
                part.rotation_euler.z = math.atan2(.985,.17)
        connect((-.975,mid,.014),(-1.17,mid,.24),.105)
        connect((-.719,mid,-.030),(-.167,mid,-.125),.008,"red")
        connect((-.167,.016,-.125),(-.167,1.31,-.125),.012,"red")
        return (-.20,.74,0),-22,17,4.07
    place("riser")
    for face in range(2):
        y = -.53 if face else 1.98
        place("yoke",(0,y,0),rz=face*math.pi)
        sign = -1 if face else 1
        if kind == "fold":
            place("dieguide",(0,y-sign*.077,.22),rz=face*math.pi)
            continue
        ty = bottom-.005 if face else top+.0155
        place("clampbar",(0,ty+sign*.134,.249),rz=face*math.pi)
        for side in (-1,1):
            place("clamp",(side*.18*r,ty,.74*r),rz=face*math.pi)
            connect((side*.123,ty+sign*.134,.235),(side*.123,y,.235),.045)
        ly = -.39 if face else 1.78
        by = -.67 if face else 2.06
        place("optic",(-.58,ly,.04),rz=face*math.pi)
        place("truck",(-.58,by,.04),rz=face*math.pi)
        connect((-.58,by,.29),(-.58,by,1.44),.13)
        if not face:
            connect((-.58,ly,.04),last,.009,"red")
    return (0,1.03,0),-12,34,4.06


def preview(kind, released=False):
    clear_scene()
    materials = {}
    for key, rgb in colors.items():
        mat = bpy.data.materials.new("cyf_"+key)
        shader = mat.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = tuple(c**2.2 for c in rgb)+(1,)
        shader.inputs["Metallic"].default_value = .81 if key in ("panel", "iron", "steel", "foil") else .05
        shader.inputs["Roughness"].default_value = .28 if key == "steel" else .46
        materials[key] = mat

    def place(group, pos=(0, 0, 0), rx=0, rz=0, ry=0):
        for key, me in models.items():
            if key.split("_")[0] != group:
                continue
            ob = bpy.data.objects.new("cyf_"+key, me)
            bpy.context.collection.objects.link(ob)
            ob.location = xyz(pos)
            ob.rotation_euler = (rx, -rz, -ry)
            me.materials.clear()
            me.materials.append(materials[key.split("_")[-1]])

        return ob

    if kind in ("wind", "bead"):
        place(kind)
    if kind == "wind":
        target, yaw, pitch, dist = (-.13, 1.34, 0), -10, 8, 6.23
        paths = [
            [(-.75, .42, .25), (-.10, .70, 1), (.40, 1.16, -1)],
            [(-1.95, .76, -.23), (-1.32, 1, 1), (-1.17, 1.34, -1), (-1.02, 1, 1),
             (-.87, 1.34, -1), (-.72, 1, 1), (.30, 1.36, -1)],
            [(-1.95, 1.66, -.25), (-1.30, 1.72, 1), (.40, 1.58, -1)],
            [(-1.05, 2.28, -.23), (-.42, 2.36, -1), (-.27, 1.98, 1), (-.12, 2.36, -1),
             (.03, 1.98, 1), (.18, 2.36, -1), (.48, 1.72, 1)]]
        outer, core, depth = (.417, .046875, 1.253) if released else (.216, .043, 1.32)
        turns = 14 if released else 8
        pitch_size = (outer-core)/(turns+1)
        for i, route in enumerate(paths):
            mat = "film" if i%2 else ("graphite" if i == 0 else "black")
            x, y, r = route[0]
            r = math.copysign((.27 if i%2 else .30)*math.sqrt(.46), r)
            place("flange", (x, y, 0))
            place("hub", (x, y, 0))
            h = depth-(.001 if i%2 else 0)
            bar("sample_"+mat, (x, y, 0), abs(r), h, n=48)
            if not i%2:
                bar("sample_"+("foil" if not i else "edge"), (x, y, -h/2-.002), abs(r)*.965, .006, n=48)
            if i == 2:
                for j in range(9):
                    rad = abs(r)*1.93*(.24+.03*j)
                    ribbon("sample_black", [(x+rad*math.sin(a*.05*math.pi), y+rad*math.cos(a*.05*math.pi),
                                             -a*.05*math.pi) for a in range(41)], .004, h+.013)
            width = pitch_size*(.12 if i%2 else .36)
            radius = outer-(.82-.25*i)*pitch_size
            r += math.copysign(width/2, r)
            samples = []
            for a, b, side in route[1:]+[(1.15, 1.20, 0)]:
                q = side*(.055+width/2) if side else -radius
                ang = math.atan2(b-y, a-x)-math.asin((q-r)/math.hypot(a-x, b-y))
                if samples:
                    last = samples[-1][2]
                    n = max(1, math.ceil(abs(ang-last)/.155))
                    for j in range(1, n+1):
                        t = last+(ang-last)*j/n
                        samples.append((x+r*math.sin(t), y-r*math.cos(t), t))
                else:
                    samples.append((x+r*math.sin(ang), y-r*math.cos(ang), ang))
                if side:
                    place("guide", (a, b, 0))
                if not side and released:
                    samples.append((.595, samples[-1][1]+(.595-samples[-1][0])*math.tan(ang), ang))
                else:
                    samples.append((a+q*math.sin(ang), b-q*math.cos(ang), ang))
                x, y, r = a, b, q
            ribbon("sample_"+mat, samples, width, h)
            entry = -ang
            if released:
                entry = -math.atan2((.05-radius), .49)-math.asin(radius/math.hypot(.49, .05-radius))
            spin = math.sqrt(.49**2+.05**2-.1*(outer-pitch_size/2))/outer if released else 0
            start, end = entry-spin, entry+turns*math.tau
            step = math.tau/22
            angles = [start, start+.02]+[j*step for j in range(math.floor((start+.02)/step)+1, math.ceil(end/step))]+[end]
            spiral = []
            for t in angles:
                loss = max(0, t-entry-math.sin(t)+math.sin(entry))/math.tau
                rad = radius-loss*pitch_size
                spiral.append((1.15+rad*math.sin(t+spin), (1.06 if released else 1.2)+rad*math.cos(t+spin), -t-spin))
            ribbon("sample_"+mat, spiral, width, h)
        place("tray", (-.45, 1.620, 0), rz=math.radians(-1.01))
        for side in (-1, 1):
            place("drive", (.66, 2.12 if side > 0 else .74, 0), rz=0 if side > 0 else math.pi)
            place("knife", (.66, 1.88 if side > 0 else 1.02, 0), rz=0 if side > 0 else math.pi)
            mount, end = (2.12, 2.06) if side > 0 else (.74, .84)
            for z in (-.54, .48, -.705, .69):
                bar("sample_steel", (.66, (mount+end)/2, z), .019, abs(mount-end), 1)
        for s in (-1, 1):
            place("guide", (1.15+s*(outer+.055)*.6, 1.06-(outer+.055)*.8, 0))
        swing = math.radians(-52 if released else 0)
        tip = (1.15-.91*math.sin(swing), .29+.91*math.cos(swing))
        z = depth/2+.089+(.17 if released else 0)
        place("arm", (*tip, -z-.115), rz=swing)
        place("chuck", (*tip, -z))
        place("chuck", (1.15, 1.2, z))
        back = depth/2+.08 if released else -depth/2-.012
        bar("sample_steel", (1.15, 1.2, (.96+back)/2), core, .96-back)
        place("tape", (1.66, 1.80, 0))
        theta = 1.83 if released else 1.03
        wx = 1.15+math.sin(theta)*(outer+.167)
        wy = (1.06 if released else 1.2)+math.cos(theta)*(outer+.167)
        place("press", (wx, wy, 0))
        dx, dy = wx-1.66, wy-1.80
        phi = math.atan2(dy, dx)-math.asin(.07/math.hypot(dx, dy))
        ribbon("sample_gold", [(x-r*math.sin(phi), y+r*math.cos(phi), phi)
                for x, y, r in ((1.66, 1.8, .12), (wx, wy, .05))], .007, .125)
        box("band_steel", (0, 0, 0), (math.hypot(dx, dy), .052, .052))
        finish("band_steel")
        place("band", (1.66+dx/2, 1.8+dy/2, .879), rz=math.atan2(dy, dx))
    elif kind == "bead":
        target, yaw, pitch, dist = (.12, .91, 0), -12, 10, 4.96
        for x in (-2.10, -1.05, 1.05, 2.10):
            bar("sample_steel", (x, .79, 1.056), .43, 1.58, 1, 48)
        for s in (-1, 1):
            place("rail", (0, 0, 1.056+s*.46))
            p = (-.499*.87, 0, s*.499*.493)
            place("post", p)
            place("support", (p[0], 1.03, p[2]), -math.pi/2)
        place("slide", (0, 1.35, 0))
        place("fork", (.51, 1.35, 0))
        box("sample_iron", (1.35, .57, .04), (.27, 1.62, .32))
        box("sample_black", (0, -.15, 0), (.46, .21, .46))
        box("sample_steel", (.51, 1.35, 0), (.065, .47, .065))
        bar("sample_steel", (1.27, 1.35, -.078), .041, .84, 0)
        place("table", (0, -.05, 0), -math.pi/2)
        bar("sample_steel", (.51, 1.35, 0), .12, .052, 1)
        bar("sample_iron", (0, 1.79, 0), .068, .32, 1)
        bar("sample_iron", (0, 1.64, 0), .45, .085, 1, 48)
        turn("sample_steel", (0, 0, 0), [(0, .42), (.012, .43), (1.31, .43), (1.35, .39),
             (1.39, .43), (1.60, .43)], 64, 1)
    elif kind in SEAL_STAGES:
        target, yaw, pitch, dist = preview_seal(kind, place)
    else:
        target, yaw, pitch, dist = preview_station(kind, place)
    finish()
    place("sample")
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("cyf_world")
    scene.world.color = (.30, .34, .41)
    target = Vector(xyz(target))
    for x, y, z, energy, width in ((-3, 4, -4, 220, 3), (3, 3, -2, 130, 2), (0, 4, 1, 160, 2)):
        lamp = bpy.data.lights.new("cyf_light", "AREA")
        lamp.energy, lamp.shape, lamp.size = energy, "DISK", width
        ob = bpy.data.objects.new("cyf_light", lamp)
        scene.collection.objects.link(ob)
        ob.location = xyz((x, y, z))
        ob.rotation_euler = (target-ob.location).to_track_quat("-Z", "Y").to_euler()
    camera = bpy.data.cameras.new("cyf_camera")
    scene.camera = ob = bpy.data.objects.new("cyf_camera", camera)
    scene.collection.objects.link(ob)
    a, b = math.radians(yaw), math.radians(pitch)
    ob.location = target+Vector((-math.sin(a)*math.cos(b), -math.cos(a)*math.cos(b), math.sin(b)))*dist
    ob.rotation_euler = (target-ob.location).to_track_quat("-Z", "Y").to_euler()
    camera.lens = 36/(2*1.6*math.tan(math.pi/12))
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 3 if kind in SEAL_STAGES else 5
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 1120, 700
    scene.render.resolution_percentage = 72 if kind in SEAL_STAGES else 100
    scene.render.filepath = str(PREVIEW / (kind+("_finish" if released else "")+".png"))
    bpy.ops.render.render(write_still=True)
    for key in list(models):
        if key.startswith(("sample", "web", "band")):
            del models[key]


def line_preview():
    """게임과 같은 정사영 30도에서 보는 조립과 활성화 설비. 치수는 라인 화면용 값이다."""
    clear_scene()
    scene = bpy.context.scene
    palette = dict(colors, green=(.30, .90, .40), glass=(.79, .88, .93), cover=colors["white"],
                   sleeve=(.20, .42, .62), cell=(.76, .78, .81), roll=(.93, .93, .95))
    materials = {}
    for key, rgb in palette.items():
        m = bpy.data.materials.new("cyf_line_"+key)
        shader = m.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = tuple(c**2.2 for c in rgb)+(1,)
        shader.inputs["Roughness"].default_value = .5
        if key == "glass":
            shader.inputs["Alpha"].default_value = .105
        materials[key] = m

    def place(group, at=(0, 0, 0)):
        for key, me in models.items():
            if key.rsplit("_", 1)[0] != group:
                continue
            ob = bpy.data.objects.new("cyf_"+key, me)
            scene.collection.objects.link(ob)
            ob.location = xyz(Vector(at)+offset)
            me.materials.clear()
            me.materials.append(materials[key.rsplit("_", 1)[1]])

    def block(color, x, y, z, w, h, d):
        line_box("sample_"+color, (x, y, z), (w, h, d))

    def cyl(color, x, y, z, dia, length, axis=1):
        line_round("sample_"+color, (x, y, z), dia/2, length, axis, 20)

    def strip(color, a, b, depth=.67, z=.075):
        angle = math.atan2(b[1]-a[1], b[0]-a[0])
        ribbon("line_sample_"+color, [(*a, angle), (*b, angle)], .018, depth)
        bm = parts["line_sample_"+color]
        bm.verts.ensure_lookup_table()
        for v in list(bm.verts)[-8:]:
            v.co.y += z

    def head(x, y):
        place("line_guide", (x, 0, 0))
        place("line_head", (x, y, -.18))

    def station(kind):
        frame = kind if kind in LINE_CASES else "open"
        w, base, top, depth = LINE_CASES[frame]
        place("line_"+frame)
        place("line_tower", (.055-w/2, top, depth/2-.41))
        place("line_console", (w/2-.02, 1.52 if frame not in ("open", "test") else 1.12, -depth/2-.235))
        if kind in ("tab", "notch"):
            metal = "copper" if kind == "notch" else "steel"
            for x in (-.703, .703):
                cyl("iron", x, 1.12, .38, .119, .82, 2)
                cyl(metal, x, 1.12, -.133, .4, .73, 2)
                cyl("black", x, 1.12, -.53, .14, .071, 2)
            block("black", 0, 1.32, -.07, 1.41, .026, .63)
            block(metal, 0, 1.32, -.455, 1.41, .021, .14)
            block("panel", 0, 1.036, -.075, .9, .552, .55)
            if kind == "tab":
                head(-.19, 1.398)
                head(.31, 1.66)
                block("steel", -.19, 1.36, -.26, .16, .055, .38)
                cyl("gold", .31, 1.66, -.31, .196, .32, 2)
                block("steel", -.19, 1.342, -.38, .13, .018, .50)
            else:
                place("line_notch")
                block("black", .13, .91, -.38, .78, .30, .33)
                block("iron", 0, 1.94, .66, 1.52, .18, .27)
                block("panel", .1, 1.94, .033, .24, .2, 1.06)
                cyl("steel", .1, 1.76, -.455, .185, .2)
                cyl("red", .1, 1.497, -.455, .032, .335)
        elif kind in ("wind", "scan"):
            place("line_web")
            for i, (x, y, a, b, color) in enumerate(((-.70, 2.015, .073, 1.89, "roll"),
                    (-.73, 1.64, -.73, 1.788, "steel"), (-.73, 1.255, .073, 1.456, "roll"),
                    (-.10, .98, .001, .87, "copper"))):
                cyl(color, x, y, .075, .30, .77, 2)
                r = .25-.014*i
                angle = math.atan2(1.62-b, .53-a)+math.asin(r/math.hypot(.53-a, 1.62-b))
                strip(color, (a, b), (.53-r*math.sin(angle), 1.62+r*math.cos(angle)))
            cyl("roll", .53, 1.62, .075, .50, .77, 2)
            cyl("black", .53, 1.62, .17, .097, 1.23, 2)
            head(.247, 1.972)
            block("steel", .247, 1.935, .055, .047, .08, .68)
            if kind == "scan":
                block("iron", .49, .825, -.60, .78, .13, .47)
                cyl("roll", .53, 1.105, -.61, .26, .43)
                block("black", .145, .937, -.61, .097, .35, .14)
                block("red", .145, 1.12, -.61, .185, .174, .20)
                block("red", .315, 1.12, -.61, .23, .021, .021)
                block("steel", .841, 1.22, -.61, .072, .91, .10)
                block("panel", .657, 1.40, -.61, .425, .085, .143)
        elif kind == "disc":
            head(-.30, 1.98)
            head(.18, 1.94)
            head(.61, 1.88)
            cyl("black", -.30, .83, -.18, .72, .14)
            cyl("roll", -.30, 1.225, -.18, .60, .65)
            for y in (.97, 1.48):
                cyl("sleeve", -.30, y, -.18, .606, .085)
            cyl("copper", -.30, 1.57, -.18, .58, .04)
            cyl("iron", -.30, 1.94, -.18, .39, .08)
            strip("red", (-.16, 1.59), (.18, 1.94), .023, -.18)
            block("panel", .61, 1.845, -.18, .36, .08, .27)
            cyl("iron", .61, .805, -.18, .48, .09)
            cyl("roll", .61, 1.17, -.18, .37, .64)
        elif kind == "insert":
            head(-.56, 2.03)
            head(.56, 1.79)
            cyl("iron", 0, .81, -.18, 1.56, .1)
            cyl("panel", 0, .935, -.18, .71, .15)
            for i in range(6):
                x, z = .56*math.cos(i*math.pi/3), -.18+.54*math.sin(i*math.pi/3)
                cyl("cell", x, 1.135, z, .30, .55)
                cyl("black", x, 1.412, z, .244, .009)
            cyl("roll", -.56, 1.78, -.18, .239, .5)
            cyl("copper", .56, 1.645, -.18, .074, .29)
        elif kind in ("bead", "crimp"):
            block("iron", 0, .814, .39, 1.82, .108, .40)
            for i in range(4):
                cyl("cell", -.68+i*.432, 1.158, .39, .30, .58)
            cyl("black", -.35, .807, -.18, .56, .094)
            cyl("cell", -.35, 1.229, -.18, .42, .75)
            for z in (-.327, -.033):
                cyl("panel", -.60, 1.095, z, .081, .67)
                cyl("iron", -.60, 1.26, z, .158, .39)
            cyl("black", -.35, 1.46, -.18, .43, .05)
            block("panel", .76, 1.11, -.18, .21, .70, .34)
            block("steel", .525, 1.46, -.18, .78, .089, .14)
            block("black", .76, 1.46, -.18, .285, .31, .36)
            block("panel", .31, 1.46, -.18, .19, .355, .26)
            for y in (1.31, 1.61):
                block("iron", .15, y, -.18, .38, .057, .14)
            cyl("black", .015, 1.46, -.18, .075, .36)
            cyl("steel", .015, 1.46, -.18, .32, .075)
            h = 1.97 if kind == "crimp" else 1.704
            head(-.35, h)
            cyl("iron", -.35, h-.05, -.18, .47 if kind == "crimp" else .37, .10)
            if kind == "crimp":
                block("panel", -.66, 1.75, -.18, .37, .081, .183)
                block("steel", -.83, 1.41, -.18, .079, 1.30, .082)
        elif kind == "fill":
            block("panel", -.10, .81, -.18, 1.64, .1, .52)
            block("panel", -.10, 1.95, -.18, 1.6, .16, .27)
            for x in (-.845, .645):
                cyl("steel", x, 1.55, -.084, .062, 1.58)
            for i in range(4):
                x = -.7+i*.4
                cyl("cell", x, 1.135, -.18, .28, .55)
                cyl("steel", x, 1.64, -.18, .068, .46)
                cyl("black", x, 1.798, -.18, .143, .16)
                block("iron", x, 1.932, .086, .056, .069, .532)
            block("iron", -.10, 1.932, .35, 1.4, .08, .11)
            cyl("iron", .55, 1.535, .46, .49, 1.55)
            block("green", -.10, 1.95, -.325, .26, .075, .038)
            block("black", .835, 1.205, -.29, .16, .89, .19)
            block("blue", .835, 1.09, -.396, .11, .56, .04)
        elif kind in ("sleeve", "plug"):
            block("iron", 0, .80, -.18, 1.57, .08, .55)
            block("panel", -.84, .80, 0, .27, .08, 1.35)
            cyl("cell", .49, 1.14, -.18, .34, .60)
            skin = "cell" if kind == "plug" else "sleeve"
            cyl(skin, -.38, 1.14, -.18, .34, .60)
            cyl(skin, -.84, .99, -.50, .20, .30)
            if kind == "plug":
                head(.49, 1.88)
                head(-.04, 1.95)
                cyl("iron", .49, 1.785, -.18, .076, .19)
                cyl("copper", .49, 1.465, -.18, .108, .05)
                strip("red", (-.04, 1.95), (.49, 1.49), .02, -.18)
            else:
                head(.49, 1.84)
                head(-.38, 1.84)
                block("iron", .10, 1.41, -.18, .075, 1.3, .10)
                block("black", .233, 1.66, -.18, .34, .077, .16)
                cyl("iron", .49, 1.765, -.18, .44, .15)
                cyl("sleeve", -.38, 1.665, -.18, .4, .35)
                cyl("sleeve", -.68, 2.06, .45, .37, .68, 2)
                cyl("iron", -.68, 2.06, .09, .11, .06, 2)
        elif kind == "test":
            block("black", 0, .87, 0, 2.94, .06, .54)
            for z in (-.30, .30):
                block("steel", 0, .92, z, 2.94, .04, .046)
            cyl("cell", 0, 1.2, 0, .32, .6)
            block("green", 0, 1.2, -.17, .16, .20, .02)
            block("panel", .70, .953, -.78, .26, .226, .19)
            block("steel", .70, 1.057, -.61, .11, .086, .58)
            block("black", .70, 1.057, -.52, .27, .19, .28)
            block("iron", -.7, 2.12, .096, .184, .15, 1.40)
            block("black", -.7, 2.024, -.20, .31, .20, .32)
            cyl("steel", -.7, 1.805, -.20, .23, .25)
            for i in range(5):
                block("green", -1.2+i*.28, .69, -.927, .2, .14, .067)
        else:
            if kind == "dry":
                rows, cols, y, dy, dia, h, dx = 2, 4, .29, .85, .26, .55, .4
                block("red", 0, 2.16, -.99, 1.2, .08, .04)
            elif kind == "age":
                rows, cols, y, dy, dia, h, dx = 3, 5, .35, .62, .22, .40, .36
                block("green", -.12, .16, -1.05, 1.23, .10, .04)
                for i in range(4):
                    block("gold", -.60+.40*i, 2.30, -1.05, .2, .08, .043)
            else:
                rows, cols, y, dy, dia, h, dx = 3, 5, .25, .75, .24, .48, .36
                block("green", -.995, 1.05, -1.02, .092, 1.46, .04)
                block("iron", 0, .135, -1.1, 1.4, .09, .66)
            for i in range(rows):
                floor = y+i*dy
                block("iron", 0, floor-.035, 0, min(2, w-.19), .07, 1.40)
                for j in range(cols):
                    cyl("cell", (j-(cols-1)/2)*dx, floor+h/2, -.52, dia, h)
                if kind == "charge":
                    for j in range(3):
                        block("green" if i < 2 else "blue", (j-1)*.6, floor-.039, -.716, .40, .084, .05)
                if kind == "dry":
                    for j in range(3):
                        block("red", 0, floor+.13+j*.176, .587, 1.68, .049, .036)
        finish()
        place("line_sample")
        for key in list(models):
            if key.startswith("line_sample_"):
                del models[key]

    kinds = ("tab", "scan", "insert", "bead", "sleeve",
             "notch", "wind", "disc", "crimp", "plug",
             "dry", "fill", "age", "charge", "test")
    for j, kind in enumerate(kinds):
        offset = Vector(((j%5-2)*3.36, (1-j//5)*4.33, 0))
        station(kind)
    scene.world = bpy.data.worlds.new("cyf_world")
    scene.world.color = (.58, .62, .69)
    light = bpy.data.lights.new("cyf_sun", "SUN")
    light.energy = 3.1
    light.angle = .28
    sun = bpy.data.objects.new("cyf_sun", light)
    scene.collection.objects.link(sun)
    sun.rotation_euler = Vector((-.48, 1, -1.34)).to_track_quat("-Z", "Y").to_euler()
    cam = bpy.data.cameras.new("cyf_camera")
    scene.camera = ob = bpy.data.objects.new("cyf_camera", cam)
    scene.collection.objects.link(ob)
    ob.location = (0, -20*math.cos(math.pi/6), 11.44)
    ob.rotation_euler = (math.pi/3, 0, 0)
    cam.type, cam.ortho_scale = "ORTHO", 17.2
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 4
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 2200, 1460
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(PREVIEW / "line.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    winder()
    beader()
    stations()
    seal_parts()
    line_models()
    finish()
    export()
    PREVIEW.mkdir(parents=True, exist_ok=True)
    line_preview()
    for stage in SEAL_STAGES:
        preview(stage)
    for stage in ("tab", "apply", "notch", "scan", "pick", "disc", "fold"):
        preview(stage)
    preview("wind")
    preview("wind", True)
    preview("bead")

