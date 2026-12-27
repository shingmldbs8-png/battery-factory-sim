"""전극 설비. 위치와 크기는 모두 화면용 값이다. 앞은 -z, 롤 축은 z."""
import sys
import math
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_cylinder_frames as base
from build_cylinder_frames import box, bar, bolt, turn, mesh, finish, xyz

OUT = base.OUT.with_name("electrode_frames.fbx")


def roller(name, r):
    # 금속 표면과 앞쪽 축 끝, 뒤쪽 베어링 집
    turn(name+"_steel", (0, 0, 0),
         [(-.815,.037),(-.81,.043),(-.786,.043),(-.786,r*.67),(-.778,r*.7),
          (-.774,r-.01),(-.77,r-.003),(-.764,r),(.755,r),(.76,r-.003),(.764,r-.01),
          (.764,.04),(1.32,.04)], 48 if r > .2 else 28)
    bar(name+"_iron", (0,0,1.14), min(.14,r), .60, n=16)
    bolt(name+"_black",0,0,-.815,.028)
    for i in range(4):
        a = math.pi*i/2
        bolt(name+"_black",.56*r*math.cos(a),.56*r*math.sin(a),-.786,min(.017,r*.10))


def prism(key, points, depth):
    bm = mesh(key)
    rings = [[bm.verts.new(xyz((x,y,z))) for x,y in points] for z in (-depth/2,depth/2)]
    faces = [bm.faces.new(ring) for ring in rings]
    a,b = rings
    for i in range(len(a)):
        faces.append(bm.faces.new((a[i-1],a[i],b[i],b[i-1])))
    edges = {e for f in faces for e in f.edges}
    bmesh.ops.bevel(bm, geom=list(edges), offset=.003, segments=2, affect="EDGES")
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.normal_update()
        for loop in f.loops:
            x,z,y = loop.vert.co
            loop[uv].uv = (x if abs(f.normal.x)<.7 else z, y if abs(f.normal.z)<.7 else z)


def applicator():
    # 대표 구성. 두 쪽을 조인 금속 다이. 아래쪽 날의 끝이 원점이다.
    prism("eldie_steel", [(-.52,.29),(-.24,.052),(-.038,0),(0,0),(0,.02),(-.37,.42)],1.32)
    prism("eldie_iron", [(-.358,.431),(.012,.031),(.032,.048),(-.075,.32),(-.257,.526)],1.32)
    for i in range(6):
        bar("eldie_black",(-.26,.485,-.56+i*.224),.027,.088,1,12)
    for x,y in ((-.397,.29),(-.23,.154),(-.225,.334),(-.105,.224)):
        bolt("eldie_black",x,y,-.662,.027)
    box("eldie_black",(-.49,.51,.026),(.205,.23,1.48),.018)
    box("eldie_steel",(-.47,.50,.86),(.31,.215,.32),.014)
    box("eldie_iron",(-.49,.51,1.11),(.38,.245,.215),.015)
    for y in (.45,.57):
        bolt("eldie_steel",-.49,y,-.715,.025)
    bar("eldie_steel",(-.49,.69,.36),.058,.19,1)
    bar("eldie_black",(-.49,.753,.36),.077,.04,1)
    # 1 대 0.45 기울기의 직선 레일. 중심선은 끝에서 뒤로 이어진 안내 블록을 지난다.
    box("elrail_black",(0,.79,1.34),(.82,1.24,.18),.024)
    for x in (-.106,.106):
        box("elrail_steel",(x,.79,1.213),(.063,1.19,.079))
        for j in range(5):
            bolt("elrail_iron",x,.28+.25*j,1.17,.013)
    box("elrail_iron",(0,1.34,1.14),(.4,.12,.22))
    # 작은 통를 고정하는 선반과 펌프, 간헐 밸브
    box("eldose_iron",(0,-.043,.39),(.51,.086,1.09))
    box("eldose_black",(0,.10,.889),(.44,.50,.108))
    bar("eldose_steel",(0,.014,0),.207,.064,1)
    bar("eldose_steel",(0,.493,0),.212,.051,1)
    bar("eldose_black",(0,.545,0),.067,.058,1)
    for dx in (-.185,.185):
        bar("eldose_steel",(dx,.256,0),.009,.45,1,12)
    for j in range(5):
        box("eldose_iron",(0,.10+.076*j,-.192),(.047 if j%2 else .083,.01,.012))
    bar("eldose_steel",(0,-.16,0),.044,.23,1)
    box("eldose_black",(0,-.27,.24),(.27,.24,.62),.024)
    bar("eldose_iron",(0,-.27,-.065),.137,.135)
    bar("eldose_steel",(0,-.27,-.149),.085,.054)
    for j in range(4):
        a = math.pi*j/2
        bolt("eldose_black",.103*math.cos(a),-.27+.103*math.sin(a),-.132,.014)
    bar("eldose_steel",(.217,-.27,0),.039,.235,0)
    bar("eldose_iron",(.33,-.27,0),.075,.154,0)
    bar("eldose_black",(.33,-.172,0),.062,.145,1)
    bar("eldose_blue",(.33,-.138,0),.063,.018,1)


def dryer():
    # 대표 구성. 세 구역의 단열 벽. 앞문을 열어 작업부가 보이게 한다.
    for s in (-1,1):
        x = s*1.058
        for y,h in ((.777,.45),(-.64,.57)):
            box("eloven_white",(x,y,.016),(.118,h,1.73),.016)
            box("eloven_iron",(x,y,-.866),(.078,h-.042,.041))
            for q in (-1,1):
                bolt("eloven_steel",x,y+q*(h/2-.058),-.889,.015)
    for i in (-1,0,1):
        x = .70*i
        box("eloven_panel",(x,0,.96),(.695,1.95,.245),.016)
        box("eloven_white",(x,.913,0),(.694,.207,1.77),.018)
        box("eloven_white",(x,-.734,0),(.694,.44,1.77),.016)
        box("eloven_iron",(x,-1.094,0),(.61,.31,1.36))
        box("eloven_black",(x,-.71,-.89),(.46,.055,.03))
        for dx in (-.267,.267):
            bolt("eloven_steel",x+dx,-.586,-.886,.016)
            bolt("eloven_iron",x+dx,.91,-.886,.016)
        for j in range(4):
            box("eloven_black",(x,-.78-.038*j,-.887),(.36,.014,.012))
        # 순환 날개의 덮개와 배기관
        bar("eloven_iron",(x,1.063,-.28),.238,.12,1,28)
        bar("eloven_black",(x,1.131,-.28),.204,.019,1,28)
        for j in range(-4,5):
            box("eloven_steel",(x+j*.042,1.146,-.28),(.012,.013,2*math.sqrt(.20**2-(j*.042)**2)),.003)
        bar("eloven_steel",(x,1.18,.417),.117,.356,1)
        bar("eloven_iron",(x,1.066,.417),.144,.044,1)
        # 대표 구성. 위아래의 노즐 몸통과 공기 통로
        for sign,y in ((1,.65),(-1,-.30)):
            box("eloven_iron",(x,y,.035),(.48,.098,1.55),.012)
            box("eloven_steel",(x,y+sign*.115,.02),(.22,.171,1.42))
            for dx in (-.15,.15):
                box("eloven_black",(x+dx,y-sign*.059,0),(.058,.031,1.45))
            for dx in (-.194,.194):
                bolt("eloven_steel",x+dx,y,-.742,.015)
    bar("eloven_iron",(0,1.389,.417),.135,2.04,0)
    for x in (-.91,.91):
        bar("eloven_steel",(x,1.389,.417),.153,.045,0)
    bar("eloven_steel",(.91,1.389,.925),.119,1.05)
    for y in (.797,-.504):
        box("eloven_black",(0,y,-.852),(2.065,.038,.055))


