"""파우치 조립 확대 장면. 대표 구성의 치수와 위치는 무대의 화면용 값이다."""
import sys
from pathlib import Path
import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_cylinder_frames as base
from build_cylinder_frames import box, bar, turn, bolt


def cabinet():
    # 앞이 열린 외함. 뒤판 이음선과 홈 기둥, 레벨 발, 배선 통로
    for i in range(-3, 4):
        x = i*1.5
        box("pzbase_panel", (x, 1.67, 3.31), (1.492, 5.1, .12), .018)
        box("pzbase_white", (x, -1.29, -.22), (1.487, .66, 6.94), .024)
        box("pzbase_black", (x, -1.14, -3.7), (.41, .053, .04))
        for s in (-1, 1):
            for j in range(5):
                bolt("pzbase_iron", x+.68*s, -.68+j*1.15, 3.25, .023)
        if i % 2:
            for z in (-3.45, 2.9):
                bar("pzbase_iron", (x, -1.68, z), .067, .19, 1, 12)
                bar("pzbase_black", (x, -1.78, z), .134, .064, 1, 16)
    box("pzbase_iron", (0, -.92, -.25), (10.56, .14, 7.08), .024)
    box("pzbase_black", (0, 1.67, 3.4), (10.51, 5.1, .074))
    for side in (-1, 1):
        x = side*5.19
        for z in (-2.65, -.98, .69, 2.36):
            box("pzbase_panel", (x, 1.67, z), (.128, 5.1, 1.664), .016)
            box("pzbase_iron", (x-side*.074, 1.67, z-.78), (.065, 5.07, .073))
        box("pzbase_steel", (x, 1.67, -3.42), (.18, 5.1, .192))
    for x in (-4.67, -2.94, 2.94, 4.67):
        box("pzbase_steel", (x, 1.67, 3.15), (.164, 5.1, .21))
        for s in (-1, 1):
            box("pzbase_black", (x+s*.04, 1.67, 3.044), (.016, 5.07, .012))
        for y in (-.65, 3.93):
            box("pzbase_iron", (x, y, 3.026), (.31, .24, .044))
            for s in (-1, 1):
                bolt("pzbase_steel", x+s*.105, y, 3, .024)
    for y in (-.54, 3.93):
        box("pzbase_iron", (0, y, 3.11), (10.48, .19, .24))
        box("pzbase_steel", (0, y, 2.98), (10.39, .047, .044))
    for x in (-2.57, 2.57):
        box("pzbase_white", (x, 1.67, 3.106), (.39, 5, .31), .028)
        for j in range(8):
            box("pzbase_black", (x, .27+j*.065, 2.948), (.223, .023, .014))


def drive():
    # 막대 안내 블록 기준. 은색 몸통, 양끝 덮개와 두 공압 관
    bar("pzram_steel", (0, .255, 0), .117, .426, 1)
    for y in (0, .508):
        box("pzram_black", (0, y, 0), (.293, .094, .276), .019)
        for s in (-1, 1):
            bolt("pzram_steel", s*.106, y, -.14, .017)
        bar("pzram_iron", (.177, y, 0), .029, .091, 0, 12)
    for j in range(2):
        bar("pzram_black", (.209, .254, j*.052), .014, .52, 1, 10)
    bar("pzram_iron", (0, -.054, 0), .087, .043, 1)
    box("pzram_blue", (.036, .51, -.141), (.069, .015, .012))
    box("pzslide_black", (0, 0, 0), (.373, .326, .216), .024)
    for s in (-1, 1):
        box("pzslide_iron", (0, s*.115, -.087), (.387, .065, .084))
        for j in (-1, 1):
            bolt("pzslide_steel", j*.144, s*.115, -.132, .019)
    box("pzslide_blue", (-.095, 0, -.113), (.087, .02, .014))
    # 축 끝의 베어링, 모터
    box("pzcap_iron", (0, 0, 0), (.236, .236, .113), .024)
    turn("pzcap_steel", (0, 0, 0), [(-.13,.038),(-.128,.043),(-.096,.044),
         (-.094,.082),(-.091,.087),(-.085,.09),(-.05,.09),(-.049,.055),(.112,.055)], 24)
    bolt("pzcap_black", 0, 0, -.13, .026)
    for s in (-1, 1):
        for j in (-1, 1):
            bolt("pzcap_black", s*.087, j*.087, -.059, .013)
    box("pzmotor_black", (0, 0, .185), (.32, .326, .38), .035)
    box("pzmotor_steel", (0, 0, .012), (.349, .35, .054), .022)
    for i in range(5):
        box("pzmotor_iron", (0, 0, .072+i*.057), (.343, .339, .017))
    box("pzmotor_black", (.18, .045, .25), (.112, .17, .139))


