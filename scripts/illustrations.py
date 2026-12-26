"""Render transparent achievement illustrations from complete game / mod geometry.
The texture rasterizer follows Seraph Technology Tree's current icon workflow.
No screenshots, atlas crops or Status HUD status icons are used.
"""
from pathlib import Path
import html, io, json, math, os, re, sys, zipfile, hashlib
from functools import lru_cache
from collections import defaultdict
from copy import deepcopy
from PIL import Image, ImageChops, ImageEnhance, ImageFilter, ImageDraw
ROOT=Path(__file__).resolve().parents[1]
GAME=Path(os.getenv('VS_GAME','D:/MVL/Release/1.22.8'))/'assets'
PACK=Path(os.getenv('VS_PACK','D:/MVL/Modpack/第一轮测试/Mods'))
OUT=ROOT/'assets/vssamod/textures/gui/achievements'
ICON=ROOT/'icons'
files={}
@lru_cache(None)
def opened(path):return zipfile.ZipFile(path)
for path in sorted(PACK.glob('*.zip')):
    with zipfile.ZipFile(path) as z:
        for filename in z.namelist():
            if '/shapes/' in filename or '/textures/' in filename:
                files[filename.lower()]=(path,filename)

@lru_cache(None)
def data(code):
    domain,ref=code.split(':')
    if domain=='game':
        for source in ('survival','game','creative'):
            path=GAME/source/ref
            if path.is_file():return path.read_bytes()
    key='assets/'+domain+'/'+ref
    if key.lower() in files:
        archive,member=files[key.lower()]
        return opened(archive).read(member)
    return None

def location(s):
    if ':' not in s:s='game:'+(s[1:] if s.startswith('/') else 'block/'+s)
    return s.replace(':',':shapes/')+'.json'

@lru_cache(None)
def model(ref):
    buf=data(location(ref))
    if not buf:raise ValueError(ref+' missing')
    txt=buf.decode('utf-8-sig')
    try:return json.loads(txt)
    except ValueError:
        return json.loads(re.sub(r',\s*([}\]])',r'\1',re.sub(r'//[^\n]*','',txt)))

def nodes(model):
    for el in model.get('elements',model.get('children',[])):
        yield el
        yield from nodes(el)

def resolve(ref,key,value):
    if ':' in value:domain,value=value.split(':',1)
    else:domain=location(ref).split(':')[0]
    for d in [domain,'game']:
        code=d+':textures/'+value+'.png'
        if data(code):return code


