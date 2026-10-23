"""Draw authored terrain and resource coordinates; no game execution or tests."""
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent
STAGES = json.loads((ROOT/'Assets/RailwayAnimals/Resources/CampaignStages.json').read_text(encoding='utf-8'))['stages']
BG, CARD, INK, MUTED = '#101b21', '#18272e', '#edf1e6', '#a6b9b5'
GROUND, ROCK, START, STATION = '#49604d', '#a0a59a', '#7ff0cb', '#f5cd78'
WOOD, ORE = '#ffac55', '#55d9ff'

def font(size, bold=False):
    return ImageFont.truetype('C:/Windows/Fonts/malgunbd.ttf' if bold else 'C:/Windows/Fonts/malgun.ttf',size)

def rock_cells(obstacle):
    w,h,c=obstacle['width'],obstacle['height'],obstacle['cornerCut']
    for dx in range(w):
        for dy in range(h):
            u,v,rw,rh=dx,dy,w,h
            for _ in range(obstacle.get('rotation',0)):
                u,v,rw,rh=v,rw-1-u,rh,rw
            arm=max(1,min(obstacle.get('thickness',1),rw,rh))
            middle=(rw-arm)//2
            shape=obstacle.get('shape',0)
            filled = (min(dx+dy,w-1-dx+dy,dx+h-1-dy,w-1-dx+h-1-dy)>=c)
            if shape==1: filled=u<arm or v<arm
            if shape==2: filled=v>=rh-arm or middle<=u<middle+arm
            if shape==3: filled=middle<=u<middle+arm or (rh-arm)//2<=v<(rh-arm)//2+arm
            if shape==4: filled=abs((2*u-rw+1)*rh-(2*v-rh+1)*rw)<=arm*max(rw,rh)
            if shape==5: filled=abs(2*u-rw+1)*rh+abs(2*v-rh+1)*rw<=rw*rh
            if filled:
                yield obstacle['x']+dx,obstacle['y']+dy

def card(image,box,index,compact=False):
    d=ImageDraw.Draw(image)
    l,t,r,b=box
    d.rounded_rectangle(box,radius=16,fill=CARD,outline='#2c4148')
    s=STAGES[index]
    d.text((l+18,t+12),f'{index+1:02d}  {s["title"]}',font=font(19 if compact else 25,True),fill=INK)
    occupied=len({cell for o in s['obstacles'] for cell in rock_cells(o)})
    density=round(100*occupied/(s['width']*s['height']))
    d.text((l+18,t+46),f'{s.get("terrainStyle", "")} · 바위 {density}% · 자원 {len(s.get("resources",[]))}곳',
           font=font(13 if compact else 17),fill=MUTED)
    area=(l+20,t+80,r-20,b-18)
    w,h=s['width'],s['height']
    scale=min((area[2]-area[0])/w,(area[3]-area[1])/h)
    ox=(area[0]+area[2]-w*scale)/2
    oy=(area[1]+area[3]-h*scale)/2
    def pos(x,y):
        return ox+(x+.5)*scale,oy+(h-y-.5)*scale
    d.rectangle((ox,oy,ox+w*scale,oy+h*scale),fill=GROUND)
    for x in range(0,w,5):
        for y in range(0,h,5):
            px,py=pos(x,y)
            d.ellipse((px-.6,py-.6,px+.6,py+.6),fill='#63745d')
    for obstacle in s['obstacles']:
        for x,y in rock_cells(obstacle):
            px,py=pos(x,y)
            d.rectangle((px-scale/2,py-scale/2,px+scale/2,py+scale/2),fill=ROCK)
    for resource in s.get('resources',[]):
        px,py=pos(resource['x'],resource['y'])
        radius=max(3,scale*.57)
        if resource['kind']==1:
            d.polygon([(px,py-radius),(px-radius,py+radius),(px+radius,py+radius)],fill=WOOD,outline=BG)
        else:
            d.polygon([(px,py-radius),(px+radius,py),(px,py+radius),(px-radius,py)],fill=ORE,outline=BG)
    # Only the eight already-built starting track cells are drawn.
    # No future rail route or corridor is encoded in the terrain data.
    d.line([pos(4,12),pos(11,12)],fill=START,width=max(2,round(scale*.35)))
    radius=max(3,scale*.7)
    sx,sy=pos(4,12)
    d.ellipse((sx-radius,sy-radius,sx+radius,sy+radius),fill=START,outline=BG)
    ex,ey=pos(s['destination']['x'],s['destination']['y'])
    d.rectangle((ex-radius,ey-radius,ex+radius,ey+radius),fill=STATION,outline=BG)

def header(d,title):
    d.text((42,26),title,font=font(37,True),fill=INK)
    d.text((42,84),'게임과 같은 바위·자원 좌표 · 레일은 플레이어가 직접 계획합니다',font=font(21),fill=MUTED)
    d.text((42,127),'● 출발 / 기존 선로',font=font(18),fill=START)
    d.text((285,127),'■ 도착역',font=font(18),fill=STATION)
    d.text((445,127),'■ 바위',font=font(18),fill=ROCK)
    d.text((590,127),'▲ 목재',font=font(18),fill=WOOD)
    d.text((730,127),'◆ 광석',font=font(18),fill=ORE)

def chapter(ch):
    im=Image.new('RGB',(1600,2100),BG)
    d=ImageDraw.Draw(im)
    start=ch*10
    header(d,f'기찻길 동물들  /  {start+1:02d}–{start+10:02d} 지형과 자원')
    for i in range(10):
        x,y=40+(i%2)*780,185+(i//2)*368
        card(im,(x,y,x+760,y+350),start+i)
    d.text((42,2043),'저장된 바위·목재·광석 좌표 도면 · 장식 생략 · 테스트·게임 실행·빌드 미수행',font=font(18),fill=MUTED)
    im.save(OUT/f'terrain-{start+1:02d}-{start+10:02d}.png')

def overview():
    im=Image.new('RGB',(2640,3200),BG)
    d=ImageDraw.Draw(im)
    header(d,'기찻길 동물들  /  전체 60단계 지형과 자원')
    for i in range(60):
        x,y=30+(i%6)*435,185+(i//6)*296
        card(im,(x,y,x+415,y+278),i,True)
    d.text((40,3150),'CampaignStages.json의 바위·자원 좌표 · 정답 경로 없음 · 장식 생략 · 실행 검증 미수행',font=font(19),fill=MUTED)
    im.save(OUT/'terrain-all-60.png')

def detail():
    im=Image.new('RGB',(1800,1900),BG)
    d=ImageDraw.Draw(im)
    header(d,'서로 다른 초반 배치  /  02–07단계')
    for i in range(6):
        x,y=40+(i%2)*880,185+(i//2)*550
        card(im,(x,y,x+860,y+530),i+1)
    d.text((42,1850),'저장된 지형·자원 위치 도면 · 정답 경로 없음 · 테스트·게임 실행·빌드 미수행',font=font(20),fill=MUTED)
    im.save(OUT/'terrain-resources-02-07.png')

if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True)
    for chapter_index in range(6):
        chapter(chapter_index)
    overview()
    detail()
    print('Wrote six resource/terrain sheets, the overview and the enlarged opening stages.')