def gauge():
    # 대표 구성. 뒤에서 연결한 두 레일 사이로 띠가 지난다.
    box("elgauge_iron",(0,1.047,1.0),(.214,2.10,.21))
    box("elgauge_steel",(0,.057,1.01),(.36,.11,.49))
    for y in (.62,2.02):
        box("elgauge_iron",(0,y,.085),(.142,.115,1.92))
        box("elgauge_black",(0,y,-.87),(.194,.157,.082))
        for x in (-.045,.045):
            bolt("elgauge_steel",x,y,-.91,.014)
        for x in (-.079,.079):
            box("elgauge_steel",(x,y,.04),(.026,.048,1.77))
    box("elprobe_black",(0,0,0),(.23,.161,.212),.018)
    box("elprobe_iron",(0,-.126,0),(.127,.13,.135))
    bar("elprobe_steel",(0,-.19,0),.057,.08,1)
    box("elprobe_blue",(0,0,-.109),(.086,.022,.012))
    for x in (-.082,.082):
        bolt("elprobe_steel",x,.048,-.107,.012)
    # 조작 화면과 연결 팔
    box("elpanel_iron",(0,0,.28),(.088,.12,.74))
    box("elpanel_white",(0,0,0),(.57,.71,.158),.034)
    box("elpanel_black",(0,.069,-.083),(.499,.482,.042),.017)
    box("elpanel_panel",(0,.069,-.107),(.445,.408,.012))
    for i,h in enumerate((.125,.202,.148,.24,.22)):
        box("elpanel_blue",(-.166+.077*i,-.087+h*.5,-.116),(.046,h,.009))
    for i in range(3):
        bar("elpanel_red" if i==2 else "elpanel_black",(-.16+i*.16,-.242,-.107),.045,.061,n=16)

def dial():
    # 대표 구성. 압력계의 바늘은 무대에서 따로 돌린다.
    turn("mixdial_iron",(0,0,0),[(-.075,.153),(-.075,.169),(-.069,.176),(.064,.176),(.07,.16),(.07,.15)],40,caps=False)
    bar("mixdial_white",(0,0,-.055),.154,.022,n=40)
    bar("mixdial_steel",(0,0,.08),.085,.07)
    for i in range(19):
        a = math.radians(-130+i*260/18)
        bar("mixdial_black",(.126*math.sin(a),.126*math.cos(a),-.068),.009 if i%3==0 else .005,.005,n=8)


def mixer():
    # 대표 구성. 기둥의 레일과 받침 블록, 감속기 덮개와 구동 모터
    box("mixstand_white",(0,1.60,1.56),(1.34,3.2,.46),.045)
    box("mixstand_iron",(0,.085,1.48),(1.56,.17,.64),.027)
    for s in (-1,1):
        x = s*.48
        box("mixstand_black",(x,1.50,1.304),(.184,2.84,.086))
        box("mixstand_steel",(x,1.50,1.231),(.104,2.84,.086))
        for j in range(9):
            bolt("mixstand_iron",x,.29+j*.302,1.186,.019)
        box("mixlift_iron",(x,-.108,.77),(.244,.158,.94),.016)
        box("mixlift_black",(x,.01,1.174),(.29,.46,.14),.017)
        for q in (-1,1):
            bolt("mixlift_steel",x,.01+q*.156,1.10,.034)
    # 통 양쪽에 보이는 보조 안내대와 이동 블록
    for s in (-1,1):
        x = 1.183*s
        box("mixstand_iron",(x,1.159,1.372),(.187,2.315,.875),.02)
        box("mixstand_white",(x,.092,1.33),(.343,.184,1.016),.02)
        box("mixstand_black",(x,1.19,.924),(.126,2.18,.077))
        box("mixstand_steel",(x,1.19,.858),(.078,2.13,.078))
        for i in range(6):
            bolt("mixstand_iron",x,.237+i*.374,.815,.016)
        box("mixlift_black",(x,.018,.797),(.237,.438,.181),.02)
        box("mixlift_steel",(x,.003,.681),(.189,.301,.061))
        for y in (-.094,.094):
            bolt("mixlift_iron",x,y,.647,.022)
        box("mixlift_iron",(x,-.11,.519),(.187,.179,.53),.017)
        box("mixlift_steel",(.981*s,-.11,.328),(.54,.137,.174),.021)
    box("mixstand_iron",(0,2.945,.665),(1.38,.30,2.10),.055)
    box("mixstand_white",(0,3.118,.665),(1.409,.197,2.15),.052)
    bar("mixstand_black",(0,2.831,0),.51,.174,1,48)
    bar("mixstand_steel",(0,2.856,0),.53,.06,1,48)
    bar("mixstand_white",(0,3.098,0),.55,.406,1,48)
    bar("mixstand_iron",(0,3.296,0),.566,.07,1,48)
    bar("mixstand_black",(0,3.364,0),.404,.076,1,40)
    for i in range(-3,4):
        box("mixstand_steel",(0,3.406,i*.082),(.76-.047*abs(i),.024,.027))
    box("mixstand_black",(0,3.352,1.05),(.83,.33,.87),.04)
    for i in range(9):
        box("mixstand_iron",(-.36+i*.09,3.46,1.05),(.027,.17,.81))
    for s in (-1,1):
        for y in (2.895,3.12):
            bolt("mixstand_steel",s*.606,y,-.41,.026)
    box("mixstand_blue",(0,3.14,-.554),(.216,.037,.015))
    # 뚜껑과 창, 투입구. 모델 축은 z로 두고 무대에서 세운다.
    turn("mixlid_steel",(0,0,0),[(-.05,1.1),(-.044,1.124),(.004,1.124),(.012,1.08),(.043,1.04),(.05,.98)],72)
    bar("mixlid_iron",(0,0,.071),.57,.05,n=48)
    for i in range(20):
        a = math.tau*i/20
        bar("mixlid_black",(1.03*math.cos(a),1.03*math.sin(a),.043),.027,.036,n=6)
    for x,r in ((-.68,.105),(.52,.193)):
        y = math.sqrt(.831**2-x*x)
        bar("mixlid_iron",(x,y,.079),r+.029,.11,n=32)
        bar("mixlid_black",(x,y,.14),r,.016,n=32)
        if x>0:
            turn("mixlid_steel",(x,y,0),[(.142,.108),(.27,.226),(.31,.226),(.31,.208),(.27,.208),(.142,.09)],32,caps=False)
    # 앞면을 향한 둥근 창과 조임쇠
    bar("mixstand_iron",(0,2.793,-.801),.153,.433)
    bar("mixstand_steel",(0,2.793,-1.028),.176,.06,n=40)
    bar("mixstand_black",(0,2.793,-1.06),.129,.012,n=40)
    for j in range(6):
        a = math.tau*j/6
        bolt("mixstand_iron",.152*math.cos(a),2.793+.152*math.sin(a),-1.06,.012)
    turn("mixsmallrim_steel",(0,0,0),[(-.02,.465),(-.02,.501),(.02,.501),(.02,.465)],48,2,False)
    turn("mixrim_steel",(0,0,0),[(-.035,1.04),(-.035,1.107),(-.027,1.115),(.027,1.115),(.035,1.107),(.035,1.04)],72,2,False)
    turn("mixrim_iron",(0,0,0),[(-.009,1.11),(-.009,1.118),(.009,1.118),(.009,1.11)],72,2,False)

    # 각 날개는 위아래 가로대 사이를 반 바퀴 비튼 두 줄의 금속 띠다.
    bar("mixblade_steel",(0,-.205,0),.047,.44,1)
    bar("mixblade_iron",(0,-.065,0),.096,.133,1)
    for y in (-.39,-1.30):
        box("mixblade_steel",(0,y,0),(.696,.069,.104),.016)
        bar("mixblade_iron",(0,y,0),.085,.10,1)
    bm = mesh("mixblade_steel")
    for sign in (-1,1):
        last = None
        for j in range(33):
            a = j*math.pi/32
            ring = [bm.verts.new(xyz((sign*(r*math.cos(a)-d*math.sin(a)),-.39-.91*j/32,
                                      sign*(r*math.sin(a)+d*math.cos(a)))))
                    for r,d in ((.299,-.063),(.347,-.063),(.347,.063),(.299,.063))]
            if last:
                for k in range(4):
                    bm.faces.new((ring[k-1],ring[k],last[k],last[k-1]))
            if j in (0,32):
                bm.faces.new(ring)
            last = ring
    bar("mixdisc_steel",(0,-.644,0),.035,1.31,1)
    bar("mixdisc_iron",(0,-1.235,0),.213,.027,1,48)
    bar("mixdisc_steel",(0,-1.236,0),.072,.115,1)
    for i in range(24):
        a = math.tau*i/24
        bm = mesh("mixdisc_iron")
        tooth = []
        for d in (-.006,.006):
            verts = []
            for r,offset,h in ((.196,-.105,0),(.196,.105,0),(.252,.066,1)):
                verts.append(bm.verts.new(xyz((r*math.cos(a+offset),-1.235+d+(-1)**i*.045*h,r*math.sin(a+offset)))))
            bm.faces.new(verts)
            tooth.append(verts)
        for j in range(3):
            bm.faces.new((tooth[0][j-1],tooth[0][j],tooth[1][j],tooth[1][j-1]))
    # 대표 구성. 배출 밸브와 이송 통의 바퀴, 고리, 눈금
    bar("mixvalve_iron",(1.32,-.18,0),.117,.245,0)
    bar("mixvalve_black",(1.32,-.026,0),.073,.164,1)
    box("mixvalve_blue",(1.399,.067,0),(.29,.04,.065))
    for x in (1.196,1.444):
        bar("mixvalve_steel",(x,-.18,0),.13,.038,0)
    box("mixcart_steel",(0,.15,0),(1.05,.07,1.05),.025)
    for s in (-1,1):
        for q in (-1,1):
            bar("mixcart_black",(.395*s,.072,.41*q),.074,.093,n=20)
            bar("mixcart_iron",(.395*s,.072,.41*q),.036,.116,n=12)
        bar("mixcart_steel",(.481*s,.35,0),.014,.36,1,12)
    for i in range(5):
        box("mixcart_iron",(0,.225+i*.06,-.483),(.108 if i%2==0 else .06,.012,.012))


