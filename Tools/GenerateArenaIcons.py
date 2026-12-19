"""Generate original faceted arena emblems and a review sheet. Requires Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageColor
import re, math
root=Path(__file__).resolve().parents[1]
out=root/'Game/Assets/Resources/ArenaIcons'
out.mkdir(exist_ok=True,parents=True)
cards=re.findall(r'new CardDefinition\("([^"]+)"', (root/'Game/Assets/_Game/Gameplay/Cards/CardCatalog.cs').read_text('utf8'))
ids=['NV01','NV02','NV03','NV04','K1_NV01','K1_NV02','K1_NV03','K1_NV04']+[k for prefix in ['K2_','P_','L_'] for k in cards if k.startswith(prefix)]+['K2','HEART','EXP','BOSS']
assert len(set(ids))==len(ids)==56
palette='ff6333 49d6ff ffcb21 e79859 38edb2 9de93d ffe79e bf72ff ff5479 7999ff'.split()
colors=[0,4,7,9,1,4,7,9]+[i for i in range(8) for _ in range(2)]+[0,2,8,4,1,4,9,1,0,7,9,1,8,4,2,9,5,7,0,8,1,3,7,7]+[2]*4+[7,8,1,0]
sheet=Image.new('RGB',(8*112,7*112),'#101624')
S=4
def mix(a,b,f):
    return tuple(round(u+(v-u)*f) for u,v in zip(a,b))
def pts(p):
    return [(round(S*x),round(S*y)) for x,y in zip(p[::2],p[1::2])]
def poly(p,c):
    d.polygon(pts(p),fill=c)
def line(p,c,w=5):
    d.line(pts(p),fill=c,width=S*w,joint='curve')
def dot(x,y,r,c):
    d.ellipse(((x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S),fill=c)
def gem(x,y,r):
    poly([x,y-r,x+r*.68,y,x,y+r,x-r*.68,y],a)
    poly([x,y-r,x,y+r,x-r*.68,y],b)
    poly([x,y-r,x,y,x-r*.68,y],w)
def star(x,y,r,c):
    poly([x,y-r,x+r*.24,y-r*.23,x+r,y,x+r*.24,y+r*.23,x,y+r,x-r*.24,y+r*.23,x-r,y,x-r*.24,y-r*.23],c)
def ray(i,n,r,x=64,y=64):
    t=2*math.pi*i/n
    return [x+math.sin(t)*r,y-math.cos(t)*r]
def ring(r,c,width=5,x=64,y=64):
    dot(x,y,r,c); dot(x,y,r-width,k)
def shield():
    poly([29,40,64,24,99,40,94,76,82,93,64,105,46,93,34,76],b)
    poly([64,31,92,44,87,75,76,90,64,97],a)
    poly([64,31,36,44,41,75,52,90,64,97],m)
def heart():
    poly([64,103,24,61,24,44,36,31,51,31,64,43,77,31,92,31,104,44,104,61],a)
    poly([64,43,51,31,36,31,24,44,24,61,64,103,49,58],b)
    line([33,53,40,41,49,41],w,5)
def eye():
    poly([21,64,43,43,64,38,85,43,107,64,85,85,64,90,43,85],b)
    dot(64,64,21,k);gem(64,64,16)
def bolt():
    poly([65,24,94,24,70,54,96,54,43,108,56,72,32,72],a)
    poly([65,24,80,24,52,62,74,62,43,108,56,72,32,72],w)
def fire(x,y,r):
    poly([x,y-r,x+r*.27,y-r*.26,x+r*.54,y-r*.54,x+r*.72,y+r*.18,x+r*.46,y+r*.72,x,y+r,x-r*.5,y+r*.74,x-r*.76,y+r*.16,x-r*.52,y-r*.55,x-r*.3,y-r*.22],a)
    poly([x,y-r*.42,x+r*.4,y+r*.43,x,y+r,x-r*.4,y+r*.43],'#ffe57a')
    star(x,y+r*.55,r*.32,w)
def arrow(x,y,dx,dy):
    line([x,y,x+dx,y+dy],b,6)
    X,Y=x+dx,y+dy
    poly([X,Y,X-.38*dx+.17*dy,Y-.38*dy-.17*dx,X-.26*dx,Y-.26*dy,X-.38*dx-.17*dy,Y-.38*dy+.17*dx],w)
for j,(name,h) in enumerate(zip(ids,colors,strict=True)):
    im=Image.new('RGBA',(128*S,128*S));d=ImageDraw.Draw(im)
    a=ImageColor.getrgb('#'+palette[h]);w=(255,255,249);k=(12,16,36)
    m=mix(a,k,.48);b=mix(a,w,.56)
    for r,c in [(62,k),(59,m),(56,b),(54,k)]:
        poly(sum([ray(i+.5,8,r) for i in range(8)],[]),c)
    for r in range(50,0,-1):
        dot(64,64,r,mix(k,m,.69*(1-r/50)))
    for x,y in [(64,13),(64,115),(13,64),(115,64)]: gem(x,y,5)
    if j==0:
        poly([30,86,30,45,64,23,98,45,98,86,77,100,83,68,68,74,64,100,60,74,45,68,51,100],b)
        poly([64,23,98,45,98,61,64,53],a);gem(64,44,18)
    elif j==1:
        line([28,40,48,32,77,51,96,80,88,100],a,9);line([28,40,30,98,88,100],b,3);arrow(30,98,68,-68)
    elif j==2:
        poly([22,83,39,69,63,23,94,28,74,38,88,71,107,83,65,94],a);poly([39,69,63,23,62,73],b);line([22,83,64,88,107,83],w,4);star(65,63,16,w)
    elif j==3:
        poly([24,70,40,39,64,22,88,39,104,70,64,104],a);poly([32,70,64,47,96,70,64,99],k)
        for t in [-1,1]:poly([64+t*25,66,64+t*5,72,64+t*11,78,64+t*22,75],w)
    elif j==19:
        for u in [-1,1]:
            poly([64,103,64+u*32,71,64+u*36,28,64+u*20,59,64+u*10,48,64+u*14,70,64,81],a)
            line([64+u*26,62,64+u*40,52],b,4)
        gem(64,46,22)
    elif j in (4,44):
        shield()
        if j==44:bolt()
        
        else:gem(64,62,22)
    elif j==5:
        for x in [29,57]:poly([x,33,x+17,33,x+42,64,x+17,95,x,95,x+24,64],b if x==57 else a)
    elif j==6:
        for x,y in [(44,78),(84,49)]:ring(20,a,5,x,y);star(x,y,15,w)
    elif j==7:eye();line([30,98,98,30],k,12);line([30,98,98,30],a,6)
    elif j==8:fire(64,64,42)
    elif j==9:
        for x,y,r in [(37,75,18),(61,62,24),(86,47,27)]:fire(x,y,r)
    elif j==10:
        poly([25,102,50,50,100,27,78,80],a);poly([25,102,50,50,100,27],w);poly([25,102,63,65,78,80],m)
    elif j in (11,39,45):
        ring(30,a,6)
        for i in range(8):line(ray(i,8,22)+ray(i,8,42),b,5)
        if j==11:
            for i in range(8):line(ray(i-.43,8,37)+ray(i,8,31)+ray(i+.43,8,37),w,3)
        elif j==45:bolt()
        else:dot(64,64,10,w)
    elif j==12:bolt()
    elif j==13:
        line([32,85,58,35,87,79,55,72,32,85],a,6)
        for x,y in [(32,85),(58,35),(87,79)]:dot(x,y,12,b);dot(x,y,6,w)
    elif j==14:
        poly([30,67,51,32,85,28,103,63,81,88,46,95],a);poly([30,67,51,32,85,28,63,59],b);poly([46,95,63,59,103,63,81,88],m)
        line([28,99,48,78],w,4)
    elif j==15:
        for p in [[24,51,57,30,48,62,58,75,38,94],[68,29,100,45,82,67,64,63],[69,73,88,80,79,103,55,96]]:poly(p,b if p[0]==68 else a)
    elif j==16:
        for i in [0,18]:poly([23,73+i,56,32+i,102,30+i,60,46+i],b if i else a)
    elif j==17:
        line([26,44,53,32,90,34,101,47,71,60,38,59,50,48,78,45],b,6)
        for i in range(3):line([37+i*8,69+i*13,58+i*4,74+i*13,90-i*6,65+i*13],a,6)
    elif j==18:
        poly([32,98,42,58,59,69,58,46,74,51,95,26,87,72,72,67,68,87,53,83],a);line([32,98,88,36],b,4)
    elif j==20:arrow(30,96,66,-66);star(63,65,26,w)
    elif j==21:
        shield();star(64,62,24,w)
    elif j==22:ring(32,a,9);dot(58,59,17,m);star(50,49,13,w)
    elif j==23:
        for i in range(4):line(sum([ray(i+t/80,4,11+t) for t in range(32)],[]),a,7)
        star(64,64,14,w)
    elif j==24:
        poly([24,88,39,78,59,52,56,36,70,24,99,42,98,63,77,70,54,103],a)
        for i in range(4):line([63+i*10,34+i*5,55+i*10,49+i*5],b,7)
    elif j in (25,31,32,38):
        if j==32:ring(31,a,4)
        if j==38:line([32,42,84,94],a,8)
        if j==25:
            for i in range(3):line([27,49+i*10,54-i*7,49+i*10],a,4)
        poly([43,74,76,31,100,26,94,50,54,85],b);line([47,80,99,27],a,4);line([31,67,61,97],w,6);line([43,85,29,99],a,7)
        if j==31:star(42,35,13,w)
    elif j in (26,29,36,53):
        heart()
        if j==26:line([36,64,51,64,57,52,68,77,75,64,93,64],k,4)
        if j==29:line([64,47,64,80],w,9);line([48,64,80,64],w,9)
        if j==36:poly([39,47,54,47,50,74,74,74,78,47,91,47,82,82,45,82],k)
    elif j==27:
        poly([57,28,88,37,71,72,94,83,92,94,37,94,36,77],b)
        for y in [37,50,63]:line([26,y,53,y],a,6)
    elif j==28:line([37,31,37,77,48,91,80,91,91,77,91,31],a,17);line([37,31,37,50],w,17);line([91,31,91,50],w,17)
    elif j==30:poly([26,37,48,28,64,44,80,28,102,37,94,58,86,54,88,95,40,95,42,54,34,58],a);gem(64,63,21)
    elif j in (33,52):
        for i in range(3):gem(*ray(i,3,25),16)
        if j==52:star(64,64,19,w)
        else:ring(13,b,4)
    elif j==34:ring(35,a,6);line([64,37,64,64,82,76],w,7)
    elif j==35:
        for u in [-1,1]:poly([64,46,64+u*19,35,64+u*38,35,64+u*38,87,64+u*22,86,64,95],a if u==1 else b)
        line([64,46,64,95],k,4);star(64,53,18,w)
    elif j==37:
        for i in [-1,0,1]:arrow(64+i*10,92,25*i,-60+abs(i)*13)
    elif j==40:
        for i in range(4):dot(*ray(i,4,21),16,a)
        star(64,64,23,w)
    elif j in (41,51):
        for x,y in [(32,42),(43,33),(54,24)][-3 if j==41 else -2:]:
            poly([x,y,x+41,y,x+41,y+56,x,y+56],b);poly([x+4,y+4,x+37,y+4,x+37,y+52,x+4,y+52],m)
        gem(74,52,19)
        if j==51:star(47,79,18,w)
    elif j in (42,55):
        poly([23,28,48,46,80,46,105,28,94,70,78,95,64,102,50,95,34,70],a)
        for u in [-1,1]:poly([64+u*29,57,64+u*4,67,64+u*10,76,64+u*20,73],k)
        if j==55:poly([38,27,53,36,64,18,75,36,90,27,83,48,45,48],'#ffe177')
        gem(64,43,19 if j==55 else 10)
    elif j==43:ring(29,a);ring(14,b);arrow(64,64,35,-35)
    elif j==46:
        poly([32,32,96,32,96,96,32,96],b)
        for x,y in [(46,46),(82,46),(46,82),(82,82),(64,64)]:dot(x,y,6,k)
    elif j==47:eye();star(64,28,12,w)
    elif j==48:ring(32,a,6);poly([28,32,28,59,54,42],w);star(64,64,20,w)
    elif j==49:
        for u in [-1,1]:poly([64,69,64+u*42,30,64+u*36,62,64+u*18,69,64+u*31,71,64+u*23,83,64,93],b)
        gem(64,67,30)
    elif j==50:poly([27,42,64,26,101,42,101,85,64,102,27,85],a);line([27,42,64,61,101,42],b,6);line([64,61,64,102],b,6);star(64,59,18,w)
    elif j==54:gem(64,64,42);star(86,40,12,w)
    tile=im.resize((128,128),Image.Resampling.LANCZOS)
    tile.save(out/(name+'.png'))
    sheet.paste(tile.resize((100,100)),((j%8)*112+6,(j//8)*112+6),tile.resize((100,100)))
sheet.save(root/'Docs/ArenaIcons.png')

