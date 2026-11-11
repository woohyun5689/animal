"""Author departure/arrival compositions without tracing or testing rail routes.

This one-time content migration retains every resource coordinate and kind. It
removes whole obstacle groups, never carves a path through them, and saves fixed
coordinates. Versioned stages are left alone on subsequent runs. No simulation,
pathfinding, Unity, or gameplay validation is invoked.
"""
import json
from pathlib import Path

from render_terrain import rock_cells

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / 'Assets/RailwayAnimals/Resources/CampaignStages.json'
VERSION = 1

# Stage, composition name, departure anchor, arrival anchor, open-land treatment.
# Anchors locate stations, not bends or waypoints. An east-facing departure and
# the last two eastbound station segments remain the same in every composition.
PLANS = [
    (2, '숲문 양쪽 선택', (.09, .50), (.86, .29), 'mixed'),
    (3, '북쪽 출발 · 남쪽 도착', (.08, .80), (.87, .22), 'south'),
    (4, '서쪽으로 돌아오는 언덕', (.68, .22), (.17, .77), 'islands'),
    (5, '가운데를 오르는 숲길', (.30, .20), (.56, .78), 'center'),
    (6, '쌍봉 안쪽과 바깥쪽', (.07, .50), (.89, .69), 'mixed'),
    (7, '북쪽에서 남서쪽으로', (.72, .77), (.18, .22), 'west'),
    (8, '외곽에서 안쪽 숲으로', (.06, .22), (.52, .72), 'center'),
    (9, '남동쪽 출발 · 서쪽 고개', (.69, .20), (.20, .78), 'islands'),
    (10, '안쪽 언덕에서 남동쪽 역으로', (.31, .73), (.89, .20), 'south'),
    (11, '높은 출발 · 낮은 동쪽 역', (.08, .80), (.89, .21), 'mixed'),
    (12, '남쪽 출발 · 중앙 골짜기', (.13, .20), (.53, .75), 'center'),
    (13, '동쪽에서 서쪽으로 되돌기', (.73, .46), (.16, .69), 'west'),
    (14, '남쪽에서 북쪽 언덕으로', (.38, .19), (.62, .82), 'islands'),
    (15, '동쪽 외곽에서 바위 안뜰로', (.74, .76), (.39, .28), 'center'),
    (16, '높은 외곽과 낮은 능선', (.07, .76), (.89, .26), 'north'),
    (17, '중앙에서 북동쪽 봉우리로', (.30, .24), (.89, .80), 'east'),
    (18, '북동쪽에서 남서쪽 안개숲', (.75, .76), (.17, .21), 'islands'),
    (19, '중앙을 내려오는 두 숲', (.36, .80), (.60, .20), 'south'),
    (20, '서쪽 외곽에서 안쪽 역으로', (.07, .25), (.61, .69), 'center'),
    (21, '동쪽 출발 · 북서쪽 역', (.74, .21), (.16, .82), 'north'),
    (22, '남쪽에서 북쪽 바위 사이로', (.33, .18), (.56, .82), 'mixed'),
    (23, '북서쪽 절벽에서 중앙으로', (.08, .80), (.59, .33), 'center'),
    (24, '동쪽 능선을 감싸 서쪽으로', (.76, .75), (.18, .25), 'islands'),
    (25, '안쪽에서 남동쪽 바위 계단', (.31, .73), (.88, .20), 'south'),
    (26, '동쪽에서 낮은 서쪽 고개로', (.74, .55), (.16, .23), 'west'),
    (27, '북쪽에서 큰바위 남쪽으로', (.34, .82), (.56, .18), 'mixed'),
    (28, '남서쪽 외곽에서 안쪽 절벽', (.06, .21), (.63, .72), 'center'),
    (29, '안쪽 고개에서 북동쪽 역', (.26, .26), (.89, .81), 'east'),
    (30, '북동쪽에서 남서쪽 언덕', (.76, .80), (.17, .21), 'islands'),
    (31, '북쪽 출발 · 남쪽 외곽 도착', (.07, .81), (.88, .18), 'south'),
    (32, '동쪽 외곽에서 숲속 안마당', (.76, .27), (.38, .71), 'center'),
    (33, '가운데를 오르는 큰 숲', (.29, .18), (.55, .83), 'mixed'),
    (34, '동쪽 언덕에서 서쪽으로', (.75, .72), (.16, .25), 'west'),
    (35, '중앙 숲에서 북동쪽 가장자리', (.28, .31), (.89, .83), 'east'),
    (36, '북쪽 능선에서 남쪽 역으로', (.35, .82), (.60, .19), 'islands'),
    (37, '서쪽 출발 · 안쪽 숲굽이', (.06, .76), (.61, .26), 'center'),
    (38, '동쪽 낮은 땅에서 서쪽 높은 땅', (.75, .21), (.17, .81), 'north'),
    (39, '숲 안쪽에서 남동쪽 외곽', (.29, .72), (.88, .19), 'south'),
    (40, '남쪽에서 북쪽 숲으로', (.34, .18), (.64, .82), 'mixed'),
    (41, '북동쪽 출발 · 남서쪽 산입구', (.76, .81), (.17, .20), 'islands'),
    (42, '북쪽에서 이중 협곡 안으로', (.13, .82), (.58, .26), 'center'),
    (43, '동쪽에서 서쪽 산등성이로', (.77, .38), (.16, .78), 'north'),
    (44, '안쪽 능선에서 남동쪽 역', (.31, .74), (.89, .20), 'east'),
    (45, '남쪽에서 높은 북쪽 산으로', (.33, .18), (.61, .83), 'mixed'),
    (46, '동쪽 산맥에서 서쪽으로', (.76, .80), (.17, .25), 'west'),
    (47, '남동쪽 외곽에서 암벽 안으로', (.76, .22), (.39, .76), 'center'),
    (48, '북서쪽에서 남동쪽 봉우리', (.07, .81), (.88, .20), 'islands'),
    (49, '가운데에서 남쪽 절벽 아래로', (.33, .81), (.59, .18), 'south'),
    (50, '남서쪽에서 북동쪽 산맥', (.07, .20), (.89, .83), 'mixed'),
    (51, '동쪽 출발 · 서쪽 숲의 입구', (.76, .26), (.17, .77), 'west'),
    (52, '높은 중앙에서 남쪽 외곽으로', (.35, .82), (.69, .18), 'islands'),
    (53, '북서쪽 외곽에서 숲 안으로', (.07, .80), (.60, .29), 'center'),
    (54, '남쪽에서 북쪽 협곡의 역', (.34, .18), (.58, .83), 'mixed'),
    (55, '동쪽 봉우리에서 남서쪽 역', (.77, .79), (.17, .22), 'south'),
    (56, '안쪽에서 북동쪽 바깥으로', (.28, .27), (.89, .83), 'east'),
    (57, '동쪽 낮은 능선에서 북서쪽', (.77, .22), (.17, .81), 'north'),
    (58, '북쪽에서 남쪽 세 겹의 산', (.34, .83), (.62, .18), 'islands'),
    (59, '남동쪽에서 안쪽 고개로', (.77, .24), (.36, .75), 'center'),
    (60, '북동쪽에서 남서쪽 마지막 역', (.77, .82), (.17, .19), 'mixed'),
]