def press_frame():
    # 대표 구성. 앞쪽 기둥은 띠가 물리는 높이만 열어 둔다. 위쪽 하중은 뒤 기둥과 연결한 두 보가 받는다.
    for sign in (-1,1):
        x = sign*.298
        for z in (-1.06,1.06):
            for start,end in ([(.075,.943),(1.356,2.245)] if z<0 else [(.075,2.245)]):
                box("rsgate_iron",(x,(start+end)/2,z),(.17,end-start,.196),.019)
                box("rsgate_steel",(x-sign*.065,(start+end)/2,z-.092),(.047,end-start,.052))
                box("rsgate_black",(x-sign*.084,(start+end)/2,z),(.011,end-start,.105))
                box("rsgate_black",(x+sign*.021,(start+end)/2,z-.099),(.021,end-start-.035,.012))
                for y in (start+.06,end-.06):
                    bolt("rsgate_steel",x,y,z-.107,.025)
        box("rsgate_iron",(x,2.221,0),(.173,.136,2.20),.015)
        box("rsgate_steel",(x,2.29,0),(.105,.022,2.14))
    for z in (-1.06,1.06):
        box("rsgate_black",(0,.064,z),(.94,.128,.34),.023)
        box("rsgate_iron",(0,.228,z),(.394,.25,.212),.014)
        box("rsgate_steel",(0,2.202,z),(.85,.184,.309),.024)
        box("rsgate_black",(0,2.116,z),(.314,.067,.264))
        for sign in (-1,1):
            bolt("rsgate_iron",sign*.305,2.207,z-.155,.034)
        # 유압 통과 양 끝 덮개. 막대는 위 베어링의 실제 높이에 맞춘다.
        bar("rsgate_steel",(0,2.533,z),.162,.412,1,32)
        for y in (2.333,2.723):
            box("rsgate_black",(0,y,z),(.404,.086,.404),.018)
            for s in (-1,1):
                bolt("rsgate_steel",s*.145,y,z-.205,.023)
        for s in (-1,1):
            for q in (-1,1):
                bar("rsgate_iron",(s*.146,2.544,z+q*.146),.017,.47,1,12)
        bar("rsgate_iron",(0,2.776,z),.085,.05,1)
        for y,x in ((2.405,.474),(2.648,.576)):
            bar("rsgate_steel",((x+.14)/2,y,z),.024,x-.14,0,14)
            bar("rsgate_black",(.218,y,z),.042,.082,0,12)
    for y,x in ((2.405,.474),(2.648,.576)):
        bar("rsgate_iron",(x,y,.174),.026,2.514,n=16)
        bar("rsgate_black",(x,y,-1.063),.041,.063,n=12)
    bar("rsgate_steel",(.576,2.648,-1.123),.043,.168)
    # 감속기와 옆 구동 모터
    box("rsgate_iron",(-.395,.644,1.303),(1.178,.415,.232),.05)
    box("rsgate_black",(-.817,.235,1.078),(.417,.47,.51),.022)
    bar("rsgate_black",(-.817,.644,.928),.211,.568,n=32)
    bar("rsgate_steel",(-.817,.644,.632),.217,.06,n=32)
    bar("rsgate_iron",(-.817,.644,.584),.155,.052,n=32)
    for i in range(8):
        a = i*math.tau/8
        bolt("rsgate_black",-.817+.182*math.cos(a),.644+.182*math.sin(a),.601,.016)
    for i in range(6):
        bar("rsgate_iron",(-.817,.644,.715+i*.073),.222,.02,n=20)

    # 칼 축 모터와 고정 덮개. 베어링 집은 기존 축 끝에 맞춘다.
    box("rsknife_black",(0,0,1.219),(.389,.401,.433),.035)
    bar("rsknife_steel",(0,0,.99),.199,.067,n=28)
    bar("rsknife_iron",(0,0,.937),.13,.083,n=28)
    for s in (-1,1):
        for q in (-1,1):
            bolt("rsknife_steel",s*.159,q*.159,1.0,.022)
    for i in range(4):
        box("rsknife_iron",(0,0,1.065+i*.08),(.414,.424,.035))
    for key,r,start in (("rsjournal",.083,.769),("rsaxle",.148,.99)):
        turn(key+"_iron",(0,0,0),[(start,.46*r),(start+.128,.46*r),(start+.128,.74*r),
                                  (1.266,.74*r),(1.266,r),(1.438,r)],24)
        bar(key+"_steel",(0,0,1.29),r*1.12,.056,n=20)
        for j in range(4):
            a = j*math.pi/2
            bolt(key+"_black",r*.922*math.cos(a),r*.922*math.sin(a),1.261,r*.115)