def fittings():
    # 풀림 축 앞쪽 조임 고리와 회전 표시
    turn("pzreel_steel", (0,0,0), [(-.042,.057),(-.04,.092),(-.035,.1),(-.023,.104),
         (-.022,.16),(-.016,.17),(-.01,.172),(.009,.172),(.011,.17),(.014,.16)], 32)
    for i in range(4):
        x, y = ((.134,0),(0,.134),(-.134,0),(0,-.134))[i]
        bolt("pzreel_black", x,y,-.022,.016)
    for r in (.214,.273,.334):
        turn("pzreel_iron", (0,0,0), [(-.006,r),(-.006,r+.005),(.005,r+.005),(.005,r)], 40, caps=False)
    box("pzreel_white", (.285,0,-.006), (.082,.014,.008))
    # 가이드 끝의 덮개, 고정판과 볼트
    box("pzfoot_iron", (0,.032,0), (.251,.064,.236), .012)
    bar("pzfoot_black", (0,.113,0), .084, .133, 1, 16)
    bar("pzfoot_steel", (0,.179,0), .091, .034, 1, 16)
    for side in (-1,1):
        bolt("pzfoot_steel", side*.089,.032,-.117,.016)
    # 작은 점검 창과 손잡이가 있는 문틀
    for y in (-.21,.21):
        bar("pzhandle_steel", (0,y,0), .036, .22, 2, 12)
    bar("pzhandle_black", (0,0,.106), .041, .479, 1, 16)
    # 기둥에 고정하는 레일 받침
    box("pzjoint_black", (0,0,0), (.179,.243,.148), .012)
    box("pzjoint_iron", (0,0,-.085), (.208,.154,.041))
    for side in (-1,1):
        bolt("pzjoint_steel", side*.062,0,-.107,.019)


def tools():
    # 진공 패드의 고무 발과 진공 관
    box("pzpad_black", (0, .069, 0), (.26, .067, .303), .015)
    bar("pzpad_steel", (0, .115, 0), .082, .056, 1, 16)
    for s in (-1, 1):
        bolt("pzpad_steel", s*.096, .07, -.153, .017)
        for j in (-1, 1):
            turn("pzpad_iron", (.089*s, 0, .114*j),
                 [(0,.032),(.004,.036),(.012,.035),(.027,.021),(.048,.021)], 12, 1)
    box("pzlaser_black", (0, .292, 0), (.224, .261, .216), .019)
    box("pzlaser_iron", (0, .413, 0), (.29, .066, .24))
    turn("pzlaser_steel", (0, 0, 0), [(0,.027),(.015,.035),(.074,.063),(.081,.069),
         (.1,.069),(.105,.089),(.164,.089)], 24, 1)
    bar("pzlaser_blue", (0, .002, 0), .022, .015, 1, 12)
    for s in (-1, 1):
        bolt("pzlaser_steel", s*.075, .23, -.113, .014)
    box("pzlaser_blue", (0, .33, -.11), (.082, .018, .012))
    # 정위 핀과 바닥의 고정 나사
    box("pzpin_black", (0, .031, 0), (.121, .063, .14))
    bar("pzpin_steel", (0, .157, 0), .029, .26, 1, 14)
    bolt("pzpin_iron", 0, .031, -.073, .017)
    # 초음파 진동자와 증폭부
    turn("pzsonic_steel", (0, 0, 0), [(0,.064),(.025,.069),(.155,.091),
         (.165,.119),(.189,.12),(.203,.1),(.24,.10)], 24, 1)
    bar("pzsonic_black", (0, .379, 0), .127, .302, 1)
    for y in (.25, .495, .53):
        bar("pzsonic_iron", (0,y,0), .137, .029, 1, 20)
    box("pzsonic_blue", (0, .44, -.127), (.05, .018, .013))