# Models with textures normally bound by the block or item definition.
# Explicit material choices are part of the illustration, never hash-derived colors.
def bindings(name,ref):
    if ref in ('vintagecanvas:block/canvas-landscape','vintagecanvas:block/easel-landscape'):
        return {'canvasback':'vintagecanvas:block/canvasback','canvas':'vintagecanvas:block/canvas',
                'painting':'vintagecanvas:block/canvas','wood':'game:block/wood/debarked/oak'}
    if ref.startswith('vintagecanvas:item/brush-'):
        return {'wood':'game:block/wood/debarked/oak','metal':'game:block/metal/ingot/iron',
                'painting':'game:block/hay/bamboo-side','bristles':'game:block/hay/bamboo-side'}
    if ref=='/entity/humanoid/seraph-faceless':return {'seraph':'game:entity/humanoid/seraph-naked-hairless'}
    if ref=='/entity/lore/shiver/surface':return {'skin':'game:entity/lore/shiver/surface1'}
    if ref=='/item/resource/crushed/normal':return {'quartz':('herbalsmokeables:block/ash' if name=='ashes' else 'game:item/resource/crushed/quartz')}
    if ref=='/item/food/flour':return {'flour':'game:item/food/grain/rye-flour'}
    if ref=='plant/flower/1patch-cross-16x16':return {'plant':'game:block/plant/flower/wilddaisy'}
    if ref=='spyglassfork:item/spyglass':return {'glass':'game:block/glass/plain','metal':'game:block/metal/ingot/brass'}
    if ref=='soapandlyecontinued:block/soappile':return {'material':'soapandlyecontinued:item/resource/lyesoap'}
    if ref=='vsinstrumentsredux:item/instrument/accordion':return {'null':'game:block/linen'}
    if ref=='/item/tool/knife/stone':return {'material':'game:block/stone/flint'}
    if ref=='wood/door/2x3gate':return {'wood':'game:block/wood/door/wide/acacia-sample'}
    if ref=='clay/pot-opened-empty':return {'ceramic':'game:block/clay/pot/earthyorange'}
    if ref=='/item/ingot' and name in ['iron','meteor','lantern']:return {'metal':'game:block/metal/ingot/'+('meteoriciron' if name=='meteor' else 'iron')}

    if ref=='cartwrightscaravan:entity/nonliving/basiccart':
        return {**bindings(name,'cartwrightscaravan:block/carcass/carcass-basiccart'),'generic':'game:block/wood/planks/generic','top':'game:block/wood/treetrunk/oak'}
    if ref=='/item/ingot':
        return {'metal':'game:block/metal/ingot/'+dict(bronze='tinbronze',bronzeage='tinbronze',steel='steel',industryage='steel').get(name,'copper')}
    if ref=='metal/anvil/normal' and name=='bronze':return {'0':'block/metal/anvil/tinbronze'}
    if ref=='/item/stone-pile':return {'material':'block/stone/rock/limestone1'}
    if name=='glaze':return {'material':'block/clay/tile/2x2/plain/blue1','sides':'block/clay/tile/2x2/plain/blue1'}
    oak='game:block/wood/planks/oak1'
    if ref.startswith('dynamicseasonaltemperature:'):
        return {k:'block/temporaltempforecaster-'+k for k in ['top','bottom','side','needle']}
    if ref.startswith('flowerbeds:'):
        return {k:'block/plant/flowerbed/normal-top' for k in ['south','north','up','east','west','down']}
    if ref.endswith('/irrigationvessel'):return {'ceramic':'game:block/clay/ceramic',**{k:'game:block/clay/vessel/'+k+'/burned' for k in ['top','sides','inside']}}
    return {
        '/item/resource/flint':{'null':'block/stone/flint'},
        'primitivesurvival:block/fishbasket/fishbasket':{'stringmaterial':'game:block/linen','woodmaterial':'game:block/plant/bamboo/bamboowoven'},
        'stone/quern/complete':{'basematerial':'block/stone/rock/granite1'},
        'butchering:blocks/tables/butcherytablesimple':{'ButcheringTable':'block/butchertable/butcheringtablesimple'},
        'wood/mechanics/windmill-1blade':{'cloth':'block/linen'},
        'immersivewoodworking:block/sawhorse/sawhorse_log':{'wood':'game:block/wood/bark/birch','debarked_wood':'game:block/wood/debarked/birch','wood_corner':oak},
        'loggingmod:splittinglog':{'oak':'game:block/wood/bark/oak','oak2':'game:block/wood/treetrunk/oak'},
        'immersivewoodworking:block/sawmill/sawmill':{'0':'game:block/metal/plate/iron','wood_corner_redwood':'game:block/wood/planks/redwood1'},
        'spinningwheel:block/flyshuttleloom':{'heddleties1':'block/flyshuttleloom/heddleties1'},
        'kevinsfurniture:block/cabinet':{'pine':'game:block/wood/planks/pine1','shale1':'game:block/stone/rock/shale1','surface':oak},
        'scaffolding:block/scaffolding/plain':{'null':oak,'sticks':'game:block/wood/planks/bamboosmooth'},
        'cartwrightscaravan:block/carcass/carcass-basiccart':{'iron':'game:block/metal/plate/iron','oak':'game:block/wood/debarked/oak','oak-h':'game:block/wood/bark/oak-h','oak1':oak},
        'vsscsmod:block/groundmaps':{'all':'game:item/utility/map'},
        'vintagecanvas:block/easel-portrait':{'wood':oak,'canvasback':'block/canvasback','painting':'block/canvas'},
        'kevinsfurniture:block/cabinetdoorsclosed':{'pine':'game:block/wood/planks/pine1','chromium':'game:block/metal/ingot/chromium','stainlesssteel':'game:block/metal/ingot/stainlesssteel'},
        'vintagecanvas:block/palette':{'painting':'wallpaint/ultramarine','wood':oak},
    }.get(ref,{})

def materials(name,ref):
    m=model(ref)
    textures={**m.get('textures',{}),**bindings(name,ref)}
    keys={face['texture'].strip('#') for el in nodes(m) for face in el.get('faces',{}).values() if face.get('enabled',True)}
    paths={}
    for key in sorted(keys):
        path=textures[key].replace('{woodtype}','oak').replace('{rock}','granite').split('.png')[0]
        code=resolve(ref,key,path)
        if not code:raise ValueError((ref,key,path))
        paths[key]=code
    return paths