def preview_stage(place,stage):
    # 화면용 값. 단계별로 띠 앞끝과 감긴 양, 다이의 높이를 나누어 본다.
    metal = .0088 if stage in ("die","rewind") else .0165
    foil = "foil" if metal < .01 else "steel"
    wet,dry = (.22,.11) if metal < .01 else (.198,.1012)
    roll = .60 if stage == "rewind" else 0
    if roll:
        wet = dry
    lift = .18 if stage == "unwind" else 0
    lip = (-1.52-.45*lift,1.25+metal+wet+lift,0)
    z = -.29 if stage == "gauge" else .57
    place("station",(0,.4,0))
    place("eloven",(.15,1.25,0))
    place("elpanel",(2.68,2.07,.66))
    place("elgauge",(1.62,0,0))
    place("elprobe",(1.62,2.02,z))
    place("elprobe",(1.62,.62,z),180)
    if stage == "gauge":
        for low,high in ((.85,1.25),(1.25+metal+dry,1.79)):
            box("sample_green",(1.62,(low+high)/2,z),(.013,high-low,.013))
    place("eldose",(-2.87,2.13,.50))
    place("elrail",(-1.723,1.112+metal+wet,0),24.228)
    place("eldie",lip)
    place("elback",(-1.52,.91,0))
    place("eltension",(-2.13,.77,0))
    place("eldraw",(2.02,1.10,0))
    for x in (-.55,.15,.85):
        place("elsupport",(x,1.17,0))
        for y in (1.816,1.034):
            box("sample_hot",(x,y,0),(.244,.022,1.47))
    level = {"unwind":.39,"die":.31,"dry":.19,"gauge":.12,"rewind":.08}[stage]
    bar("sample_wet",(-2.87,2.177+level/2,.50),.179,level,1)
    port = lip[0]-.49
    bar("sample_steel",(-2.46,2.365,.50),.033,1.01,1)
    bar("sample_steel",((-2.46+port)/2,2.87,.36),.033,port+2.52,0)
    bar("sample_steel",(-2.46,2.87,.43),.033,.20)
    bar("sample_steel",(port,(2.87+lip[1]+.77)/2,.36),.033,2.10-lip[1],1)
    left_r = {"unwind":.43,"die":.41,"dry":.38,"gauge":.37,"rewind":.135}[stage]
    right_r = math.sqrt(.135**2+roll*(.46**2-.135**2))
    for x,y,r,c in ((-2.72,.64,left_r,foil),(2.75,.61,right_r,"dry" if roll else "iron")):
        place("hub",(x,y,0))
        place("flange",(x,y,0))
        bar("sample_iron",(x,y,1.18),.127,.48)
        bar("sample_"+c,(x,y,0),r,1.40,n=64)
        if roll and x>0:
            for i in range(7):
                a = r*(.49+i*.07)
                turn("sample_"+foil,(x,y,0),[(-.702,a),(-.702,a+.004),(-.70,a+.004),(-.70,a)],48,caps=False)
    left = (-2.72,.64,left_r,-1)
    tension = (-2.13,.77,.09+metal,1)
    backing = (-1.52,.91,.34,-1)
    draw = (2.02,1.10,.15,-1)
    right = (2.75,.61,right_r,-1)
    def tangent(a,b):
        x,y = b[0]-a[0],b[1]-a[1]
        return math.atan2(y,x)-math.asin((b[2]*b[3]-a[2]*a[3])/math.hypot(x,y))
    def arc(a,start,end,offset):
        x,y,r,s = a
        return [(x+s*(r-s*offset)*math.sin(t), y-s*(r-s*offset)*math.cos(t),t)
                for t in [start+(end-start)*i/20 for i in range(21)]]
    t,u,v = tangent(left,tension),tangent(tension,backing),tangent(draw,right)
    def delivery(offset):
        return arc(draw,0,v,offset)+arc(right,v,v-1.95,offset)[:21 if roll else 1]
    h = metal/2
    path = arc(left,math.pi*.45,t,h)+arc(tension,t,u,h)+arc(backing,u,0,h)
    if roll:
        path = [(-.78,1.25+h,0)]
    path += [(.74,1.25+h,0)] if stage == "unwind" else delivery(h)
    base.ribbon("sample_"+foil,path,metal,1.4)
    floor = 1.25+metal
    if stage not in ("unwind","rewind"):
        length = .44 if stage=="die" else .62
        box("sample_wet",(-1.52+length/2,floor+wet/2,0),(length,wet,1.32),.002)
    if stage in ("dry","gauge","rewind"):
        a,b = (-.78 if roll else -.90),(.612 if stage=="dry" else 1.2)
        prism("sample_dry",[(a,floor),(b,floor),(b,floor+wet+(dry-wet)*(b+.9)/2.1),(a,floor+wet)],1.32)
    if stage in ("gauge","rewind"):
        end = delivery(metal+dry/2) if roll else [(1.74,floor+dry/2,0)]
        base.ribbon("sample_dry",[(1.2,floor+dry/2,0)]+end,dry,1.32)
    preview_parts(place)


def preview_press(place, stage):
    # 미리보기에서만 기존 롤과 칼의 외곽 치수를 나타낸다.
    place("station",(0,.385,0))
    place("rsgate",(-.6,0,0))
    place("mixdial",(-.024,2.648,-1.307))
    box("sample_red",(-.024,2.696,-1.388),(.012,.14,.01))
    place("elpanel",(2.39,2.644,.79))
    for z in (-1.06,1.06):
        bar("sample_steel",(-.6,1.99,z),.0715,.26,1)
        bar("sample_steel",(-.6,.39,z),.095,.115,1)
    for z in (-.6,.6):
        box("sample_black",(1.42,.15,z),(.52,.30,.30))
    for sign,y in ((1,1.385),(-1,.795)):
        p = (-.60,1.15+sign*.50,0)
        bar("sample_steel",p,.45,1.90,n=64)
        bar("sample_iron",p,.13,2.24)
        for z in (-1.06,1.06):
            box("sample_iron",(p[0],p[1],z),(.42,.42,.18),.025)
            bar("sample_steel",(p[0],p[1],z),.145,.27)
        place("rsknife",(.95,y,0))
        bar("sample_iron",(.95,y,.13),.075,1.98)
        for z in (-.55,0,.55):
            bar("sample_steel",(.95,y,z+sign*.016),.31,.024 if sign>0 else .04,n=48)
    for p in ((-1.72,.984,0),(1.62,1.29,0),(1.62,1.01,0)):
        place("rsjournal",p)
        bar("sample_steel",p,.09,1.54)
    for x,y,z in ((-2.72,.60,0),(2.62,1.70,.275),(2.62,.6,-.275)):
        place("rsaxle",(x,y,0))
        bar("sample_iron",(x,y,1.1),.175,.10)
        bar("sample_iron",(x,y,.13),.055,1.98)
        bar("sample_gold",(x,y,z),.16,1.44 if x<0 else .62)
        wrapped = stage in ("slit","rewind")
        if x<0 or wrapped:
            radius = (.17 if stage=="rewind" else .427) if x<0 else (.392 if stage=="rewind" else .235)
            bar("sample_dry",(x,y,z),radius,1.30 if x<0 else .542,n=56)
    if stage!="rewind":
        end = -1.19 if stage=="feed" else -.60
        base.ribbon("sample_dry",[(-2.84,1.026,.09),(-1.72,1.15,0),(end-.30,1.15,0)],.148,1.30)
        if stage!="feed":
            base.ribbon("sample_dry",[(-.90,1.15,0),(-.60,1.15,0),(.95,1.15,0)],.10,1.30)
    if stage=="slit":
        for sign in (-1,1):
            box("sample_dry",(1.285,1.15,sign*.275),(.67,.10,.54))
            bm = mesh("sample_dry")
            old = set(bm.verts)
            base.ribbon("sample_dry",[(1.62,1.15,0),(2.71,1.15+sign*.31,sign*.27)],.10,.54)
            for vertex in set(bm.verts)-old:
                vertex.co.y += sign*.275
    preview_parts(place)