def cell_tools():
    # 대표 구성. 고리 조명, 배기구, 밀봉 고리와 눈금 용기. 치수는 화면용 값이다.
    turn("pzlight_black", (0,0,0), [(-.011,.135),(-.011,.202),(-.007,.208),
         (.003,.21),(.066,.21),(.071,.203),(.074,.135)], 36, 1, False)
    turn("pzlight_white", (0,0,0), [(-.024,.144),(-.024,.207),(-.018,.216),
         (.016,.216),(.019,.211),(.019,.144)], 40, 1, False)
    for x in (-.145,.145):
        box("pzlight_iron", (x,.09,0), (.046,.11,.06))
        bolt("pzlight_iron", x,.115,-.03,.014)
    # 고무와 금속을 나눈 관 이음
    turn("pzgland_steel", (0,0,0), [(-.064,.069),(-.062,.086),(-.031,.088),
         (-.026,.124),(-.02,.129),(.022,.129),(.028,.124),(.03,.069)], 24, 1, False)
    turn("pzgland_black", (0,0,0), [(-.07,.044),(-.07,.067),(.051,.068),
         (.055,.064),(.056,.044)], 20, 1, False)
    turn("pzhood_iron", (0,0,0), [(0,.172),(0,.2),(.006,.209),(.033,.21),
         (.043,.193),(.171,.077),(.21,.077),(.21,.052),(.163,.052)], 32, 1, False)
    bar("pzhood_black", (0,.044,0), .163, .016, 1, 24)
    # 바람 구멍과 보호 망
    box("pzfan_black",(0,0,.044),(.582,.582,.128),.036)
    for r in (.105,.166,.226,.257):
        turn("pzfan_steel",(0,0,0),[(-.05,r),(-.05,r+.012),(-.03,r+.012),(-.03,r)],28,caps=False)
    bar("pzfan_iron",(0,0,-.052),.066,.058)
    for i in (-1,1):
        box("pzfan_iron",(0,i*.13,-.033),(.022,.26,.026))
        box("pzfan_iron",(i*.13,0,-.033),(.26,.022,.026))
        for j in (-1,1):
            bolt("pzfan_steel",i*.249,j*.249,-.022,.021)
    turn("pztank_steel",(0,0,0),[(0,.236),(.025,.26),(.067,.286),(.095,.295),
         (1.11,.295),(1.16,.286),(1.21,.242),(1.25,.104),(1.26,.092),(1.37,.092)],32,1)
    for y in (.09,1.105,1.32):
        bar("pztank_iron",(0,y,0),.315 if y<1.2 else .125,.052,1)
    box("pztank_black",(0,.62,-.301),(.183,1.085,.06),.019)
    for j in range(11):
        box("pztank_white",(-.048,.16+j*.092,-.334),(.064 if j%5==0 else .032,.011,.009))
    # 매트 고정쇠와 앞면 볼트
    box("pzlock_iron",(0,-.04,0),(.18,.128,.084),.013)
    box("pzlock_black",(0,.028,.028),(.184,.026,.142))
    for x in (-.056,.056):
        bolt("pzlock_steel",x,-.037,-.044,.019)
    # 접촉 핀의 두 단과 스프링
    for x in (-.072,0,.072):
        turn("pzprobe_steel",(x,0,0),[(-.113,.015),(-.11,.019),(-.04,.02),
             (-.037,.027),(.003,.028),(.012,.024)],12)
        for j in range(4):
            bar("pzprobe_iron",(x,0,-.036-j*.014),.025,.008,2,10)
    box("pzprobe_black",(0,0,.021),(.21,.085,.058),.01)


def build():
    cabinet()
    drive()
    fittings()
    tools()
    cell_tools()
    base.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build()
    base.OUT = base.OUT.with_name("pouch_frames.fbx")
    base.export()
    assert base.OUT.stat().st_size <= 4_000_000
