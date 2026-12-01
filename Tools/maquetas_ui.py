import json, re, math
from PIL import Image, ImageDraw, ImageFont
ES=json.load(open('/home/user/pruebagit/Data/locale/ui.es.json',encoding='utf-8'))
W,H=1920,1080
BG=(15,26,23); IDLE=(31,43,38); IDLE_EDGE=(61,81,72); SEL=(63,182,122); SEL_EDGE=(169,236,199)
INK=(232,239,233); DIM=(157,179,168); ONSEL=(12,26,20); ACC=(63,182,122); GOLD=(240,190,60); PANEL=(24,36,32); LINE=(61,81,72)
def F(sz,b=False): return ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf'%('-Bold' if b else ''),sz)
def Y(y): return H-y
# --- icon shapes parsed from the real TileIcons.cs
src=open('/home/user/pruebagit/Game/Assets/Football/Runtime/TileIcons.cs',encoding='utf-8').read()
body=src[src.index('switch (kind)'):]
ICONS={}
def num(t): return float(t.strip().rstrip('f'))
for c in re.split(r'case TileIconKind\.',body)[1:]:
    name=c.split(':')[0]; sh=[]
    for m in re.finditer(r'\b([RC])\(([^()]*)\)',c):
        a=[x.strip() for x in m.group(2).split(',')]; cut=a[-1]=='true'; n=[num(x) for x in a if x not in('true','false')]
        sh.append((m.group(1),n[0],n[1],n[2],n[3],n[4] if (m.group(1)=='R' and len(n)>4) else 0,cut))
    ICONS[name]=sh
def icon(d,name,cx,cy,size,ink,fill):
    k=size/100
    for t,x,y,w,h,rot,cut in ICONS.get(name,[]):
        X=cx+x*k; Yy=cy-y*k; Wd=w*k; Hh=h*k; col=fill if cut else ink
        if t=='C': d.ellipse([X-Wd/2,Yy-Hh/2,X+Wd/2,Yy+Hh/2],fill=col)
        else:
            a=math.radians(rot); pts=[]
            for dx,dy in ((-Wd/2,-Hh/2),(Wd/2,-Hh/2),(Wd/2,Hh/2),(-Wd/2,Hh/2)):
                pts.append((X+dx*math.cos(a)+dy*math.sin(a),Yy-dx*math.sin(a)+dy*math.cos(a)))
            d.polygon(pts,fill=col)
def wrap(d,text,font,width):
    out=[]; 
    for para in text.split('\n'):
        cur=''
        for w in para.split():
            t=(cur+' '+w).strip()
            if d.textlength(t,font=font)<=width: cur=t
            else: out.append(cur); cur=w
        out.append(cur)
    return out
def tile(d,x,y,w,h,title,sub,badge,icon_name,sel):
    d.rectangle([x,y,x+w,y+h],fill=SEL if sel else IDLE,outline=SEL_EDGE if sel else IDLE_EDGE,width=3)
    ink=ONSEL if sel else INK; dim=ONSEL if sel else DIM; fill=SEL if sel else IDLE
    icon(d,icon_name,x+w-22-40,y+22+40,80,dim,fill)
    for j,l in enumerate(wrap(d,title.upper(),F(38 if sel else 34,True),w-44-100)): d.text((x+22,y+22+j*40),l,font=F(38 if sel else 34,True),fill=ink)
    lines=wrap(d,sub,F(22),w-44); base=y+h-22-40-len(lines)*27
    for j,l in enumerate(lines): d.text((x+22,base+j*27),l,font=F(22),fill=dim)
    if badge: d.text((x+w-22-d.textlength(badge,font=F(26)),y+h-22-34),badge,font=F(26),fill=dim)