def preview_mixer(place, stage):
    seat = .68 if stage in ("feed","solvent") else .99
    place("station",(0,.385,.38))
    place("mixstand")
    place("mixlift",(0,seat,0))
    place("mixvalve",(0,seat,0))
    place("mixrim",(0,seat+1.605,0),vertical=True)
    place("mixlid",(0,2.68,0),vertical=True)
    cart = 2.58 if seat<.9 else 1.87
    place("mixcart",(cart,0,0))
    place("mixsmallrim",(cart,.516,0),vertical=True)
    place("mixdial",(-1.43,2.48,-.095))
    place("elpanel",(1.71,2.09,1.17))
    for x in (-.53,.53):
        place("mixblade",(x,2.515,0),spin=0 if x<0 else 90)
    place("mixdisc",(0,2.515,.53))
    bar("sample_panel",(0,2.793,-1.07),.124,.012,n=36)
    bar("sample_iron",(0,2.573,0),.735,.116,1,56)
    bar("sample_steel",(0,seat-.053,0),1.11,.106,1,64)
    bar("sample_steel",(cart,.184,0),.50,.04,1,48)
    bar("sample_glass",(0,seat+.81,0),1.075,1.62,1,64)
    bar("sample_glass",(cart,.35,0),.486,.332,1,40)
    for x,y,z,r,h,axis in ((.52,2.695,-.65,.085,.33,1),(-.68,2.79,-.48,.049,.52,1),
                         (-1.305,3.015,-.48,.048,1.25,0),(-1.9,3.015,.655,.048,2.33,2),
                         (-.936,2.81,0,.052,.25,1),(-1.203,2.91,0,.05,.534,0),
                         (-1.43,2.91,.896,.05,1.85,2),(-1.43,2.695,0,.033,.43,1),
                         (.77,seat-.11,0,.067,.22,1),(1.34,seat-.18,0,.059,1.14,0),
                         (1.87,seat-.235,0,.066,.11,1)):
        bar("sample_steel",(x,y,z),r,h,axis)
    box("sample_red",(-1.43,2.528,-.176),(.012,.14,.01))
    if stage in ("feed","solvent"):
        if stage=="solvent":
            bar("sample_water",(0,seat+.284,0),1.048,.568,1,48)
            bar("sample_water",(-.68,1.889,-.48),.034,1.282,1)
        turn("sample_graphite",(0,seat,0),[(0,.831),(.026,.831),(.591,.01)],64,1)
        for j in range(40 if stage=="feed" else 0):
            r = .011+.009*math.sin(j)**2
            bar("sample_iron",(.52+.05*math.sin(j),1.02+.038*j,-.65+.05*math.cos(j)),r,2*r,1,6)
    else:
        h = .47 if stage=="discharge" else .92
        if stage=="degas":
            for i in range(20):
                a = -2.7+2.45*((i*17)%23)/23
                bar("sample_water",(1.05*math.cos(a),seat+.12+.04*i,1.05*math.sin(a)),.022,.04,1,10)
        bar("sample_wet",(0,seat+h/2,0),1.048,h,1,72)
        if stage=="discharge":
            bar("sample_wet",(1.87,.284,0),.473,.16,1,48)
            bar("sample_wet",(1.87,.532,0),.041,.336,1)
    preview_parts(place)


def preview_parts(place):
    finish()
    place("sample")
    for k in list(base.models):
        if k.startswith("sample_"):
            del base.models[k]


# 공장 라인. 외함의 원점은 바닥 가운데, 움직이는 부분은 각 축 중심이다.
# 치수와 모따기, 간격은 게임 시점에서 구별하기 위한 화면용 값이다.
LINE = {"emix": (-1.20,1.20,.40,2.68,1.20,2),
        "ecoat": (-3.56,4.02,.30,2.04,1.02,6),
        "ers": (-2.65,2.82,.34,2.45,1.10,4)}


# 화면용 값. 새 외함과 쉬는 도구를 따로 내보낸다.
HOLLOW = {"mc": (-1.47,1.47,.40,2.90,1.20,2),
          "cc": (-2.24,2.24,.30,2.32,1.02,4),
          "rc": (-2.08,2.08,.34,2.53,1.10,3)}


def line_case(kind):
    left,right,deck,top,d,count = (HOLLOW if kind in HOLLOW else LINE)[kind]
    w,x = right-left,(right+left)/2
    h,y = top-deck,(top+deck)/2
    white,iron,steel,black,panel,glass = [kind+"_"+c for c in ("white","iron","steel","black","panel","glass")]
    b,r = base.line_box,base.line_round
    b(black,(x,deck/2,0),(w-.075,deck-.09,2*d-.075))
    b(iron,(x,deck-.023,0),(w,.046,2*d),.014)
    b(steel,(x,top-.045,d-.124),(w,.09,.25),.014)
    for i in range(count):
        u = left+(i+.5)*w/count
        b(white,(u,deck/2+.018,0),(w/count-.018,deck-.136,2*d-.03),.018)
        b(black,(u,deck-.115,-d+.008),(.22,.035,.025))
        for j in range(3):
            b(iron,(u+w/count*.32,deck-.112-j*.028,-d+.01),(.13,.012,.022))
        b(panel,(u,y,d-.04),(w/count-.012,h,.08))
        for v in (deck+.13,top-.16):
            r(steel,(u-w/count*.41,v,d-.086),.021,.018,2,6)
        for z in (-d+.12,d-.12):
            r(black,(u-w/count*.39,.044,z),.068,.088,1,8)
    for u in (left+.105,right-.105):
        b(white,(u,y,d-.176),(.21,h,.295),.024)
        b(steel,(u,y,d-.335),(.133,h,.064))
        b(black,(u,y,d-.37),(.022,h-.08,.012))
        for v in (deck+.08,top-.11):
            b(iron,(u,v,d-.373),(.16,.094,.029))
            r(steel,(u,v,d-.395),.026,.023,2,6)
    # 조작반 팔을 받치는 짧은 앞 기둥과 투명 옆문
    b(iron,(right-.185,(deck+.69)/2,-d+.34),(.083,.77-deck,.115))
    b(glass,(left+.025,(deck+1.5)/2,0),(.018,1.5-deck,2*d-.26))
    b(steel,(left+.025,1.51,0),(.047,.045,2*d-.26))
    b(steel,(left+.025,(deck+1.5)/2,-d+.13),(.046,1.5-deck,.046))