def inside(cell, box):
    return box[0] <= cell[0] <= box[2] and box[1] <= cell[1] <= box[3]


def overlaps(a, b):
    return not (a[2] < b[0] or b[2] < a[0] or a[3] < b[1] or b[3] < a[1])


def open_ground(stage, treatment, number):
    """Keep landmarks; remove filler as whole objects, with no rail-path input."""
    w, h = stage['width'], stage['height']
    groups = [(o, set(rock_cells(o))) for o in stage['obstacles']]
    minimum = 9 if number < 11 else 18
    groups = [(o, cells) for o, cells in groups if len(cells) >= minimum]
    if treatment == 'islands':
        groups = sorted(groups, key=lambda item: len(item[1]), reverse=True)[:6 + (number-2)//15]
    else:
        largest = max((len(cells) for _, cells in groups), default=0)
        retained = []
        for obstacle, cells in groups:
            cx = (obstacle['x'] + obstacle['width']/2)/w
            cy = (obstacle['y'] + obstacle['height']/2)/h
            in_open_area = (
                treatment == 'center' and .32 < cx < .67 and .33 < cy < .68 or
                treatment == 'north' and cy > .64 or
                treatment == 'south' and cy < .36 or
                treatment == 'west' and cx < .35 or
                treatment == 'east' and cx > .66)
            # Major masses remain meaningful; broad clearings remove the small
            # surrounding groups that previously made every choice a short weave.
            if in_open_area and len(cells) < largest * .58:
                continue
            retained.append((obstacle, cells))
        groups = retained
    return groups


def endpoint_candidates(stage, groups, anchor, departure):
    w, h = stage['width'], stage['height']
    target = (round(anchor[0]*(w-1)), round(anchor[1]*(h-1)))
    resources = [(r['x'], r['y'], r['kind']) for r in stage['resources']]
    occupants = {}
    for index, (_, cells) in enumerate(groups):
        for cell in cells:
            occupants.setdefault(cell, set()).add(index)
    result = []
    # A complete small clearing supports the eight initial rails/four animals,
    # or the station's approach/platform/artwork. Neither clearing extends along
    # the eventual journey. Resources are never moved to make an endpoint fit.
    for x in range(3 if departure else 4, w-(11 if departure else 5)):
        for y in range(4, h-5):
            if abs(x-target[0]) > max(7, w*.18) or abs(y-target[1]) > max(5, h*.18):
                continue
            box = (x-1, y-3, x+9, y+2) if departure else (x-3, y-2, x+4, y+4)
            if any(inside((rx, ry), box) for rx, ry, _ in resources):
                continue
            removed = set()
            for px in range(box[0], box[2]+1):
                for py in range(box[1], box[3]+1):
                    removed.update(occupants.get((px, py), ()))
            area = sum(len(groups[i][1]) for i in removed)
            score = 4*(abs(x-target[0]) + abs(y-target[1])) + area*.24
            if departure:
                # Prefer nearby first hauling trips for both materials. This is
                # only local placement, not a route or time-to-complete estimate.
                for kind in (1, 2):
                    score += .8*min(abs(rx-(x+3))+abs(ry-(y-1))
                                    for rx, ry, material in resources if material == kind)
            result.append((score, x, y, box, removed))
    return sorted(result, key=lambda entry: entry[:3])[:100]


def compose(stage, number, name, start_anchor, end_anchor, treatment):
    if stage.get('journeyLayoutVersion', 0) >= VERSION:
        return stage
    groups = open_ground(stage, treatment, number)
    departures = endpoint_candidates(stage, groups, start_anchor, True)
    arrivals = endpoint_candidates(stage, groups, end_anchor, False)
    choices = []
    for start in departures:
        for end in arrivals:
            if overlaps(start[3], end[3]):
                continue
            # Preserve the authored large-scale direction and a useful separation
            # without tracing a route or prescribing how to go around the rocks.
            if abs(end[1]-2-(start[1]+7)) + abs(end[2]-start[2]) < stage['width']*.40:
                continue
            if any(abs(b-a) > .18 and (b-a)*(q-p) <= 0
                   for a, b, p, q in zip(start_anchor, end_anchor, start[1:3], end[1:3])):
                continue
            choices.append((start[0]+end[0], start, end))
    if not choices:
        raise ValueError(f'{number}단계: 자원을 보존할 출발/역 공간을 다시 지정하세요.')
    _, start, end = min(choices, key=lambda entry: entry[0])
    removed = start[4] | end[4]
    obstacles = [obstacle for i, (obstacle, _) in enumerate(groups) if i not in removed]
    return dict(stage, start=dict(x=start[1], y=start[2]),
                destination=dict(x=end[1], y=end[2]), obstacles=obstacles,
                terrainStyle=name, journeyLayoutVersion=VERSION)


if __name__ == '__main__':
    stages = json.loads(DATA.read_text(encoding='utf-8'))['stages']
    for number, name, departure, arrival, treatment in PLANS:
        stages[number-1] = compose(stages[number-1], number, name, departure, arrival, treatment)
    DATA.write_text('{\n  "stages": [\n' + ',\n'.join(
        '    '+json.dumps(stage, ensure_ascii=False, separators=(',', ':')) for stage in stages) +
        '\n  ]\n}\n', encoding='utf-8')
    print('Saved fixed journey endpoints and whole obstacle groups; no game or route solver was run.')
