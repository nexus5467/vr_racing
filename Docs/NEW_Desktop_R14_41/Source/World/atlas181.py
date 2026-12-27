"""Draw the original shop artwork from vector primitives. No source images.
Run with Pillow on Windows, specify the output PNG explicitly. No bundled fonts."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import math,sys
items=[
    ('咖啡','COFFEE','#18332f','#f5c887','#fbefcf'),
    ('烘焙','BAKERY','#872c1d','#fdb864','#fff2cf'),
    ('车房','GARAGE','#112440','#fb5a32','#ecf2ea'),
    ('唱片','VINYL','#382246','#df7496','#fff0ce'),
    ('花屋','BLOOM','#14473f','#f69383','#eef9ce'),
    ('书店','BOOKS','#112d42','#79cccf','#ffe9ae'),
    ('汽水','SODA','#98243a','#7fdee2','#fffde1'),
    ('相机','CAMERA','#18212b','#f6c84c','#e9eeee')]
S=3
def scale(v):return int(round(v*S))
def pos(x,y):return (scale(x),scale(y))
def rect(x,y,w,h,color,r=0):
    draw.rounded_rectangle((pos(x,y),pos(x+w,y+h)),radius=scale(r),fill=color)
def oval(x,y,rx,ry,color):
    draw.ellipse((pos(x-rx,y-ry),pos(x+rx,y+ry)),fill=color)
def line(points,width,color):
    draw.line([pos(*q) for q in points],fill=color,width=scale(width),joint='curve')
def text(x,y,t,size,color,face='arialbd.ttf'):
    f=ImageFont.truetype('C:/Windows/Fonts/'+face,scale(size))
    l,u,r,b=draw.textbbox((0,0),t,font=f)
    draw.text((scale(x)-(r+l)*.5,scale(y)-(b+u)*.5),t,font=f,fill=color)
def polygon(points,color):
    draw.polygon([pos(*q) for q in points],fill=color)
def arc(x,y,w,h,start,end,color,width):
    draw.arc((pos(x-w,y-h),pos(x+w,y+h)),start,end,color,scale(width))
def cup(x,y,w,base,ink,light):
    oval(x+21*w,y-13*w,11*w,10*w,ink)
    oval(x+21*w,y-13*w,7*w,6*w,base)
    rect(x-22*w,y-25*w,43*w,26*w,ink,9*w)
    rect(x-22*w,y-25*w,43*w,9*w,ink)
    oval(x,y-25*w,21*w,4*w,light)
    oval(x,y-25*w,17*w,3*w,base)
    line([(x-27*w,y+4*w),(x+27*w,y+4*w)],3*w,ink)
def bread(x,y,w,base,ink,light):
    oval(x,y,28*w,16*w,ink)
    arc(x,y,24*w,13*w,197,338,light,w*2)
    for j in (-10,0,10):
        line([(x+(j+3)*w,y-11*w),(x+(j-4)*w,y-w)],w*3,base)
def gear(x,y,w,base,ink,light):
    oval(x,y,28*w,28*w,ink)
    oval(x,y,22*w,22*w,base)
    for j in range(6):
        a=j*math.pi/3+.33
        line([(x,y),(x+w*23*math.cos(a),y+w*23*math.sin(a))],w*4,light)
    oval(x,y,7*w,7*w,ink);oval(x,y,4*w,4*w,base)
def record(x,y,w,base,ink,light):
    oval(x,y,w*28,w*28,ink)
    for j in [14,19,23]:
        arc(x,y,j*w,j*w,191,253,light,w*1.8)
        arc(x,y,j*w,j*w,12,74,light,w*1.8)
    oval(x,y,11*w,11*w,base);oval(x,y,3*w,3*w,light)
def bloom(x,y,w,base,ink,light):
    for j in range(6):
        a=j*math.pi/3
        oval(x+math.cos(a)*16*w,y+math.sin(a)*16*w,w*10,w*10,ink)
    oval(x,y,10*w,10*w,base);oval(x,y,7*w,7*w,light)
def book(x,y,w,base,ink,light):
    for direction in [-1,1]:
        polygon([(x+direction*i*w,y+j*w) for i,j in [(1,-14),(25,-21),(25,13),(1,19)]],ink)
        line([(x+direction*29*w,y-15*w),(x+direction*29*w,y+17*w),(x,y+24*w)],w*2.5,light)
        for k in range(3):
            line([(x+direction*6*w,y+(6*k-7)*w),(x+direction*19*w,y+(6*k-11)*w)],w*1.5,base)
def soda(x,y,w,base,ink,light):
    polygon([(x+i*w,y+j*w) for i,j in [(-20,-12),(20,-12),(14,25),(-14,25)]],ink)
    line([(x-23*w,y-15*w),(x+23*w,y-15*w)],w*4,light)
    line([(x+5*w,y-15*w),(x+9*w,y-26*w),(x+23*w,y-27*w)],w*4,light)
    oval(x,y+5*w,w*9,w*9,base);oval(x,y+5*w,w*6,w*6,light)
def photo(x,y,w,base,ink,light):
    rect(x-29*w,y-17*w,58*w,38*w,ink,4*w)
    rect(x-9*w,y-23*w,23*w,9*w,ink,2*w)
    oval(x+4*w,y+2*w,17*w,17*w,base)
    oval(x+4*w,y+2*w,12*w,12*w,light);oval(x+4*w,y+2*w,9*w,9*w,base)
    rect(x-25*w,y-13*w,9*w,6*w,base)
def bottle(x,y,h,ink,label):
    rect(x-5,y-h,10,h*.3,ink,2)
    rect(x-11,y-h*.76,22,h*.76,ink,6)
    rect(x-11,y-h*.56,22,h*.35,label,2)
    rect(x-7,y-h,14,4,'#efe5cb',2)
    line([(x-6,y-h*.71),(x-6,y-h*.60)],2,'#cdd9c8')
icons=[cup,bread,gear,record,bloom,book,soda,photo]
image=Image.new('RGBA',(1024,1024))
for i,(ch,en,base,ink,light) in enumerate(items):
    row=Image.new('RGBA',(1024*S,128*S))
    draw=ImageDraw.Draw(row)
    rect(0,0,684,128,base)
    rect(0,103,220,25,ink)
    text(110,115,'O P E N   •   营 业 中',17,base,'msyhbd.ttc')
    rect(8,6,547,4,ink)
    rect(8,94,547,4,ink)
    if i==0:cup(58,65,1,base,ink,light)
    else:icons[i](58,52,1.18,base,ink,light)
    text(169,52,ch,64,light,'msyhbd.ttc')
    line([(248,25),(248,79)],2,ink)
    text(397,53,en,55 if len(en)==6 else 65,ink if i in (0,5,7) else light,'segoeuib.ttf')
    rect(538,45,8,15,ink,3)
    rect(585,3,86,122,ink,6)
    rect(588,6,80,116,base,5)
    text(628,36,ch[0],49,light,'msyhbd.ttc');text(628,91,ch[1],49,light,'msyhbd.ttc')
    # Two counter displays per business, packed into isolated alpha cells.
    for j in range(2):
        x=775+159*j
        if i==0:
            for k in (-1,1):
                rect(x+k*34-15,39,30,61,light if k<0 else ink,3)
                rect(x+k*34-15,39,30,6,'#a5734d')
                rect(x+k*34-13,57,26,27,base,3)
                oval(x+k*34,71,6,8,ink)
            cup(x+7*(2*j-1),104,1.17,'#4d2e23','#edf1cf' if not j else '#64b8a7',ink)
        elif i==1:
            rect(x-66,58,132,11,'#c48c4e',3)
            for b in (-54,54):rect(x+b-3,66,6,44,'#d6b88c')
            for b in (-31,31):bread(x+b,45,.99,base,ink if j else '#e7a366',light)
            for b in (-38,0,38):bread(x+b,95,.75,base,'#efd39b' if j else '#c7753a',light)
        elif i==2:
            for b,w in ((-27,1.21),(26,.91)):
                oval(x+b,109-28*w,30*w,30*w,'#161719')
                gear(x+b,109-28*w,.84*w,base,'#dbdad4',ink if j else '#d8c48e')
            rect(x-57,108,113,6,'#8c807a')
        elif i==3:
            rect(x-57,29,78,78,ink if not j else '#60a791')
            for b in range(6):line([(x-50+b*9,96),(x-5+b*4,45)],4,base)
            record(x+20,70,1.5,'#ef9f60','#1e1722','#756477')
        elif i==4:
            for step in (-1,0,1):
                cx=x+step*37;cy=26+abs(step)*18
                line([(x,90),(cx,cy)],5,'#679451')
                bloom(cx,cy,.67,base,ink if (j+step)%2 else '#ffc35e',light)
            for b in (-1,1):polygon([(x,89),(x+44*b,65),(x+43*b,79)],'#789e5c')
            polygon([(x-25,82),(x+25,82),(x+20,111),(x-20,111)],'#eca174')
            rect(x-29,77,58,9,light,2)
        elif i==5:
            colors=['#ab513b','#68aca2','#deb46b','#c7c7b8','#577b9b']
            for b in range(5):
                h=40+((b*23+j*11)%44)
                left=x-59+b*17
                rect(left,109-h,16,h,colors[(b+j)%5],2)
                rect(left+3,117-h,10,5,light)
                rect(left+1,96,14,2,base)
            for b in range(4):
                rect(x+1,100-b*11,61,10,colors[(b+j)%5])
                rect(x+7,102-b*11,55,6,light)
        elif i==6:
            for b in range(4):bottle(x-47+31*b,109,73+19*((b+j)%2),['#c3e4bd','#DF6A44','#eacd5d','#76c5d8'][b],base if b%2 else '#e5b08e')
        else:
            rect(x-46,91,90,19,'#877254')
            photo(x,62,1.54,'#171e28','#c3c5bd' if not j else '#ddb467','#9fbeca')
            oval(x+14,60,4,5,'#fbfdfd')
    image.paste(row.resize((1024,128),Image.Resampling.LANCZOS),(0,i*128))
image.save(sys.argv[1],optimize=True)