def line_mixer():
    # 대표 구성. 두 축 구동 머리와 계기, 투입구, 통의 앞쪽 세로 창
    b,r = base.line_box,base.line_round
    for s in (-1,1):
        b("emix_steel",(s*.37,1.52,.91),(.092,2.24,.134))
        b("emix_black",(s*.37,.55,.846),(.20,.28,.19),.02)
        b("emix_iron",(s*.37,.47,.38),(.20,.14,1.04))
    b("emix_white",(0,1.53,1.03),(.97,2.26,.21),.05)
    b("emix_white",(0,2.51,.33),(.84,.35,1.55),.06)
    b("emix_black",(0,2.397,-.455),(.71,.034,.035))
    r("emix_iron",(0,2.76,.27),.31,.16,1,24)
    r("emix_black",(0,2.85,.27),.28,.04,1,24)
    for i in range(7):
        b("emix_steel",(0,2.88,.27+.06*(i-3)),(.38,.03,.024))
    r("emix_black",(0,2.30,0),.34,.13,1,24)
    r("emix_steel",(0,.51,0),.83,.10,1,36)
    for v in (.62,2.055):
        turn("line_emix_iron",(0,v,0),[(-.03,.781),(-.03,.825),(.03,.825),(.03,.781)],36,1,False)
    # 앞쪽 창을 비워 작업 중 겹치는 유리를 한 겹으로 제한한다.
    for key,start,count in (("line_emix_glass",25,4),("line_evessel_steel",29,32)):
        bm = mesh(key)
        prev = None
        for i in range(count+1):
            a = math.tau*(start+i)/36
            vs = [bm.verts.new((.801*math.cos(a),.801*math.sin(a),v)) for v in (.632,2.05)]
            if prev:
                bm.faces.new((prev[0],vs[0],vs[1],prev[1]))
            prev = vs
    r("elid_iron",(0,2.155,0),.84,.15,1,36)
    turn("line_emix_steel",(.6,2.22,0),[(0,.11),(.23,.11),(.42,.24),(.59,.24),(.59,.205),(.44,.205),(.22,.078),(0,.078)],20,1,False)
    r("emix_black",(.60,2.455,0),.145,.075)
    r("emix_steel",(-.61,2.26,0),.057,.69)
    r("emix_iron",(-.61,2.61,.50),.058,1.12,2)
    for z in (.06,.84):
        r("emix_black",(-.61,2.61,z),.086,.07,2)
    r("emix_iron",(0,2.54,-.496),.151,.13,2,20)
    r("emix_white",(0,2.54,-.565),.123,.018,2,20)
    b("emix_black",(0,2.58,-.578),(.014,.09,.013))
    r("emix_steel",(.985,.69,0),.065,.47,0)
    r("emix_iron",(1.03,.69,0),.12,.135,0)
    # 각 날개는 중심 축을 기준으로 반 바퀴 비튼 두 띠로 만든다.
    r("epaddle_iron",(0,-.65,0),.033,1.39)
    for s in (-1,1):
        bm = mesh("line_epaddle_iron")
        prev = None
        for i in range(17):
            t = i/16
            a = t*math.pi
            rad = s*min(.197,.018+1.38*min(t,1-t))
            ring = [bm.verts.new(((rad+u)*math.cos(a)-v*math.sin(a),
                                  (rad+u)*math.sin(a)+v*math.cos(a),-.18-1.15*t))
                    for u,v in ((-.019,-.038),(.019,-.038),(.019,.038),(-.019,.038))]
            if prev is None:
                bm.faces.new(ring)
            else:
                for j in range(4):
                    bm.faces.new((prev[j-1],prev[j],ring[j],ring[j-1]))
            prev = ring
        bm.faces.new(prev)
    r("edisc_steel",(0,-.65,0),.027,1.35)
    r("edisc_steel",(0,-1.31,0),.138,.036,1,20)
    for i in range(10):
        a = math.tau*i/10
        b("edisc_steel",(.142*math.cos(a),-1.31+(-1)**i*.018,.142*math.sin(a)),(.038,.068,.038))


def line_bearings(kind, points):
    for x,y in points:
        base.line_box(kind+"_black",(x,y,.901),(.30,.30,.314),.032)
        base.line_round(kind+"_iron",(x,y,.736),.126,.056,2)
        base.line_round(kind+"_steel",(x,y,.54),.063,.41,2)


def line_coater():
    b,r = base.line_box,base.line_round
    line_bearings("ecoat",[(-3,.673),(-2.41,.903),(-1.75,.733),(3.52,.673)])
    # 대표 구성. 다이 끝은 x=-1.75에 있고 레일은 폭 방향이다.
    for key,pts in (("edie_steel",[(-.48,.20),(-.17,.03),(-.072,.012),(-.072,.09),(-.39,.37)]),
                    ("edie_iron",[(-.38,.39),(.005,.053),(-.024,.23),(-.23,.475)])):
        bm = mesh("line_"+key)
        rings = [[bm.verts.new((x,z,y)) for x,y in pts] for z in (-.57,.57)]
        for ring in rings:
            bm.faces.new(ring)
        for j in range(len(pts)):
            bm.faces.new((rings[0][j-1],rings[0][j],rings[1][j],rings[1][j-1]))
    b("edie_steel",(-.036,.019,0),(.072,.038,1.14))
    for i in range(5):
        r("edie_black",(-.263,.45,-.48+.24*i),.036,.085,1,6)
    b("edie_black",(-.412,.36,0),(.16,.22,1.28),.02)
    b("ecoat_steel",(-2.2,1.555,.10),(.09,.112,1.70))
    b("ecoat_black",(-2.2,1.55,.82),(.30,.27,.26),.03)
    r("ecoat_iron",(-2.67,1.50,.65),.20,.60,1,18)
    for y in (1.22,1.79):
        r("ecoat_steel",(-2.67,y,.65),.22,.05,1,18)
    r("ecoat_black",(-2.67,1.50,.845),.12,.22,2)
    r("ecoat_steel",(-2.67,1.845,.65),.046,.12)
    r("ecoat_steel",(-2.35,1.90,.65),.044,.72,0)
    r("ecoat_steel",(-2.01,1.69,.65),.043,.48)
    r("ecoat_iron",(-2.01,1.49,.53),.07,.28,2)
    # 건조로 안의 띠를 가리지 않도록 위판 앞쪽을 열어 둔다.
    for i in range(3):
        x = -.71+1.22*i
        b("ehood_white",(x,1.93,.185),(1.207,.19,1.36),.025)
        b("ecoat_white",(x,.454,0),(1.205,.31,1.70),.022)
        b("ecoat_black",(x,.55,-.85),(.22,.036,.04))
        b("ecoat_glass",(x,1.268,-.815),(1.145,1.31,.018))
        b("ehood_white",(x,1.997,-.672),(1.205,.078,.355),.02)
        b("ecoat_iron",(x,1.58,.125),(.97,.108,1.47))
        b("ecoat_black",(x,2.025,-.654),(.72,.038,.215),.012)
        for u in (-.30,.30):
            b("ecoat_iron",(x+u,1.94,-.485),(.04,.175,.424))
        for z in (-.31,.53):
            b("ecoat_steel",(x,1.73,z),(.16,.24,.12))
        r("ecoat_steel",(x,.916,0),.107,1.44,2)
        r("ecoat_black",(x,.916,-.736),.046,.05,2,6)
        r("ecoat_iron",(x,2.116,.288),.307,.188,1,20)
        r("ecoat_black",(x,2.217,.288),.25,.026,1,20)
        for j in range(-2,3):
            b("ecoat_steel",(x,2.24,.288+j*.072),(.394,.026,.034))
        r("ecoat_steel",(x,2.14,.60),.081,.36,2)
    r("ecoat_iron",(.51,2.14,.74),.098,3.24,0)
    for i in range(4):
        x = -1.32+1.22*i
        b("ehood_white",(x,1.22,-.81),(.077,1.54,.10),.017)
        b("ecoat_steel",(x,1.22,.737),(.086,1.30,.14))
    # 위아래 센서의 가이드와 뒷기둥
    for y in (.717,1.59):
        b("ecoat_steel",(2.72,y,0),(.125,.10,1.64))
    for z in (-.788,.788):
        b("ecoat_iron",(2.72,.97,z),(.12,1.34,.10),.02)