def add(a,b):return tuple(x+y for x,y in zip(a,b))
def diff(a,b):return tuple(x-y for x,y in zip(a,b))
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def apply(mat,vec):return tuple(dot(row,vec) for row in mat)
def multiply(a,b):return tuple(tuple(dot(row,col) for col in zip(*b)) for row in a)
ident=((1,0,0),(0,1,0),(0,0,1))
origin=(0,0,0)
def transform(el):
    x,y,z=[math.radians(el.get('rotation'+a,0)) for a in 'XYZ']
    sx,sy,sz=map(math.sin,(x,y,z))
    cx,cy,cz=map(math.cos,(x,y,z))
    mat=multiply(((1,0,0),(0,cx,-sx),(0,sx,cx)),((cy,0,sy),(0,1,0),(-sy,0,cy)))
    mat=multiply(mat,((cz,-sz,0),(sz,cz,0),(0,0,1)))
    mat=tuple(tuple(v*el.get('scale'+k,1) for k,v in zip('XYZ',row)) for row in mat)
    pivot=el.get('rotationOrigin',origin)
    return mat,add(pivot,apply(mat,diff(el['from'],pivot)))

# Corner indices use bit 0 for x, bit 1 for y and bit 2 for z.
# Each face lists UV origin, right and down, plus the outward normal.
faces={'south':(6,7,4,(0,0,1)),'north':(3,2,1,(0,0,-1)),
       'east':(7,3,5,(1,0,0)),'west':(2,6,0,(-1,0,0)),
       'up':(2,3,6,(0,1,0)),'down':(4,5,0,(0,-1,0))}
def geometry(els,mat=ident,offset=origin):
    for el in els:
        if el.get('enabled') is False:continue
        rot,shift=transform(el)
        world=multiply(mat,rot)
        pos=add(offset,apply(mat,shift))
        size=diff(el['to'],el['from'])
        vertices=[add(pos,apply(world,tuple(size[j] if idx&(1<<j) else 0 for j in range(3)))) for idx in range(8)]
        for side,face in el.get('faces',{}).items():
            if not face.get('enabled',True):continue
            a,b,c,normal=faces[side]
            yield vertices[a],vertices[b],vertices[c],apply(world,normal),{**face,'_foliage':bool(el.get('climateColorMap') or face.get('climateColorMap'))}
        yield from geometry(el.get('children',[]),world,pos)

@lru_cache(None)
def tile(code):return Image.open(io.BytesIO(data(code))).convert('RGBA')

poses={
 'carried':{'UpperArmL':-50,'LowerArmL':-57,'UpperArmR':-45,'LowerArmR':-63,'UpperFootR':22,'LowerFootL':25},
 'passenger':{'UpperTorso':16,'UpperArmL':-40,'UpperArmR':-46,'UpperFootL':-30,'UpperFootR':-25,'LowerFootL':65,'LowerFootR':60,'Neck':20},
 'crawlanddive':{'LowerTorso':0,'UpperTorso':0,'UpperArmL':-65,'LowerArmL':95,'UpperArmR':30,'LowerArmR':-65,'UpperFootL':-55,'LowerFootL':90,'UpperFootR':25,'LowerFootR':-80,'Neck':-10},
 'downed':{'LowerTorso':-7,'UpperTorso':15,'UpperArmL':-40,'LowerArmL':70,'UpperArmR':20,'LowerArmR':-15,'UpperFootL':-30,'LowerFootL':60,'UpperFootR':10,'LowerFootR':-15,'Neck':20}
}

