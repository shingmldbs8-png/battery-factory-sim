"""코팅과 건조 설비. 위치와 크기는 모두 화면용 값이다. 앞은 -z, 롤 축은 z."""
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
    # 크롬 표면과 앞쪽 축 끝, 뒤쪽 베어링 집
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
    # 대표 구성. 두 쪽을 조인 금속 다이. 아래 입술의 끝이 원점이다.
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
    # 1 대 0.45 기울기의 직선 레일. 중심선은 입술에서 뒤로 이어진 안내 블록을 지난다.
    box("elrail_black",(0,.79,1.34),(.82,1.24,.18),.024)
    for x in (-.106,.106):
        box("elrail_steel",(x,.79,1.213),(.063,1.19,.079))
        for j in range(5):
            bolt("elrail_iron",x,.28+.25*j,1.17,.013)
    box("elrail_iron",(0,1.34,1.14),(.4,.12,.22))
    # 작은 탱크를 고정하는 선반과 펌프, 간헐 밸브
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
        # 순환 팬의 덮개와 배기관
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
    finish()
    place("sample")
    for k in list(base.models):
        if k.startswith("sample_"):
            del base.models[k]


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
    base.colors.update(green=(.10,1,.32),wet=(.08,.09,.115),dry=(.16,.17,.19),hot=(1,.36,.08))
    scene = bpy.context.scene
    mats = {}
    def place(name,p=(0,0,0),rot=0):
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
            ob = bpy.data.objects.new(key,me)
            scene.collection.objects.link(ob)
            if not me.materials:
                me.materials.append(mats[c])
            ob.location = xyz(p)
            ob.rotation_euler.y = -math.radians(rot)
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
    for name,x,y,yaw,pitch,dist in (("unwind",0,1.33,-10,15,8.55),("die",-1.73,1.47,-24,18,4.65),
                                    ("dry",.12,1.4,-12,13,4.90),("gauge",1.78,1.26,-13,19,4.5),
                                    ("rewind",1.5,1.19,-10,17,5.66)):
        for ob in list(scene.objects):
            if ob.type == "MESH":
                bpy.data.objects.remove(ob,do_unlink=True)
        preview_stage(place,name)
        a,b = math.radians(yaw),math.radians(pitch)
        look = Vector((math.sin(a)*math.cos(b),math.cos(a)*math.cos(b),-math.sin(b)))
        cam.location = Vector((x,0,y))-dist*look
        cam.rotation_euler = look.to_track_quat("-Z","Y").to_euler()
        scene.render.filepath = str(base.PREVIEW/("coating_"+name+".png"))
        bpy.ops.render.render(write_still=True)
        pixels = bpy.data.images.load(scene.render.filepath,check_existing=False)
        print("EMPTY",name,round(100*sum(a<.01 for a in pixels.pixels[3::4])/(960*600),2))
        bpy.data.images.remove(pixels)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name,r in (("elback",.34),("eltension",.09),("eldraw",.15),("elsupport",.08)):
        roller(name,r)
    applicator()
    dryer()
    gauge()
    finish()
    base.OUT = OUT
    base.export()
    assert OUT.stat().st_size <= 4_000_000
    preview()