def line_press():
    b,r = base.line_box,base.line_round
    line_bearings("ers",[(-2.20,1.26),(2.4,.80),(2.4,2.30)])
    # 대표 구성. 앞과 뒤의 실린더가 각각 위쪽 베어링을 누른다.
    for z in (-.855,.855):
        for x in (-1.135,-.065):
            b("ers_iron",(x,1.38,z),(.124,2.12,.144),.02)
            b("ers_steel",(x,1.35,z-.075),(.045,1.95,.014))
        b("ers_black",(-.6,2.42,z),(1.27,.17,.233),.026)
        b("ers_iron",(-.6,.84,z),(1.13,.142,.18),.018)
        b("ers_iron",(-.6,1.21,z),(.96,.22,.165),.034)
        for x in (-.98,-.22):
            r("ers_black",(x,1.21,z-.084),.038,.034,2,6)
        r("ers_steel",(-.6,2.675,z),.158,.35,1,18)
        for y in (2.535,2.842):
            r("ers_black",(-.6,y,z),.18,.057,1,16)
    for x in (-.85,-.35):
        r("ers_iron",(x,2.62,0),.028,1.74,2,8)
        for z in (-.855,.855):
            r("ers_iron",((x-.60)/2,2.62,z),.03,.26,0,8)
    for y in (1.37,1.75):
        b("ers_black",(1.3,y,.925),(.42,.354,.29),.036)
        r("ers_iron",(1.3,y,.785),.16,.135,2,16)
        for j in range(4):
            b("ers_steel",(1.495,y-.105+.07*j,.911),(.042,.026,.242))
    b("ers_iron",(1.86,.375,0),(.40,.07,1.86))
    for z in (-.906,.906):
        b("ers_panel",(1.86,.55,z),(.40,.35,.045))
    for x in (1.68,2.04):
        b("ers_panel",(x,.55,0),(.04,.35,1.808))
    # 칼과 축 끝의 나사를 같은 중심에 두고 함께 돌린다.
    r("eknife_black",(0,0,0),.065,1.66,2,14)
    for z in (-.45,0,.45):
        turn("line_eknife_steel",(0,0,z),[(-.021,.145),(-.009,.19),(.009,.19),(.021,.145)],24)
        for i in range(3):
            a = math.tau*i/3
            r("eknife_black",(.102*math.cos(a),.102*math.sin(a),z-.024),.018,.021,2,6)
    r("eknife_steel",(0,0,-.85),.038,.05,2,6)


def line_electrodes():
    for kind in LINE:
        line_case(kind)
    # 기존 모델은 그대로 두고 외함 뒤에 더한 꼭짓점만 별도 묶음으로 꺼낸다.
    counts = {k: len(bm.verts) for k,bm in base.parts.items() if k.startswith("line_")}
    line_mixer()
    line_coater()
    line_press()
    for old,new in (("emix","mc"),("ecoat","cc"),("ers","rc")):
        line_case(new)
        for color in ("white","iron","steel","black","panel","glass"):
            key = "line_"+old+"_"+color
            bm = base.parts[key]
            if len(bm.verts) == counts[key]:
                continue
            tools = bm.copy()
            bmesh.ops.delete(tools, geom=list(tools.verts)[:counts[key]], context="VERTS")
            base.parts["line_"+new+"_tool_"+color] = tools
    base.line_round("ehub_iron",(0,0,-.029),.087,.062,2,16)
    base.line_round("ehub_black",(0,0,-.075),.037,.035,2,6)
    for i in range(3):
        a = math.tau*i/3
        base.line_round("ehub_black",(.063*math.cos(a),.063*math.sin(a),-.064),.013,.013,2,6)


def preview_line(place,scene,cam):
    # 라인 부품만 조립한다. 기존 조립 모델은 미리보기에서만 만들어 쓴다.
    base.line_models()
    for k in list(base.parts):
        if k.startswith(("line_tower_", "line_console_")):
            finish(k)
        else:
            base.parts.pop(k).free()
    cam.data.type = "ORTHO"
    scene.render.resolution_x,scene.render.resolution_y = 960,570
    for kind,(left,right,deck,top,d,count) in LINE.items():
        for ob in list(scene.objects):
            if ob.type == "MESH":
                bpy.data.objects.remove(ob,do_unlink=True)
        place("line_"+kind)
        place("line_tower",(left+.105,top,d-.19))
        place("line_console",(right-.15,.69,-d+.085))
        def roll(x,y,r,depth,c):
            base.line_round("sample_"+c,(x,y,0),r,depth,2,28)
            place("line_ehub",(x,y,-.94 if kind=="ers" and x==-.6 else -depth/2))
        b,r = base.line_box,base.line_round
        if kind=="emix":
            place("line_elid")
            place("line_evessel")
            for x in (-.365,.365):
                place("line_epaddle",(x,2.10,0),spin=22)
            place("line_edisc",(0,2.10,-.385))
            r("sample_wet",(0,1.09,0),.752,1.08,1,36)
            b("sample_green",(0,2.49,-.59),(.088,.026,.012))
        if kind=="ecoat":
            place("line_edie",(-1.75,1.035,0))
            place("line_ehood")
            for args in ((-3,.673,.35,1.2,"foil"),(-2.41,.903,.12,1.26,"steel"),
                         (-1.75,.733,.29,1.28,"steel"),(3.52,.673,.35,1.2,"dry")):
                roll(*args)
            b("sample_foil",(-2.375,1.029,0),(1.25,.012,1.2))
            b("sample_dry",(.885,1.07,0),(5.27,.088,1.10))
            b("sample_foil",(.885,1.029,-.575),(5.27,.012,.05))
            for i in range(3):
                x = -.71+i*1.22
                b("sample_hot",(x,1.493,-.53),(.92,.081,.16))
                b("sample_hot",(x,2.038,-.654),(.66,.036,.16))
            for y in (.81,1.48):
                b("sample_black",(2.72,y,-.36),(.245,.20,.24))
        if kind=="ers":
            for args in ((-2.2,1.26,.3,1.46,"dry"),(-.6,1.21,.35,1.54,"steel"),
                         (-.6,1.96,.35,1.54,"steel"),(2.4,.8,.35,.96,"dry"),(2.4,2.3,.30,.96,"dry")):
                roll(*args)
            for z in (-.855,.855):
                b("sample_iron",(-.6,1.96,z),(.96,.34,.165))
                r("sample_steel",(-.60,2.27,z),.077,.30)
            b("sample_dry",(-.45,1.59,0),(3.5,.06,1.4))
            b("sample_foil",(-.45,1.566,-.715),(3.5,.012,.03))
            for y in (1.37,1.75):
                place("line_eknife",(1.3,y,.044 if y<1.5 else 0))
            for z,dy in ((-.225,.42),(.225,-.46)):
                base.ribbon("line_sample_dry",[(1.3,1.57,0),(2.4,1.57+dy,0)],.03,.42)
                for v in list(mesh("line_sample_dry").verts)[-8:]:
                    v.co.y += z
            for z in (-.66,.66):
                base.ribbon("line_sample_foil",[(1.3,1.566,0),(1.91,.65,0)],.012,.18)
                for v in list(mesh("line_sample_foil").verts)[-8:]:
                    v.co.y += z
        for k in list(base.parts):
            finish(k)
        place("line_sample")
        base.models = {k:m for k,m in base.models.items() if not k.startswith("line_sample_")}
        center = Vector(((left+right)/2,0,1.43))
        cam.location = center+Vector((0,-8.66025,5))
        cam.rotation_euler = (center-cam.location).to_track_quat("-Z","Y").to_euler()
        cam.data.ortho_scale = max(6.7,right-left+.4)
        scene.render.filepath = str(base.PREVIEW/("line_"+kind+".png"))
        bpy.ops.render.render(write_still=True)
        if kind!="ers":
            for ob in list(scene.objects):
                if ob.name.startswith(("line_evessel","line_elid","line_ehood")):
                    ob.hide_render = True
            scene.render.filepath = str(base.PREVIEW/("line_"+kind+"_work.png"))
            bpy.ops.render.render(write_still=True)