def draw_model(name,ref,azimuth,elevation,roll):
    if ref=='/item/food/egg':
        # Redraw the egg's contour using its actual texture palette. The raw game
        # display mesh is a rectangular cuboid, which is ambiguous at icon size.
        from collections import Counter
        codes=materials(name,ref)
        tex=tile(next(iter(codes.values())))
        palette=[c for c,count in Counter(tex.getdata()).most_common() if c[3]>128]
        base=palette[0][:3]
        light=tuple(min(255,round(c*1.12)) for c in base)
        shade=tuple(round(c*.78) for c in base)
        egg=Image.new('RGBA',(48,48));d=ImageDraw.Draw(egg)
        d.polygon([(20,2),(28,2),(34,10),(39,24),(38,35),(32,43),(16,43),(10,35),(9,24),(14,10)],fill=base+(255,))
        d.polygon([(20,3),(25,3),(20,12),(16,25),(16,34),(11,30),(12,22),(16,10)],fill=light+(255,))
        d.polygon([(36,18),(39,24),(38,35),(32,43),(16,43),(11,36),(20,38),(30,36),(35,29)],fill=shade+(255,))
        return egg.crop(egg.getbbox()),codes
    model_data=model(ref)
    if ref=='/entity/humanoid/seraph-faceless' and name in poses:
        model_data=deepcopy(model_data)
        for el in nodes(model_data):
            if el.get('name') in poses[name]:el['rotationZ']=poses[name][el['name']]
    codes=materials(name,ref)
    a,e,r=map(math.radians,(azimuth,elevation,roll))
    sa,se,sr=map(math.sin,(a,e,r))
    ca,ce,cr=map(math.cos,(a,e,r))
    view=multiply(((cr,-sr,0),(sr,cr,0),(0,0,1)),
                  ((ca,0,-sa),(sa*se,-ce,ca*se),(sa*ce,se,ca*ce)))
    planes=[]
    for v1,v2,v3,n,face in geometry(model_data['elements']):
        norm=apply(view,n)
        if norm[2]<.00001:continue
        p,q,t=(apply(view,v) for v in [v1,v2,v3])
        planes.append((p,q,t,norm,face))
    def extent(i):
        pts=[v[i] for p,q,t,_,_ in planes for v in (p,q,t,diff(add(q,t),p))]
        return min(pts),max(pts)
    x0,x1=extent(0);y0,y1=extent(1)
    side=96
    scale=(side-2)/max(x1-x0,y1-y0)
    canvas=Image.new('RGBA',(side,side))
    pix=canvas.load()
    depths=[-math.inf]*(side*side)
    for p,q,t,norm,face in planes:
        k=face['texture'].strip('#')
        tex=tile(codes[k])
        if ref=='stone/quern/complete' and k in ['baseside','baseup','grindstoneup']:
            codes['rock']='game:textures/block/stone/rock/granite1.png'
            tex=Image.alpha_composite(tile(codes['rock']).resize(tex.size),tex)
        tw,th=model_data.get('textureSizes',{}).get(k,(model_data.get('textureWidth',16),model_data.get('textureHeight',16)))
        u0,v0,u1,v1=face['uv']
        turn=round(face.get('rotation',0)/90)%4
        # Inverse affine basis per projected face. Depth is interpolated at each pixel.
        ox=(p[0]-x0)*scale+1;oy=(p[1]-y0)*scale+1
        dx,dy,dz=diff(q,p);hx,hy,hz=diff(t,p)
        dx*=scale;dy*=scale;hx*=scale;hy*=scale
        det=dx*hy-dy*hx
        if abs(det)<1e-7:continue
        X=(ox,ox+dx,ox+hx,ox+dx+hx)
        Y=(oy,oy+dy,oy+hy,oy+dy+hy)
        shade=.79+.45*dot(norm,(-.48,-.67,.56))
        shade=max(.56,shade)+face.get('glow',0)/450
        src=tex.load()
        for y in range(max(0,int(min(Y))),min(side,math.ceil(max(Y)))):
            for x in range(max(0,int(min(X))),min(side,math.ceil(max(X)))):
                s=((x+.5-ox)*hy-(y+.5-oy)*hx)/det
                if s<0 or s>1:continue
                f=(dx*(y+.5-oy)-dy*(x+.5-ox))/det
                if f<0 or f>1:continue
                z=p[2]+dz*s+hz*f
                at=y*side+x
                if z<depths[at]-.0001:continue
                if turn==1:s,f=f,1-s
                elif turn==2:s,f=1-s,1-f
                elif turn==3:s,f=1-f,s
                tx=math.floor((u0+(u1-u0)*s)*tex.width/tw)%tex.width
                ty=math.floor((v0+(v1-v0)*f)*tex.height/th)%tex.height
                rgba=src[tx,ty]
                if face.get('_foliage'):
                    rgba=tuple(round(c*t) for c,t in zip(rgba[:3],(.57,.82,.30)))+(rgba[3],)
                if rgba[3]<70:continue
                depths[at]=z
                pix[x,y]=tuple(min(255,int(v*shade+.5)) for v in rgba[:3])+(255,)
    if not canvas.getbbox():raise ValueError('Empty geometry '+ref)
    return canvas.crop(canvas.getbbox()),codes


def outline(sprite):
    mask=sprite.getchannel('A')
    fat=Image.new('L',sprite.size)
    for x,y in [(1,0),(-1,0),(0,1),(0,-1)]:
        offset=Image.new('L',sprite.size)
        offset.paste(mask,(x,y))
        fat=ImageChops.lighter(fat,offset)
    rim=Image.new('RGBA',sprite.size,'#151414')
    rim.putalpha(ImageChops.subtract(fat,mask))
    rim.alpha_composite(sprite)
    return rim

