"""Draw one proposed route on every saved stage, without executing the game.

This is an illustration authoring tool, not a gameplay or reachability test.
Routes express a preference for short, simple rail plans with some separation
from rocks. It reads terrain; it never writes CampaignStages or game sources.
Animal work, progression, resource quantities and incident timing are not run.
"""
import argparse
from collections import defaultdict
import heapq
import itertools
import json
from pathlib import Path
import re
import zipfile

from PIL import Image, ImageDraw
from render_terrain import BG, MUTED, OUT, STAGES, card, font, header, rock_cells

DIRECTIONS = ((1, 0), (0, 1), (-1, 0), (0, -1))
FOLDER = OUT / 'expected-routes'


def expand(corners):
    cells = [tuple(corners[0])]
    for tx, ty in corners[1:]:
        x, y = cells[-1]
        dx, dy = (tx > x) - (tx < x), (ty > y) - (ty < y)
        if dx and dy:
            raise ValueError('Illustrated rail segments must be orthogonal.')
        while (x, y) != (tx, ty):
            x, y = x + dx, y + dy
            cells.append((x, y))
    return cells


def corners(cells):
    result = [cells[0]]
    previous = None
    for a, b in zip(cells, cells[1:]):
        direction = b[0] - a[0], b[1] - a[1]
        if previous is not None and direction != previous:
            result.append(a)
        previous = direction
    result.append(cells[-1])
    return result


def propose_route(stage, number, omitted_passage=()):
    start = stage.get('start', {'x': 4, 'y': 12})
    sx, sy = start['x'], start['y']
    ex, ey = stage['destination']['x'], stage['destination']['y']
    tip = sx + 7, sy
    if number == 1:
        return expand([tip, (ex, ey)])
    if number == 34:
        # Retain the left-gap route explained in the preceding conversation.
        return expand([tip, (64, 30), (16, 30), (16, 15), (10, 15), (10, 11), (ex, ey)])

    rocks = {cell for obstacle in stage['obstacles'] for cell in rock_cells(obstacle)}
    occupied = rocks | {(r['x'], r['y']) for r in stage['resources']}
    occupied.update(omitted_passage)
    occupied.update((sx + i, sy) for i in range(7))
    occupied.update((x, ey + 1) for x in range(ex - 1, ex + 3))
    approach = {(ex - 2, ey), (ex - 1, ey), (ex, ey)}
    # All edge costs are authoring preferences, not simulated game balance.
    proximity = defaultdict(int)
    for x, y in rocks:
        for dx, dy in DIRECTIONS:
            proximity[x + dx, y + dy] = 24
    serial = itertools.count()
    initial = (*tip, 0)
    costs = {initial: 0}
    previous = {}
    pending = [(0, 0, next(serial), initial)]
    while pending:
        _, cost, _, current = heapq.heappop(pending)
        if cost != costs.get(current):
            continue
        x, y, facing = current
        if (x, y) == (ex, ey):
            route = []
            while current is not None:
                route.append(current[:2])
                current = previous.get(current)
            return list(reversed(route))
        for direction, (dx, dy) in enumerate(DIRECTIONS):
            if direction == (facing + 2) % 4:
                continue
            nx, ny = x + dx, y + dy
            target = nx, ny
            if not (0 <= nx < stage['width'] and 0 <= ny < stage['height']) or target in occupied:
                continue
            if (x, y) in approach and direction != 0:
                continue
            if target in approach and target != (ex - 2, ey) and direction != 0:
                continue
            next_state = nx, ny, direction
            next_cost = cost + 100 + (180 if direction != facing else 0) + proximity[target]
            if next_cost >= costs.get(next_state, float('inf')):
                continue
            costs[next_state] = next_cost
            previous[next_state] = current
            heuristic = (abs(ex - nx) + abs(ey - ny)) * 100
            heapq.heappush(pending, (next_cost + heuristic, next_cost, next(serial), next_state))
    raise ValueError(f'Stage {number}: no illustrative route could be drawn with these preferences.')