def preview():
    base.clear_scene()
    base.stations()
    base.winder()
    for k in list(base.parts):
        if k.startswith(("station_","hub_","flange_")):
            finish(k)
        else:
            base.parts.pop(k).free()
    base.clear_scene()
    base.colors.update(glass=(.72,.86,.98),water=(.46,.72,.94),green=(.10,1,.32),wet=(.08,.09,.115),dry=(.16,.17,.19),hot=(1,.36,.08))
    scene = bpy.context.scene
    mats = {}
    def place(name,p=(0,0,0),rot=0,vertical=False,spin=0):
        for key,me in base.models.items():
            if not key.startswith(name+"_"):
                continue
            c = key.split("_")[-1]
            if c not in mats:
                m = mats[c] = bpy.data.materials.new(c)
                node = m.node_tree.nodes.get("Principled BSDF")
                node.inputs["Base Color"].default_value = tuple(v**2.2 for v in base.colors[c])+(1,)
                node.inputs["Metallic"].default_value = .66 if c in ("steel","iron","panel","foil") else 0
                node.inputs["Roughness"].default_value = .18 if c in ("wet","steel","foil") else .43
                if c in ("glass","water"):
                    nodes,links = m.node_tree.nodes,m.node_tree.links
                    trans = nodes.new("ShaderNodeBsdfTransparent")
                    mix = nodes.new("ShaderNodeMixShader")
                    mix.inputs[0].default_value = .03 if c=="glass" else .22
                    links.new(trans.outputs[0],mix.inputs[1])
                    links.new(node.outputs[0],mix.inputs[2])
                    links.new(mix.outputs[0],nodes.get("Material Output").inputs[0])
            ob = bpy.data.objects.new(key,me)
            scene.collection.objects.link(ob)
            if not me.materials:
                me.materials.append(mats[c])
            ob.location = xyz(p)
            ob.rotation_euler.y = -math.radians(rot)
            if vertical:
                ob.rotation_euler.x = math.pi/2
            ob.rotation_euler.z = math.radians(spin)
    scene.world = bpy.data.worlds.new("room")
    scene.world.color = (.58,.62,.69)
    for p,power,width in (((-3,5,-4),380,4),((4,4,-2),240,3),((0,4,.35),160,2)):
        lamp = bpy.data.lights.new("studio","AREA")
        lamp.energy,lamp.size = power,width
        ob = bpy.data.objects.new("studio",lamp)
        scene.collection.objects.link(ob)
        ob.location = xyz(p)
        ob.rotation_euler = (Vector((0,0,1))-ob.location).to_track_quat("-Z","Y").to_euler()
    data = bpy.data.cameras.new("coater")
    scene.camera = cam = bpy.data.objects.new("coater",data)
    scene.collection.objects.link(cam)
    data.angle = 2*math.atan(1.6*math.tan(math.pi/12))
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 4
    scene.cycles.use_denoising = True
    scene.render.resolution_x,scene.render.resolution_y = 960,600
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    base.PREVIEW.mkdir(parents=True,exist_ok=True)
    if "--line" in sys.argv:
        preview_line(place,scene,cam)
        return
    for name,x,y,yaw,pitch,dist in (("unwind",0,1.33,-10,15,8.55),("die",-1.73,1.47,-24,18,4.65),
                                    ("dry",.12,1.4,-12,13,4.90),("gauge",1.78,1.26,-13,19,4.5),
                                    ("rewind",1.5,1.19,-10,17,5.66),
                                    ("feed",.04,1.91,-16,12,7.45),("stir",0,1.96,-14,11,7.1),
                                    ("solvent",0,1.96,-14,11,7.1),("degas",-.12,2.01,-9,12,7.0),
                                    ("discharge",.53,1.69,-12,12,7.8),
                                    ("rs_feed",-.09,1.28,-14,17,8.55),("rs_press",-.015,1.32,-10,8,8.42),
                                    ("rs_slit",.19,1.13,-18,29,8.52),("rs_rewind",.01,1.23,11,21,8.62)):
        group = "mixing" if name in ("feed","solvent","stir","degas","discharge") else "coating"
        if name.startswith("rs_"):
            group,name = name.split("_")
        if "--batch2" in sys.argv and group=="coating":
            continue
        for ob in list(scene.objects):
            if ob.type == "MESH":
                bpy.data.objects.remove(ob,do_unlink=True)
        {"mixing":preview_mixer,"rs":preview_press,"coating":preview_stage}[group](place,name)
        a,b = math.radians(yaw),math.radians(pitch)
        look = Vector((math.sin(a)*math.cos(b),math.cos(a)*math.cos(b),-math.sin(b)))
        cam.location = Vector((x,0,y))-dist*look
        cam.rotation_euler = look.to_track_quat("-Z","Y").to_euler()
        scene.render.filepath = str(base.PREVIEW/(group+"_"+name+".png"))
        bpy.ops.render.render(write_still=True)
        pixels = bpy.data.images.load(scene.render.filepath,check_existing=False)
        print("EMPTY",group,name,round(100*sum(a<.01 for a in pixels.pixels[3::4])/(960*600),2))
        bpy.data.images.remove(pixels)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name,r in (("elback",.34),("eltension",.09),("eldraw",.15),("elsupport",.08)):
        roller(name,r)
    applicator()
    dryer()
    gauge()
    dial()
    mixer()
    press_frame()
    line_electrodes()
    finish()
    base.OUT = OUT
    base.export()
    assert OUT.stat().st_size <= 4_000_000
    preview()