angles={
 '/item/stone':(58,44,20),'/item/tool/axe/iron':(15,72,-32),'/item/tool/axe/copper':(15,70,-40),
 '/item/tool/hammer':(175,84,-41),'/item/tool/hoe-copper':(0,65,-42),'/item/tool/chisel':(0,75,-56),
 '/item/tool/saw':(25,74,-50),'/item/tool/knife/stone':(175,83,-45),'/item/resource/flint':(62,67,-26),
 '/item/gear-temporal':(15,63,5),'/item/gear-rusty':(20,72,0),'/item/ingot':(33,30,0),
 '/item/resource/rope':(36,66,0),'/item/utility/map':(-26,58,0),'/item/resource/hide/large1':(0,85,2),
 '/item/food/meat/fish':(0,74,-20),'/item/gear-rusty-pile':(25,44,0),
 'wood/bed/wood-inventory':(45,33,0),'wood/toolrack':(18,11,0),'wood/torch/basic-lit-ground':(25,13,33),
 'primitivesurvival:block/fishbasket/fishbasket':(24,21,0),'wood/table':(23,25,0),
 'clay/oven':(-23,17,0),'clay/pot-opened-empty':(20,36,0),'stone/quern/complete':(30,33,0),
 'clay/mold/axe':(17,58,0),'/item/claytile':(5,57,-16),'stone/forge/forge':(24,34,0),
 'stonebakeoven:ovencontroller':(-68,16,0),'chinesecompass:block/mariner-oak-open':(22,67,0),
 'chinesecompass:block/mariner-oak-needle':(22,67,0),'hideracks:block/rack-large-ns':(74,11,0),
 'toolsmith:block/workbench':(-27,18,0),'toolsmith:block/grindstone':(45,27,0),
 'wood/trough/large/inventory':(31,37,0),'wood/henbox/henbox-3eggs':(30,32,0),
 'wood/mechanics/windmill-1blade':(-78,8,35),'wood/mechanics/waterwheel3m':(-55,11,0),
 'wood/mechanics/axle':(59,22,-20),'wood/mechanics/largegear3':(25,65,8),
 'wood/mechanics/helvehammer':(-54,18,0),'wood/mechanics/pulverizer-fullsetup':(28,21,0),
 'stone/cementationfurnace/stonecoffin':(39,41,0),'immersivewoodworking:block/sawmill/sawmill':(-60,11,0),
 'immersivewoodworking:block/debarker/debarker':(-64,16,0),'immersivewoodworking:block/chopper/chopper':(26,15,0),
 'metal/chute/archimedesscrew-straight-shaft':(34,12,36),'spinningwheel:block/flyshuttleloom':(25,26,0),
 'vsslssmod:block/latrine':(30,40,0),'vsslssmod:block/copperbathtub-inventory':(45,45,0),
 'vsslssmod:block/filterpot-inventory':(30,37,0),'vsslssmod:block/handpump':(-31,17,0),
 'herbalinfusions:block/dryingframe':(18,16,0),'herbalmedicinals:block/apothecarybench':(18,22,0),
 'kevinsfurniture:block/cabinet':(18,16,0),'kevinsfurniture:block/cabinetdoorsclosed':(18,16,0),
 'portcullis:block/metal/3x3gate':(20,11,0),'cartwrightscaravan:entity/nonliving/basiccart':(30,23,0),
 'cartwrightscaravan:block/wheel/spoked':(77,16,0),'shipwright:item/figurehead/bear':(28,18,0),
 'vsscsmod:block/groundmaps':(-20,50,0),'dynamicseasonaltemperature:block/temporaltempforecaster':(18,47,0),
 'vinconomy:block/register':(35,20,0),'vintagecanvas:block/easel-portrait':(25,8,0),
 'vsinstrumentsredux:block/standingpiano':(24,22,0),'vsinstrumentsredux:block/musiclectern':(25,24,0),
 'machine/statictranslocator/normal':(24,27,0),'machine/riftward':(26,48,0),
 'cottageindustry:block/grainsilo/brick-base':(21,13,0),'cottageindustry:block/grainsilo/brick-section':(21,13,0),
 'cottageindustry:block/grainsilo/brick-cap':(21,13,0),
}

