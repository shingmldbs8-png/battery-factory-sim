"""파우치 조립 라인. 외함은 바닥 원점, 머리는 작업 끝이 원점이다. 치수는 화면용 값이다."""
import sys
from pathlib import Path
import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_cylinder_frames as base
import build_electrode_frames as electrode
from build_cylinder_frames import line_box as box, line_round as drum, turn


def cabinet(key, left, right, depth=1.12):
    count = 3 if right-left > 2.8 else 2
    electrode.LINE[key] = (left, right, .54, 2.48, depth, count)
    electrode.line_case(key)
    # 뒤판 위에만 공기 구멍과 보호 막대를 둔다.
    mid = (left+right)/2
    box(key+"_white", (mid, 2.414, depth-.234), (right-left, .108, .452), .018)
    for s in (-1, 1):
        x = mid+s*(right-left)*.19
        drum(key+"_iron", (x, 2.489, depth-.24), .178, .044, 1, 16)
        drum(key+"_black", (x, 2.512, depth-.24), .148, .018, 1, 16)
        for i in range(-2, 3):
            box(key+"_steel", (x, 2.528, depth-.24+i*.053), (.294-.032*abs(i), .016, .018))
    for s in (-1, 1):
        box(key+"_iron", (mid+s*((right-left)/2-.06), .585, 0), (.09, .09, depth*1.93))


def suction():
    box("ppick_steel", (0, .068, 0), (.30, .066, .36), .013)
    drum("ppick_black", (0, .119, 0), .073, .04)
    for x in (-.097, .097):
        for z in (-.125, .125):
            turn("line_ppick_black", (x, 0, z), [(0, .046), (.012, .046), (.026, .024), (.041, .024)], 8, 1)
            drum("ppick_steel", (x, .107, z), .021, .018, 1, 6)


def dryer():
    # 대표 구성. 창 안쪽은 비우고 펌프 배관은 몸통 옆으로 연결한다.
    c = (0, .61, -2.02)
    turn("line_pdryer_white", c, [(-.49, .41), (-.49, .51), (-.47, .54), (.47, .54),
                                  (.49, .51), (.49, .41)], 24, caps=False)
    box("pdryer_white", (0, .102, -2.02), (1.08, .204, 1), .04)
    drum("pdryer_black", (0, .61, -1.56), .426, .046, 2, 20)
    turn("line_pdryer_steel", c, [(-.49, .30), (-.49, .474), (-.54, .474), (-.57, .448),
                                  (-.57, .326), (-.548, .30)], 24, caps=False)
    drum("pdryer_glass", (0, .61, -2.57), .31, .016, 2, 24)
    for s in (-1, 1):
        box("pdryer_steel", (s*.47, .62, -2.54), (.127, .28, .14), .015)
        drum("pdryer_black", (s*.47, .62, -2.604), .03, .36, 1, 8)
    box("pdryer_black", (.72, .14, -2.04), (.36, .28, .68))
    drum("pdryer_steel", (.72, .43, -2.04), .179, .60, 2, 14)
    for i in range(5):
        drum("pdryer_black", (.72, .43, -2.33+i*.085), .19, .027, 2, 12)
    drum("pdryer_steel", (.72, .69, -1.94), .047, .26)
    drum("pdryer_steel", (.59, .81, -1.94), .047, .34, 0)


def heat_bands():
    for y in (.90, 1.40):
        turn("line_pheat_iron", (-1.47, y, 0), [(-.58, .18), (-.58, .214), (-.62, .214),
                                               (-.625, .205), (-.625, .155)], 20, caps=False)