def alternate_route(stage, number, route):
    """Illustrate another local passage, without adding anything to game data.

    Temporarily omit one open interval between rocks from the drawing search.
    The selected example therefore passes a different side or opening, rather
    than merely moving the same line one cell over. The interval stays OPEN in
    both the saved map and the illustration. This does not simulate gameplay.
    """
    rocks = {p for o in stage['obstacles'] for p in rock_cells(o)}
    occupied = rocks | {(r['x'],r['y']) for r in stage['resources']}
    candidates = {}
    for index in range(max(3,len(route)//5), min(len(route)-3,len(route)*4//5)):
        x,y = route[index]
        px,py = route[index-1]
        axis = 0 if y != py else 1
        coordinate = x if axis == 0 else y
        limit = stage['width'] if axis == 0 else stage['height']
        def cell(value): return (value,y) if axis == 0 else (x,value)
        first = last = coordinate
        while first > 0 and cell(first-1) not in occupied: first -= 1
        while last < limit-1 and cell(last+1) not in occupied: last += 1
        if last-first+1 > max(12,limit//3): continue
        ends = int(cell(first-1) in rocks) + int(cell(last+1) in rocks)
        if ends == 0: continue
        gate = frozenset(cell(v) for v in range(first,last+1))
        if route[0] in gate or route[-1] in gate: continue
        priority = (-ends, abs(index/len(route)-.5), len(gate))
        if gate not in candidates or priority < candidates[gate]: candidates[gate] = priority
    choices = []
    near = {(x+dx,y+dy) for x,y in route for dx in range(-2,3) for dy in range(-2,3)}
    for gate,_ in sorted(candidates.items(),key=lambda item:item[1])[:24]:
        try: other = propose_route(stage,number,gate)
        except ValueError: continue
        different = sum(p not in near for p in other)
        if different < max(6,len(route)//8): continue
        if any(x < 2 or y < 2 or x >= stage['width']-2 or y >= stage['height']-2 for x,y in other): continue
        choices.append((len(other)+max(0,len(other)-len(route))*2-different*.12,other))
    if not choices: return None
    return min(choices,key=lambda item:item[0])[1]


def gallery_data(routes, stages=STAGES):
    data = []
    for stage, route in zip(stages, routes):
        rows = defaultdict(list)
        for x, y in {cell for o in stage['obstacles'] for cell in rock_cells(o)}:
            rows[y].append(x)
        spans = []
        for y in sorted(rows):
            xs = sorted(rows[y])
            first = last = xs[0]
            for x in xs[1:]:
                if x > last + 1:
                    spans.append([first, y, last - first + 1])
                    first = x
                last = x
            spans.append([first, y, last - first + 1])
        start = stage.get('start', {'x': 4, 'y': 12})
        data.append(dict(title=stage['title'], style=stage.get('terrainStyle', ''),
                         w=stage['width'], h=stage['height'], start=[start['x'], start['y']],
                         end=[stage['destination']['x'], stage['destination']['y']],
                         rocks=spans, nodes=[[r['x'], r['y'], r['kind']] for r in stage['resources']],
                         route=corners(route), newRails=len(route)-1))
    return data


def render_images(routes, alternatives=None):
    alternatives = alternatives or {}
    FOLDER.mkdir(parents=True, exist_ok=True)
    images = []
    for index, (stage, route) in enumerate(zip(STAGES, routes)):
        height = round(1320 * stage['height'] / stage['width']) + 360
        image = Image.new('RGB', (1440, height), BG)
        draw = ImageDraw.Draw(image)
        header(draw, f'예상 경로  /  {index+1:02d}단계', expected=True)
        card(image, (40, 185, 1400, height-70), index, route=route, alternate=alternatives.get(index))
        counts = f'A {len(route)-1}칸'
        if index in alternatives: counts += f' / B {len(alternatives[index])-1}칸'
        draw.text((42, height-45), f'표시한 새 선로 {counts} · 지형 기준 예시 · 실제 플레이 검증 미수행', font=font(20), fill=MUTED)
        path = FOLDER / f'stage-{index+1:02d}.png'
        image.save(path)
        images.append(path)
    for chapter in range(6):
        start = chapter * 10
        image = Image.new('RGB', (1800, 2250), BG)
        draw = ImageDraw.Draw(image)
        header(draw, f'예상 경로  /  {start+1:02d}–{start+10:02d}단계', expected=True)
        for i in range(10):
            x, y = 40 + (i % 2) * 880, 185 + (i // 2) * 398
            card(image, (x, y, x+860, y+380), start+i, route=routes[start+i], alternate=alternatives.get(start+i))
        draw.text((42, 2200), '분홍색 선과 화살표: 예상 동선 · 지형 기준 예시 · 실제 플레이 검증 미수행', font=font(19), fill=MUTED)
        image.save(FOLDER / f'routes-{start+1:02d}-{start+10:02d}.png')
    image = Image.new('RGB', (3000, 3650), BG)
    draw = ImageDraw.Draw(image)
    header(draw, '예상 경로  /  전체 60단계', expected=True)
    for i, route in enumerate(routes):
        x, y = 30 + (i % 6) * 495, 185 + (i // 6) * 340
        card(image, (x, y, x+475, y+322), i, compact=True, route=route, alternate=alternatives.get(i))
    draw.text((42, 3600), '현재 맵에 예상 동선을 덧그린 도면 · 실제 플레이 검증 미수행', font=font(20), fill=MUTED)
    overview = FOLDER / 'routes-all-60.png'
    image.save(overview)
    with zipfile.ZipFile(OUT / 'terrain-expected-routes-60.zip', 'w', zipfile.ZIP_DEFLATED) as archive:
        for path in images:
            archive.write(path, path.name)
        archive.write(overview, overview.name)


def add_comparison(before, routes, data, alternatives=None):
    alternatives = alternatives or {}
    changed=[i for i,(old,new) in enumerate(zip(before,STAGES)) if old!=new]
    old_routes=[propose_route(stage,i+1) for i,stage in enumerate(before)]
    old_data=gallery_data(old_routes,before)
    for i in changed:
        data[i]['before']=old_data[i]
    selected=[5,15,22,31,47,58]
    image=Image.new('RGB',(1800,2870),BG)
    draw=ImageDraw.Draw(image)
    header(draw,'지정 스테이지 재설계  /  수정 전과 후',expected=True)
    draw.text((58,180),'수정 전',font=font(24,True),fill=MUTED)
    draw.text((938,180),'수정 후',font=font(24,True),fill=MUTED)
    for row,number in enumerate(selected):
        i=number-1
        y=230+row*430
        card(image,(40,y,900,y+380),i,stage=before[i],route=old_routes[i])
        card(image,(920,y,1780,y+380),i,route=routes[i],alternate=alternatives.get(i))
        draw.text((58,y+386),f'표시한 새 선로 {len(old_routes[i])-1}칸',font=font(20),fill=MUTED)
        draw.text((938,y+386),f'표시한 새 선로 {len(routes[i])-1}칸',font=font(20),fill=MUTED)
    draw.text((42,2820),'같은 경로 선택 기준으로 그린 지형 도면 · 실제 플레이 난이도는 미검증',font=font(20),fill=MUTED)
    image.save(OUT/'rebuild-selected-comparison.png')
    rows=(len(changed)+2)//3
    image=Image.new('RGB',(2160,230+rows*420),BG)
    draw=ImageDraw.Draw(image)
    header(draw,f'재설계한 {len(changed)}단계  /  예상 경로',expected=True)
    for position,i in enumerate(changed):
        x,y=30+(position%3)*710,185+(position//3)*420
        card(image,(x,y,x+690,y+402),i,compact=True,route=routes[i],alternate=alternatives.get(i))
    draw.text((42,190+rows*420),'현재 지형 기준 예상 동선 · 테스트·실제 플레이·빌드 미수행',font=font(20),fill=MUTED)
    image.save(OUT/'routes-rebuilt-27.png')
    print('Rebuilt-stage route lengths (before -> after): '+', '.join(
        f'{i+1}: {len(old_routes[i])-1}->{len(routes[i])-1}' for i in changed))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--gallery', type=Path, help='Update only the embedded map data in the existing inline gallery.')
    parser.add_argument('--compare-with',type=Path,help='Earlier terrain JSON for optional comparison images and gallery data.')
    args = parser.parse_args()
    routes = [propose_route(stage, i+1) for i, stage in enumerate(STAGES)]
    data = gallery_data(routes)
    alternatives = {}
    for i,stage in enumerate(STAGES):
        if stage.get('journeyLayoutVersion',0) != 4: continue
        other = alternate_route(stage,i+1,routes[i])
        if other:
            alternatives[i] = other
            data[i]['alternate'] = corners(other)
            data[i]['alternateRails'] = len(other)-1
    render_images(routes,alternatives)
    if args.compare_with:
        before=json.loads(args.compare_with.read_text(encoding='utf-8'))['stages']
        add_comparison(before,routes,data,alternatives)
    (OUT / 'expected-routes.json').write_text(json.dumps(data, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    if args.gallery:
        html = args.gallery.read_text(encoding='utf-8')
        pattern = re.compile(r'(<script id="railway-map-data" type="application/json">)(.*?)(</script>)', re.S)
        embedded = json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c')
        html, count = pattern.subn(lambda m: m[1]+'\n'+embedded+'\n'+m[3], html)
        if count != 1:
            raise ValueError('Expected one existing embedded map data block.')
        args.gallery.write_text(html, encoding='utf-8')
    print(f'Drew {len(routes)} expected routes: 60 individual PNGs, six chapter sheets, an overview and a ZIP.')
    print(f'Drew another local route choice on {len(alternatives)} rebuilt stages.')
    print('New-rail cells shown: ' + ', '.join(f'{i+1}:{len(r)-1}' for i, r in enumerate(routes)))


if __name__ == '__main__':
    main()