def rows():
    chapter=branch=''
    for line in (ROOT/'src/achievements.txt').read_text('utf8').splitlines():
        if line.startswith('#'):chapter=line[1:].strip()
        elif line.startswith('>'):branch=line[1:].strip()
        elif '|' in line:yield chapter,branch,line.split('|')

entries=list(rows())
cards={f[0]:f for _,_,f in entries}
recipes={}
for line in (ICON/'compositions.txt').read_text('utf-8-sig').splitlines():
    if line.strip() and not line.startswith('#'):
        key,*refs=line.split();recipes[key]=refs
assert recipes.keys()==cards.keys(),(recipes.keys()-cards.keys(),cards.keys()-recipes.keys())

if __name__=='__main__' and '--audit' in sys.argv:
    errors=0
    for ref in dict.fromkeys(r for seq in recipes.values() for r in seq):
        try: materials(next(k for k,v in recipes.items() if ref in v),ref)
        except Exception as e:print(ref,str(e));errors+=1
    print('material errors',errors)
    if errors:raise SystemExit(1)

angles.update({
 'gunsofhistory:item/powderhorn-horn':(25,40,-15),
 'gunsofhistory:item/handcannon':(20,35,-25),
 'gunsofhistory:item/handcannontube':(20,60,-30),
 'gunsofhistory:item/firelance-binding':(20,55,-25),
 'herbalmedicinals:block/apothecarybench':(18,22,0),
 'herbalmedicinals:item/poppytea':(25,55,-15),
 'herbalmedicinals:item/opiumpill':(25,55,-15),
 'herbalsmokeables:block/censer':(25,20,0),
 'herbalsmokeables:item/incensestick':(15,55,-30),
 'vintagecanvas:block/canvas-landscape':(25,20,0),
 'vintagecanvas:block/easel-landscape':(25,18,0),
 'vintagecanvas:block/paintjar':(20,30,0),
 'vintagecanvas:block/easel-portrait':(25,14,0),
 'vinconomy:block/register':(35,20,0),
 'vinconomy:block/shelf':(18,16,0),
 'vinconomy:block/jobboard':(18,18,0),
 'vinconomy:block/trademat':(20,20,0),
 'vinconomy:item/gachaball':(25,45,-10),
 'yangtransport:minecarts/minecart_engine_primitive':(52,18,0),
 'yangtransport:locomotives/sg_wagon_passenger':(51,16,0),
 'yangtransport:locomotives/sg_locomotive_standard':(51,12,0),
 'yangtransport:rails_standard/straight-metal':(30,42,0),
 'yangtransport:rails_standard/turn_wide-wood':(220,38,0),
 'yttextendedrails:widerails/xcrossing-metal':(20,54,0),
 'yangtransport:locomotives/sg_locomotive_primitive':(66,16,0),
 'yangtransport:locomotives/sg_wagon_boxcar':(53,22,0),
 'yangtransport:minecarts/minecart_flatbed':(47,25,0),
 'yangtransport:engines/engineblock-simple':(36,20,0),
 'yangtransport:tools/linkagepole':(30,42,-43),
 'yangtransport:tools/nerdtool':(275,28,30),
 'yangtransport:rails_standard/station-metal':(30,48,0),
 'yangtransport:rails_standard/signal-metal':(140,12,0),
 'wood/door/2x3gate':(26,12,0),'clay/jug':(36,25,0),
 '/item/stick':(10,70,-40), '/item/firewood':(35,37,-10),
 '/item/tool/axe/stone':(175,84,-41), '/item/tool/firestarter':(35,68,0),
 '/item/tool/pickaxe':(175,84,-41), '/item/tool/pickaxe-iron':(175,84,-41),
 '/item/tool/prospectingpick':(175,84,-41), '/item/tool/scythe':(0,77,-35),
 '/item/tool/spear/stone':(15,76,-40), '/item/tool/spear/metal-iron':(15,76,-40),
 '/item/tool/blade/falx/iron':(15,78,-40), '/item/tool/arrow':(0,78,-35),
 '/item/tool/arrow-bowtorn':(0,78,-35), '/item/tool/bow/crude':(15,74,-40),
 '/item/tool/oar-normal':(0,74,-35), '/item/tool/oar-crude':(0,74,-35),
 '/item/tool/oar-crude-rafted':(0,74,-35), '/item/tool/cleaver':(0,78,-40),
 '/item/resource/metalnailsandstrips':(10,64,-20),
 '/item/tool/inkandquill':(25,55,0), '/item/tool/key':(25,74,-35),
 'spyglassfork:item/spyglass':(-30,70,-30),
 'wood/firepit/lit-normal':(28,38,0),'wood/chest/normal':(28,25,0),
 'clay/bowl-empty-ground':(25,40,0),'clay/crucible':(25,40,0),
 'clay/crock/base':(25,35,0),'clay/bowl-ground-candle':(25,40,0),
 '/item/resource/cloth':(25,67,-8),'/item/food/meat/red':(15,70,-30),
 '/item/food/flour':(25,60,-10), '/item/resource/crushed/normal':(25,52,-10),
 '/item/plank':(30,67,-35),'/item/lore/book':(25,48,-12),'/item/lore/scroll':(20,53,-25),
 '/item/food/egg':(25,35,0),'/item/food/fruit/redapple':(25,25,0),
 '/item/food/fruit/pear':(25,25,0),'/item/food/dairy/cheese/cheddar-4slice':(25,40,0),
 '/item/food/dairy/cheese/blue-1slice':(25,40,0),
 '/item/food/vegetable/carrot':(10,69,-30),'/item/food/vegetable/turnip':(25,34,0),
 '/entity/animal/mammal/wolf/eurasian-adult':(-26,18,0),'/entity/animal/mammal/bear/brown-adult':(-26,18,0),
 '/entity/animal/mammal/hare/european-male':(66,13,0),'/entity/animal/mammal/hare/european-female':(66,13,0),
 '/entity/animal/bird/chicken/chicken-hen':(63,12,0),'/entity/animal/bird/chicken/chicken-baby':(-26,18,0),
 '/entity/lore/drifter/surface':(25,10,0),'/entity/lore/bowtorn/surface':(20,10,0),
 '/entity/lore/shiver/surface':(25,10,0),
 '/item/clutter/fishing/oldboot':(25,22,0),
 'vsinstrumentsredux:item/instrument/erhu':(20,20,-25),
 'vsinstrumentsredux:item/instrument/accordion':(25,20,0),
})
# Centers and longest sides are chosen for the scene, with a margin for the outline.
layouts={
 'carried':[(19,25,39),(30,24,32)],
 'railstation':[(21,30,36),(31,17,26)],
 'railwagon':[(24,32,41),(24,21,39)],
 'yangtransport':[(17,28,28),(30,20,28)],
 'railtools':[(20,23,35),(30,26,29)],
 'conductor':[(21,18,36),(32,34,25)],
 'evilinteractionrangehack':[(31,18,27),(19,29,30)],
 'stick':[(20,24,34),(29,24,32)],'firestarter':[(23,23,40),(34,35,19)],
 'straw':[(20,25,37),(34,31,22)],'duncansgrass':[(22,27,39),(29,18,31)],
 'hearth':[(24,26,42),(33,34,20)],'stickroast':[(24,25,41),(24,23,22)],
 'bronze':[(29,31,30),(21,24,35)],
 'seasonalflowers':[(18,27,29),(29,24,31)],'flowers':[(23,25,41),(34,34,19)],
 'forest':[(18,24,34),(31,28,30)],'honey':[(18,20,32),(30,31,31)],
 'tandemwaterwheelfix':[(18,25,29),(30,24,29)],
 'chinesecompass':[(24,24,41),(24,24,26)],
 'classesremoved':[(16,24,27),(25,23,28),(33,25,25)],
 'kevinsfurniture':[(24,24,40),(24,24,40)],
 'creaturefootsteps':[(23,24,41),(36,36,15)],
 'valley':[(12,15,20),(36,15,20),(24,34,22)],
 'summit':[(21,31,29),(21,20,22),(32,12,18)],
 'algernonsterrainsampler':[(21,31,29),(22,17,26),(34,28,22)],
 'simplevoicechat':[(16,25,38),(32,25,38)],
 'carryon':[(22,24,40),(29,25,23)],
 'carryonlib':[(27,24,39),(15,24,23),(16,30,17)],
 'crawlanddive':[(24,26,41)],
 'downed':[(22,28,38),(35,17,20)],
 'dead':[(20,25,38),(34,35,22)],
 'seraphguide':[(20,24,39),(33,33,25)],
 'cbr':[(22,28,35),(31,18,31)],'chiseltools':[(30,17,31),(20,30,33)],
 'vsinstrumentsredux':[(20,23,41),(35,34,22)],
}
resample=getattr(Image,'Resampling',Image)