def welding():
    # 대표 구성. 혼 끝에서 증폭부와 진동자까지 한 축이다.
    box("phorn_steel", (0, .078, 0), (.257, .156, .135), .015)
    turn("line_phorn_steel", (0, 0, 0), [(.14, .081), (.176, .103), (.20, .103),
                                        (.22, .064), (.29, .064), (.34, .095), (.39, .095)], 16, 1)
    drum("phorn_black", (0, .483, 0), .12, .264, 1, 16)
    for y in (.17, .33, .588):
        drum("phorn_steel", (0, y, 0), .126, .025, 1, 16)
    for s in (-1, 1):
        box("pspark_iron", (s*.17, .007, -.065), (.08, .022, .025))
        box("pspark_iron", (s*.203, .056, -.076), (.025, .052, .024))
        box("pspark_iron", (s*.25, .026, -.062), (.034, .02, .022))


def supply():
    # 대표 구성. 전해액 용기와 펌프, 주액량 눈금.
    turn("line_psupply_iron", (.55, 0, .39), [(.76, .21), (.85, .26), (1.89, .26), (1.96, .18)], 20, 1)
    for y in (.86, 1.82):
        drum("psupply_steel", (.55, y, .39), .272, .043, 1, 20)
    drum("psupply_black", (.55, 2.07, .39), .13, .24)
    for i in range(4):
        drum("psupply_iron", (.55, 2+i*.051, .39), .149, .02)
    drum("psupply_steel", (.55, 2.23, .39), .034, .22)
    drum("psupply_steel", (.55, 2.325, .105), .034, .64, 2)
    drum("psupply_steel", (.175, 2.325, -.18), .034, .75, 0)
    for z in (-.18, .39):
        drum("psupply_black", (.55, 2.325, z), .053, .10, 2, 8)
    for i in range(8):
        box("psupply_steel", (.46, .85+i*.10, -.09), (.058, .016, .02))


def vacuum():
    cabinet("pvac", -1.08, 1.08, 1.04)
    # 대표 구성. 진공 펌프의 방열판과 앞 덮개.
    drum("ppump_black", (-.68, 2.11, .66), .177, .40, 2, 16)
    for i in range(4):
        drum("ppump_iron", (-.68, 2.11, .52+i*.072), .19, .026, 2, 16)
    drum("ppump_iron", (-.68, 2.11, .46), .145, .04, 2, 16)
    drum("ppump_black", (-.68, 2.11, .436), .094, .018, 2, 12)
    for i in range(3):
        box("ppump_iron", (-.68, 2.07+i*.04, .422), (.131, .013, .019))


def contact_rack():
    # 대표 구성. 배선 통로에 달린 접촉 블록과 스프링, 셀 양옆의 누름판.
    for x in (-.6, 0, .6):
        box("ppins_black", (x, 1.33, .48), (.24, 2.25, .39))
        for y in (.25, 1, 1.75):
            box("ppins_iron", (x, y+.21, -.36), (.42, .41, .10))
            box("ppins_black", (x, y+.60, -.09), (.42, .10, .94))
            for s in (-1, 1):
                u = x+s*.11
                box("ppins_iron", (x+s*.21, y+.19, -.46), (.042, .37, .29))
                drum("ppins_steel", (u, y+.49, -.50), .022, .16, 1, 8)
                for i in range(3):
                    drum("ppins_black", (u, y+.486+i*.027, -.50), .039, .014, 1, 6)


def inspection():
    cabinet("ptest", -1.5, 1.5, .88)
    turn("line_plight_steel", (0, 0, 0), [(-.175, .1), (-.175, .187), (-.186, .198),
                                          (-.212, .198), (-.22, .18), (-.22, .1)],
         20, 1, caps=False)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cabinet("pnd", -1.36, 1.18)
    suction()
    dryer()
    cabinet("plami", -1.99, 1.14)
    cabinet("pz", -1.22, 1.92)
    heat_bands()
    cabinet("pweld", -1.01, 1.01, 1.32)
    welding()
    cabinet("ppkg", -1.24, 1.15, 1.18)
    supply()
    vacuum()
    cabinet("pstore", -1.28, 1.64, .96)
    contact_rack()
    inspection()
    base.finish()
    assert all(key.startswith("line_p") for key in base.models)
    base.OUT = base.OUT.with_name("pouch_line.fbx")
    base.export()
    assert base.OUT.stat().st_size <= 4_000_000
