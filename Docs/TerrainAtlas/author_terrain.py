"""Author fixed stage coordinates and resource locations, without running the game.

This is an offline content tool, not a path solver or gameplay validator.
No reference rail route is generated. Existing names, bounds and stations survive.
"""
import json
import random
import argparse
from pathlib import Path
from render_terrain import rock_cells
from later_terrain import PLANS, landmarks

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / 'Assets/RailwayAnimals/Resources/CampaignStages.json'
STYLES = ['가로 단층', '사선 바위 무리', '중앙 암반과 위성 바위', '회전하는 ㄱ자 군집',
          '엇갈린 큰 섬', '계단식 짧은 능선', '마름모 너덜지대', '갈라진 T자 군집',
          '교차하는 사선 덩어리', '방향이 섞인 암반']


def separate(a, b, gap):
    return (a['x'] + a['width'] + gap <= b['x'] or
            b['x'] + b['width'] + gap <= a['x'] or
            a['y'] + a['height'] + gap <= b['y'] or
            b['y'] + b['height'] + gap <= a['y'])


def author(stage, number):
    if number == 1:
        return dict(stage, terrainStyle='직선 튜토리얼', resources=[
            dict(x=6, y=14, kind=1), dict(x=8, y=14, kind=2),
            dict(x=14, y=10, kind=1), dict(x=16, y=10, kind=2)])
    rng = random.Random(20261022 + number * 7919)
    w, h = stage['width'], stage['height']
    dest = stage['destination']
    mode = (number - 2) % len(STYLES)
    chapter = (number - 2) // len(STYLES)
    plan = PLANS[number-11] if number >= 11 else None
    obstacles = []
    safe = [dict(x=2, y=8, width=11, height=7),
            dict(x=dest['x']-3, y=dest['y']-2, width=8, height=6)]

    def make(x, y, bw, bh, shape=0, rotation=None):
        return dict(x=round(x), y=round(y), width=round(bw), height=round(bh),
                    cornerCut=1 if shape == 0 and min(bw, bh) > 3 else 0,
                    shape=shape, rotation=rng.randrange(4) if rotation is None else rotation,
                    thickness=max(2, round(min(bw, bh)*.6)))

    def place(o):
        if (o['x'] < 2 or o['y'] < 2 or o['x']+o['width'] > w-2 or
                o['y']+o['height'] > h-2):
            return False
        if any(not separate(o, s, 0) for s in safe):
            return False
        if any(not separate(o, b, 2) for b in obstacles):
            return False
        obstacles.append(o)
        return True

    def anchor(cx, cy, bw, bh, shape=0, rotation=None):
        # Local placement adjustment depends on obstacle bounds only.
        for attempt in range(40):
            ox, oy = (0, 0) if attempt == 0 else (rng.randint(-3, 3), rng.randint(-3, 3))
            if place(make(cx-bw/2+ox, cy-bh/2+oy, bw, bh, shape, rotation)):
                return

    # Later stages have explicit mixed compositions, not a repeated opening map.
    if plan is not None:
        landmarks(plan, number, w, h, anchor)
    elif mode == 0:
        for j in range(3+chapter):
            anchor(w*(.50 if j % 2 == 0 else .70), 4+j*(h-8)/(2+chapter),
                   rng.randint(13, 19), rng.randint(4, 6))
    elif mode == 1:
        for j in range(4+chapter):
            f = j/(3+chapter)
            anchor(w*(.28+.52*f), h*(.23+.52*f), 9+chapter, 9+chapter, 4, chapter % 2)
    elif mode == 2:
        anchor(w*.56, h*.52, round(w*.34), round(h*.54), 0)
        for cx, cy in [(.20,.78), (.28,.22), (.82,.25), (.80,.80)]:
            anchor(w*cx, h*cy, 8+chapter, 7+chapter, 5)
    elif mode == 3:
        for j, (cx, cy) in enumerate([(.34,.73), (.67,.70), (.45,.25), (.80,.29)]):
            anchor(w*cx, h*cy, 10+chapter, 10+chapter, 1, (j+chapter) % 4)
    elif mode == 4:
        for j, (cx, cy) in enumerate([(.30,.75), (.60,.70), (.45,.22), (.79,.30)]):
            anchor(w*cx, h*cy, round(w*.20), round(h*.30), 0)
    elif mode == 5:
        for j in range(4+chapter):
            anchor(w*(.32+.12*(j % 4)), 4+j*(h-8)/(3+chapter), 12+chapter, 4)
    elif mode == 6:
        for j in range(8+chapter):
            anchor(rng.uniform(.20,.85)*w, rng.uniform(.15,.85)*h,
                   rng.randint(7,12), rng.randint(7,12), 5)
    elif mode == 7:
        for j, (cx, cy) in enumerate([(.30,.70), (.62,.76), (.45,.27), (.78,.35)]):
            anchor(w*cx, h*cy, 11+chapter, 10+chapter, 2 if j % 2 == 0 else 3, j)
    elif mode == 8:
        for j, (cx, cy) in enumerate([(.30,.73), (.55,.37), (.78,.72), (.80,.22)]):
            anchor(w*cx, h*cy, 12+chapter, 10+chapter, 4, j % 2)
    else:
        for cx, cy, bw, bh, shape in [(.34,.78,18,5,0), (.56,.35,8,14,1),
                                     (.78,.75,12,10,4), (.78,.25,10,9,3)]:
            anchor(w*cx, h*cy, bw+chapter, bh, shape)

    # Fill remaining regions in each composition's own visual vocabulary.
    # Separate island bounds keep junctions between them rather than forming walls.
    for size_pass in range(3):
        for _ in range(1800):
            if plan is not None and size_pass < 2:
                shape = rng.choice(plan[2])
                size = rng.randint(7, 12) + (chapter//2) if size_pass == 0 else rng.randint(4,7)
                bw, bh = size, size+rng.randint(-2,1)
                if shape == 0 and rng.random() < .5:
                    bw, bh = size+4, max(3, size//2)
                elif shape in (1,2):
                    bw += rng.randint(0,3)
            elif size_pass == 2:
                bw, bh, shape = rng.randint(2,4), rng.randint(2,4), 0
            elif mode in (0, 5):
                bw, bh, shape = rng.randint(8,16) if size_pass == 0 else rng.randint(4,8), rng.randint(3,5), 0
            elif mode in (1, 8):
                bw = rng.randint(7,12) if size_pass == 0 else rng.randint(4,7)
                bh, shape = bw+rng.randint(-1,1), 4 if rng.random() < .7 else 0
            elif mode == 2:
                bw, bh, shape = rng.randint(4,8), rng.randint(4,7), 5 if size_pass == 0 else 0
            elif mode in (3, 7):
                bw = rng.randint(7,12) if size_pass == 0 else rng.randint(4,7)
                bh, shape = bw+rng.randint(-2,2), 1 if mode == 3 else rng.choice([2,3])
            elif mode == 4:
                bw, bh, shape = rng.randint(5,10), rng.randint(5,10), 0
            elif mode == 6:
                bw = rng.randint(6,11) if size_pass == 0 else rng.randint(4,7)
                bh, shape = bw+rng.randint(-1,1), 5
            else:
                bw, bh, shape = rng.randint(5,12), rng.randint(4,10), rng.randrange(5)
            place(make(rng.randint(2,w-bw-2), rng.randint(2,h-bh-2), bw, bh, shape))

    rocks = {cell for o in obstacles for cell in rock_cells(o)}
    resources = []

    def protected(x, y):
        # Covers initial track/spawns and station for every supported crew size.
        return any(s['x'] <= x < s['x']+s['width'] and s['y'] <= y < s['y']+s['height'] for s in safe)

    def resource(tx, ty, kind):
        candidates = []
        for x in range(2,w-2):
            for y in range(2,h-2):
                if protected(x,y):
                    continue
                # One open ring around the node and two free cells between nodes.
                # These local authoring rules do not trace or reserve a rail path.
                if any((x+dx,y+dy) in rocks for dx in range(-1,2) for dy in range(-1,2)):
                    continue
                if any(max(abs(x-r['x']),abs(y-r['y'])) < 3 for r in resources):
                    continue
                candidates.append((x,y))
        if not candidates:
            raise ValueError('자원 배치를 위한 열린 공간이 부족합니다.')
        rng.shuffle(candidates)
        x,y = min(candidates, key=lambda p: abs(p[0]-tx)+abs(p[1]-ty))
        resources.append(dict(x=x,y=y,kind=kind))

    resource(7,16,1)
    resource(9,7,2)
    for band, x in enumerate(range(16,dest['x']-3,10)):
        # Different supplies pull attention toward different sides of each island.
        if plan is not None:
            supply = plan[3]
            # Four local resource arrangements create different supply decisions.
            # Each band still has both materials and no node marks a rail route.
            ys = [(0.80,0.23,0.58,0.40), (0.72,0.31,0.42,0.63),
                  (0.87,0.16,0.65,0.35), (0.64,0.39,0.83,0.19)][supply]
            swap = (band + number) % 2
            for j,(fraction,kind) in enumerate(zip(ys,(1+swap,2-swap,1,2))):
                resource(x+rng.randint(-3,3), h*(fraction+rng.uniform(-.06,.06)), kind)
            continue
        upper, lower = h*rng.uniform(.65,.85), h*rng.uniform(.15,.35)
        resource(x, upper, 1 if (band+mode) % 2 == 0 else 2)
        resource(x+rng.randint(-3,3), lower, 2 if (band+mode) % 2 == 0 else 1)
        resource(x+3, h*rng.uniform(.4,.65), 1)
        resource(x-2, h*rng.uniform(.3,.6), 2)
    return dict(stage, terrainStyle=plan[0] if plan else STYLES[mode], obstacles=obstacles, resources=resources)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='Write stage content, without executing the game.')
    parser.add_argument('--from-stage', type=int, choices=range(1,61), default=11)
    args = parser.parse_args()
    stages = json.loads(DATA.read_text(encoding='utf-8'))['stages']
    # Preserve the accepted opening stages unless explicitly selected for authoring.
    authored = [s if i+1 < args.from_stage else author(s,i+1) for i,s in enumerate(stages)]
    DATA.write_text('{\n  "stages": [\n' + ',\n'.join(
        '    '+json.dumps(s,ensure_ascii=False,separators=(',',':')) for s in authored) +
        '\n  ]\n}\n',encoding='utf-8')
    print(f'Authored fixed obstacles and resources for stages {args.from_stage}-60.')