@lru_cache(None)
def camera(key,ref):
    if ref=='/entity/humanoid/seraph-faceless':
        if key=='carried':return (71,10,0)
        if key=='evilinteractionrangehack':return (90,12,0)
        if key=='passenger':return (55,10,54)
        return (25,12,90) if key=='crawlanddive' else (25,12,76) if key=='downed' else (25,12,0)
    return angles.get(ref,(152,24,0))

@lru_cache(None)
def rendered(key,ref):
    return draw_model(key,ref,*camera(key,ref))

def svg_paths(obj):
    runs=defaultdict(list)
    for y in range(48):
        x=0
        while x<48:
            c=obj.getpixel((x,y));start=x;x+=1
            while x<48 and obj.getpixel((x,y))==c:x+=1
            if c[3]:runs[c].append(f'M{start} {y}h{x-start}v1H{start}Z')
    return '\n'.join('<path fill="#%02x%02x%02x" d="%s"/>'%(*c[:3],''.join(r)) for c,r in runs.items())

def compose(key):
    canvas=Image.new('RGBA',(48,48))
    sources=[]
    seq=recipes[key]
    svg=['<svg xmlns="http://www.w3.org/2000/svg" width="48" height="48" viewBox="0 0 48 48" shape-rendering="crispEdges">',
         '<title>'+html.escape(cards[key][3])+'</title>']
    for i,ref in enumerate(seq):
        default=(24,24,42) if len(seq)==1 else ((21,22,38) if i==0 else (34,34,22))
        cx,cy,span=layouts.get(key,[default]*len(seq))[i]
        # Render the two players separately so the passenger rests across the arms.
        subject='passenger' if key=='carried' and i==1 else key
        obj,codes=rendered(subject,ref)
        size=tuple(max(1,round(v*span/max(obj.size))) for v in obj.size)
        sprite=obj.resize(size,resample.LANCZOS)
        sprite=ImageEnhance.Brightness(sprite).enhance(1.20)
        sprite=ImageEnhance.Color(sprite).enhance(1.13)
        sprite=sprite.filter(ImageFilter.UnsharpMask(1,100,3))
        sprite.putalpha(sprite.getchannel('A').point(lambda v:255 if v>86 else 0))
        layer=Image.new('RGBA',(48,48))
        layer.paste(sprite,(cx-size[0]//2,cy-size[1]//2))
        layer=outline(layer)
        assert layer.getbbox() and layer.getbbox()[0]>0 and layer.getbbox()[1]>0 and layer.getbbox()[2]<48 and layer.getbbox()[3]<48,(key,ref,'clipping')
        canvas.alpha_composite(layer)
        svg.append(f'<g id="object-{i}">'+svg_paths(layer)+'</g>')
        sources.append({'Shape':location(ref),'Textures':codes,'View':camera(subject,ref),'Layout':[cx,cy,span], 'Pose':poses.get(subject) if ref=='/entity/humanoid/seraph-faceless' else None, 'RedrawnContour':'egg' if ref=='/item/food/egg' else None, 'FoliageTint':[145,209,77] if any(el.get('climateColorMap') for el in nodes(model(ref))) else None})
    svg.append('</svg>')
    return canvas,'\n'.join(svg)+'\n',sources

def main():
    check='--check' in sys.argv
    errors=[];seen={};sources={};outputs=[]
    for chapter,branch,f in entries:
        key=f[0]
        try:
            img,svg,materials=compose(key)
            digest=hashlib.sha256(img.tobytes()).hexdigest()
            if digest in seen:raise ValueError('duplicate '+seen[digest])
            seen[digest]=key
            sources[key]={'Title':f[3],'Condition':f[4],'Materials':materials}
            outputs.append((key,img,svg))
        except Exception as e:errors.append((key,str(e)))
    if errors:
        for k,e in errors:print(k,e)
        raise SystemExit(str(len(errors))+' illustration errors')
    for key,img,svg in outputs:
        png=OUT/(key+'.png');vector=ICON/'svg'/(key+'.svg')
        if check:
            assert Image.open(png).convert('RGBA').tobytes()==img.tobytes(),key+' stale PNG'
            assert vector.read_text('utf8')==svg,key+' stale SVG'
        else:
            img.save(png);vector.write_text(svg,encoding='utf8')
    manifest=json.dumps(sources,ensure_ascii=False,indent=2)+'\n'
    if check:assert (ICON/'achievement-sources.json').read_text('utf8')==manifest,'stale material manifest'
    else:(ICON/'achievement-sources.json').write_text(manifest,encoding='utf8')
    print(len(outputs),'transparent illustrated achievements, complete models, distinct pixels, no clipped layers')

if __name__=='__main__' and '--audit' not in sys.argv:main()