def grid(d,items,cols,left,top,tw,th,gap,sel=0):
    for i,(t,s,b,ic) in enumerate(items):
        tile(d,left+(i%cols)*(tw+gap),top+(i//cols)*(th+gap),tw,th,t,s,b,ic,i==sel)
def pitch_lines(d):
    c=(31,60,48)
    d.rectangle([40,40,W-40,H-40],outline=c,width=3); d.line([960,40,960,H-40],fill=c,width=3); d.ellipse([830,410,1090,670],outline=c,width=3)

# ---------------- 1. menú principal
im=Image.new('RGB',(W,H),BG); d=ImageDraw.Draw(im); pitch_lines(d)
d.rectangle([830,410,1090,670],fill=BG)
d.text((90,60),ES['app.title'],font=F(84,True),fill=SEL_EDGE); d.text((90,165),ES['app.tagline'],font=F(22),fill=DIM)
d.text((W-90-d.textlength(ES['menu.crumb'],font=F(24)),70),ES['menu.crumb'],font=F(24),fill=DIM)
ents=[('menu.friendly','Ball','menu.play'),('menu.potrero','Goal','menu.play'),('menu.career','Trophy','menu.enter'),('menu.tournament','Bracket','menu.play'),('menu.settings','Gear','menu.enter'),('menu.benchmark','Gauge','menu.enter'),('menu.gallery','Frame','menu.enter')]
items=[(ES[k],ES[k+'.desc'],ES[b],i) for k,i,b in ents]
gw=4*410+3*16; grid(d,items,4,960-gw/2,H-800,410,300,16)
d.text((960-d.textlength(ES['app.version'],font=F(22))/2,H-60),ES['app.version'],font=F(22),fill=DIM)
im.save('1_menu_principal.png')

# ---------------- 2/3. menús de la carrera
def career_bar(d,active):
    labels=[ES['career.section.%d'%i] for i in range(5)]
    for i,l in enumerate(labels):
        x=40+i*262; y0=Y(1030+42)
        on=i==active
        d.rectangle([x+5,y0,x+5+252,y0+84],fill=(40,70,58) if on else (40,52,47),outline=IDLE_EDGE)
        d.text((x+5+126-d.textlength(l,font=F(22,True))/2,y0+30),l,font=F(22,True),fill=SEL_EDGE if on else DIM)
    d.rectangle([W-340,Y(1030+42),W-40,Y(1030-42)],outline=IDLE_EDGE)
def career_menu(tab,keys,fname,currency_badge=None):
    im=Image.new('RGB',(W,H),BG); d=ImageDraw.Draw(im); career_bar(d,tab)
    d.text((136,Y(945)-35),ES['career.section.%d'%tab],font=F(52,True),fill=INK)
    d.text((W-136-d.textlength(ES['career.menu.crumb'],font=F(24)),Y(945)-14),ES['career.menu.crumb'],font=F(24),fill=DIM)
    items=[(ES['career.menu.'+k],ES['career.menu.'+k+'.desc'],(ES['career.currency.usd'] if k=='currency' else ''),ic) for k,ic in keys]
    grid(d,items,4,136,H-880,400,290,16)
    im.save(fname)
career_menu(1,[('squad','Shirt'),('lineup','Pitch'),('contracts','Document'),('reserve','Person'),('penalties','Goal')],'2_carrera_plantilla.png')
career_menu(3,[('office','Briefcase'),('finance','Coin'),('stadium','Stadium'),('currency','Coin')],'3_carrera_oficina.png')

# ---------------- 4. central
im=Image.new('RGB',(W,H),BG); d=ImageDraw.Draw(im); career_bar(d,0)
def frame(x,y,w,h,col=PANEL): d.rectangle([x-w/2,Y(y)-h/2,x+w/2,Y(y)+h/2],fill=col,outline=LINE,width=2)
frame(280,915,500,130); d.ellipse([50,Y(915)-50,150,Y(915)+50],fill=(30,60,140)); d.text((190,Y(940)-18),'BOCA JUNIORS',font=F(28,True),fill=INK); d.text((190,Y(890)-14),'Clausura',font=F(22),fill=ACC)
# destacado
frame(280,745,500,180); d.text((50,Y(815)-12),ES['career.spot.title'],font=F(20,True),fill=ACC)
d.ellipse([60,Y(735)-55,170,Y(735)+55],fill=(30,100,70)); d.text((115-d.textlength('10',font=F(54,True))/2,Y(735)-32),'10',font=F(54,True),fill=INK)
d.text((200,Y(765)-18),'Lucas Benítez',font=F(28,True),fill=INK)
d.text((200,Y(735)-14),(ES['career.spot.line'].format('MCO',84,78)),font=F(20),fill=DIM)
# buzón
frame(280,400,500,440); d.text((50,Y(595)-14),ES['career.news'],font=F(26,True),fill=ACC)
for i,t in enumerate(['Premio de la directiva: cumpliste 2 objetivo(s) de la temporada y te suman US$1.2 M al presupuesto de fichajes.','Semana de clásico: la prensa te provoca. ¿Qué respondés?','Un club grande ofrece dinero por una de las promesas de la cantera.']):
    for j,l in enumerate(wrap(d,t,F(19),450)[:3]): d.text((50,Y(535-i*76)-30+j*22),l,font=F(19),fill=INK)
# partido
frame(825,660,560,640); d.text((825-d.textlength('Sábado, 22 Nov',font=F(28))/2,Y(945)-16),'Sábado, 22 Nov',font=F(28),fill=INK)
d.text((825-d.textlength('Jornada 7',font=F(22))/2,Y(900)-12),'Jornada 7',font=F(22),fill=ACC)
d.ellipse([630,Y(740)-60,750,Y(740)+60],fill=(30,60,140)); d.ellipse([900,Y(740)-60,1020,Y(740)+60],fill=(190,30,40))
d.text((825-d.textlength('VS',font=F(40,True))/2,Y(740)-24),'VS',font=F(40,True),fill=DIM)
d.rectangle([615,Y(395)-42,1035,Y(395)+42],fill=(30,100,70)); d.text((825-d.textlength(ES['career.play'],font=F(34,True))/2,Y(395)-20),ES['career.play'],font=F(34,True),fill=INK)
for i in range(5):
    x=825+(i-2)*110; d.rectangle([x-52,Y(235)-85,x+52,Y(235)+85],fill=(40,70,58) if i==0 else PANEL,outline=LINE)
    d.text((x-d.textlength(str(22+i),font=F(34))/2,Y(250)-18),str(22+i),font=F(34),fill=INK)
# progreso
d.rectangle([555,Y(122)-7,845,Y(122)+7],fill=LINE); d.rectangle([555,Y(122)-7,555+290*7/29,Y(122)+7],fill=ACC)
d.text((700-d.textlength(ES['career.progress.matches'].format(7,29),font=F(18))/2,Y(96)-10),ES['career.progress.matches'].format(7,29),font=F(18),fill=DIM)
d.rectangle([860,Y(122)-7,1100,Y(122)+7],fill=LINE); d.rectangle([860,Y(122)-7,860+240*2/5,Y(122)+7],fill=GOLD)
d.text((980-d.textlength(ES['career.progress.goals'].format(2,5),font=F(18))/2,Y(96)-10),ES['career.progress.goals'].format(2,5),font=F(18),fill=DIM)
# tabla
frame(1510,560,760,860)
for i,(n,p) in enumerate([('Boca Juniors',16),('River Plate',15),('Racing',13),('Estudiantes',12),('Independiente',11),('San Lorenzo',10),('Vélez',9),('Talleres',8)]):
    d.text((1160,Y(890)-10+i*44),'%d'%(i+1),font=F(18),fill=DIM); d.text((1200,Y(890)-10+i*44),n,font=F(18),fill=INK); d.text((1820,Y(890)-10+i*44),str(p),font=F(18),fill=INK)
im.save('4_carrera_central.png')

# ---------------- 5. entrada de los equipos: cartel del partido con iconos
im=Image.new('RGB',(W,H),(22,70,40)); d=ImageDraw.Draw(im)
for i in range(0,W,160): d.rectangle([i,0,i+80,H],fill=(26,78,46))
d.rectangle([0,0,W,330],fill=(70,76,84))                       # tribuna
d.rectangle([0,330,W,370],fill=(20,60,150))                    # cartel perimetral
d.rectangle([860,300,1060,372],fill=(8,10,16))                 # boca del túnel
CX,CY,CW,CH=960,800,1180,290
card=Image.new('RGBA',(W,H),(0,0,0,0)); cd=ImageDraw.Draw(card)
cd.rectangle([CX-CW/2,Y(CY)-CH/2,CX+CW/2,Y(CY)+CH/2],fill=(10,15,23,210)); cd.rectangle([CX-CW/2,Y(CY)+CH/2-10,CX+CW/2,Y(CY)+CH/2],fill=(77,191,255,255))
im.paste(card,(0,0),card); d=ImageDraw.Draw(im)
ACC2=(77,191,255); CUT=(15,22,31); DIMT=(204,230,217)
d.ellipse([CX-470-75,Y(CY)-75,CX-470+75,Y(CY)+75],fill=(20,60,150)); d.ellipse([CX+470-75,Y(CY)-75,CX+470+75,Y(CY)+75],fill=(190,30,40))
for x,t in ((CX-215,'BOCA JUNIORS'),(CX+215,'INDEPENDIENTE')):
    fs=40
    while d.textlength(t,font=F(fs,True))>330: fs-=2
    d.text((x-d.textlength(t,font=F(fs,True))/2,Y(CY)-fs*0.6),t,font=F(fs,True),fill=INK)
d.text((CX-d.textlength('V',font=F(72,True))/2,Y(CY+20)-42),'V',font=F(72,True),fill=ACC2)
icon(d,'Home',CX-470-45,Y(CY-100),44,ACC2,CUT); d.text((CX-470+55,Y(CY-100)-14),ES['intro.home'],font=F(22),fill=DIMT)
icon(d,'Away',CX+470-45,Y(CY-100),44,ACC2,CUT); d.text((CX+470+55,Y(CY-100)-14),ES['intro.away'],font=F(22),fill=DIMT)
vy=Y(CY-CH/2+34); icon(d,'Stadium',CX-190,vy,44,ACC2,CUT); d.text((CX-150,vy-18),'ALBERTO J. ARMANDO',font=F(30),fill=DIMT)
icon(d,'Tunnel',CX-CW/2+50,Y(CY+CH/2-46),54,(150,155,160),CUT); icon(d,'Whistle',CX+CW/2-50,Y(CY+CH/2-46),54,(150,155,160),CUT)
d.text((60,H-70),'Salen del túnel de a pares, el árbitro al frente',font=F(26),fill=(255,255,255))
im.save('5_entrada_cartel.png')
# ---------------- 6. iconos nuevos de la entrada
names=['Home','Away','Whistle','Tunnel','Tap','Stadium','Pitch']
im=Image.new('RGB',(len(names)*170,200),BG); d=ImageDraw.Draw(im)
for i,n in enumerate(names):
    cx=i*170+85; d.rectangle([cx-70,10,cx+70,150],fill=IDLE); icon(d,n,cx,80,100,DIM,IDLE); d.text((cx-d.textlength(n,font=F(20))/2,160),n,font=F(20),fill=INK)
im.save('6_iconos_entrada.png')

# ---------------- 7. configuración de notificaciones
im=Image.new('RGB',(W,H),BG); d=ImageDraw.Draw(im); career_bar(d,3)
d.rectangle([210,Y(540)-430,1710,Y(540)+430],fill=PANEL,outline=LINE,width=2)
d.text((210+30,Y(945)-30),ES['career.menu.notifications'],font=F(44,True),fill=ACC)
d.text((210+30,Y(885)-14),ES['career.notif.note'],font=F(22),fill=DIM)
ons=[True,True,False,True,False,True]
for i in range(6):
    y=790-i*100; d.rectangle([260,Y(y)-42,1660,Y(y)+42],fill=(30,44,39),outline=LINE)
    icon(d,'Bell',270,Y(y),52,SEL_EDGE if ons[i] else DIM,(30,44,39))
    d.text((310,Y(y+16)-18),ES['news.cat.%d'%i],font=F(28),fill=INK)
    d.text((310,Y(y-20)-16),ES['news.cat.%d.desc'%i],font=F(20),fill=DIM)
    d.rectangle([1380,Y(y)-30,1640,Y(y)+30],fill=(30,100,70) if ons[i] else (40,52,47))
    t=ES['career.notif.on' if ons[i] else 'career.notif.off']; d.text((1510-d.textlength(t,font=F(24))/2,Y(y)-14),t,font=F(24),fill=INK)
d.rectangle([130,Y(120)-32,370,Y(120)+32],fill=(30,100,70)); d.text((250-d.textlength(ES['career.back'],font=F(28))/2,Y(120)-16),ES['career.back'],font=F(28),fill=INK)
im.save('7_notificaciones.png')
# ---------------- 8. aviso de noticia nueva + filtro + insignia (sobre la central)
im=Image.open('4_carrera_central.png').convert('RGB'); d=ImageDraw.Draw(im)
d.ellipse([40+262-30-17,Y(1030+42-6)-17,40+262-30+17,Y(1030+42-6)+17],fill=(255,158,77)); d.text((40+262-30-6,Y(1030+36)-12),'2',font=F(20,True),fill=(0,0,0))
d.rectangle([960-553,Y(905)-63,960+553,Y(905)+63],fill=(13,23,20),outline=SEL_EDGE,width=3)
icon(d,'Bell',960-550+60,Y(905),54,SEL_EDGE,(13,23,20))
d.text((1000-550+130-100+260-260,Y(905+32)-12),ES['news.toast.new']+' · '+ES['news.cat.1'],font=F(20,True),fill=ACC)
for j,l in enumerate(wrap(d,'Un club grande ofrece dinero por una de las promesas de la cantera.',F(22),900)[:2]): d.text((1000-550+130-100+260-260,Y(905-14)-8+j*26),l,font=F(22),fill=INK)
# buzón con filtro y puntos de nuevas
d.rectangle([50,Y(595)-22,1000//2+10,Y(595)+22],fill=PANEL)
d.rectangle([535-90,Y(595)-22,535+90,Y(595)+22],fill=(40,70,58),outline=LINE); t=ES['news.cat.1']; d.text((445+90-d.textlength(t,font=F(16))/2+0,Y(595)-10),t,font=F(16),fill=INK)
d.text((50,Y(595)-14),ES['career.news.new'].format(2),font=F(26,True),fill=(255,158,77))
im.save('8_aviso_noticia.png')
print('ok')
