"""Write individually composed finite landmarks for stages 6-59.

The six values of a landmark describe its center, bounds, shape and rotation;
they are not rail waypoints. Placement uses only local occupied cells, fixed
resources, endpoint clearings and object spacing. It does not run a route
solver, simulation, Unity, or gameplay tests. Saved coordinates are the game
content, so retrying a stage never draws a new layout.
"""
import argparse
from collections import Counter
import json
import math
from pathlib import Path

from render_terrain import rock_cells

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / 'Assets/RailwayAnimals/Resources/CampaignStages.json'
VERSION = 2

# One composition per stage. Positions and sizes are fractions of the map.
# Shapes: solid, elbow, T, cross, diagonal, diamond. No filler pass follows.
# The first two masses carry the main decision; later masses give that decision
# a different approach or exit, rather than covering every remaining clearing.
PLANS = {
    6: ('비대칭 쌍봉과 넓은 남쪽', [
        (.43,.65,.26,.49,0,0), (.74,.40,.28,.42,1,2), (.24,.24,.16,.19,5,0), (.84,.81,.12,.16,0,0)]),
    7: ('엇갈린 가로 능선', [
        (.52,.56,.39,.18,0,0), (.39,.27,.37,.17,0,0), (.72,.83,.24,.16,5,0), (.20,.71,.15,.25,1,1)]),
    8: ('큰 마름모의 안팎', [
        (.42,.48,.34,.54,5,0), (.73,.75,.23,.26,1,2), (.17,.79,.18,.18,0,0), (.80,.27,.17,.25,4,1)]),
    9: ('높이가 다른 두 고개', [
        (.46,.62,.20,.52,0,0), (.68,.35,.23,.33,4,0), (.19,.38,.19,.25,1,1)]),
    10: ('긴 사면과 열린 중앙', [
        (.60,.53,.38,.44,4,1), (.21,.33,.18,.30,1,0), (.81,.77,.20,.20,0,0), (.41,.86,.20,.14,5,0)]),
    11: ('초입 암반과 후반 갈림돌', [
        (.54,.75,.37,.22,0,0), (.68,.33,.24,.34,2,2), (.23,.48,.20,.19,0,0), (.21,.22,.17,.20,5,0)]),
    12: ('골짜기 앞 세 암반', [
        (.36,.49,.23,.37,1,0), (.69,.44,.25,.30,0,0), (.37,.82,.22,.19,5,0), (.84,.77,.17,.22,4,1)]),
    13: ('긴 세로 절벽의 양끝', [
        (.44,.52,.19,.65,0,0), (.74,.73,.23,.24,1,3), (.23,.18,.24,.16,0,0), (.77,.24,.15,.22,5,0)]),
    14: ('두 층의 비대칭 사면', [
        (.46,.56,.43,.23,4,0), (.72,.79,.26,.22,4,1), (.24,.77,.20,.28,1,2), (.76,.29,.16,.24,5,0)]),
    15: ('안뜰을 향한 열린 꺾임', [
        (.70,.60,.29,.46,1,2), (.32,.33,.30,.41,0,0), (.38,.81,.29,.17,2,2), (.84,.25,.15,.23,4,1)]),
    16: ('넓은 중앙과 분리된 외곽', [
        (.34,.65,.29,.28,2,0), (.66,.30,.35,.19,0,0), (.77,.75,.24,.25,1,3), (.21,.22,.19,.21,5,0)]),
    17: ('큰 중심봉과 동쪽 능선', [
        (.51,.53,.32,.47,5,0), (.79,.49,.17,.52,0,0), (.31,.82,.33,.15,0,0), (.18,.46,.16,.28,1,1)]),
    18: ('큰 굽이와 떨어진 바위섬', [
        (.45,.48,.36,.47,1,0), (.75,.59,.22,.31,0,0), (.27,.83,.26,.15,4,0), (.78,.19,.18,.18,5,0)]),
    19: ('상하가 어긋난 삼봉', [
        (.42,.52,.28,.25,4,0), (.70,.67,.23,.26,0,0), (.34,.24,.30,.23,2,2), (.15,.73,.16,.28,1,2)]),
    20: ('갈림돌 사이의 넓은 마당', [
        (.32,.43,.26,.43,5,0), (.74,.47,.29,.40,1,3), (.50,.84,.30,.15,0,0), (.60,.18,.23,.18,5,0)]),
    21: ('긴 북벽과 남쪽 두 바위', [
        (.55,.72,.43,.21,0,0), (.39,.33,.22,.35,1,0), (.74,.32,.23,.24,4,1), (.18,.55,.18,.19,2,2)]),
    22: ('양옆 산괴와 중앙 갈림돌', [
        (.32,.70,.28,.38,0,0), (.70,.59,.27,.43,1,3), (.47,.37,.19,.23,5,0), (.83,.24,.18,.20,4,0)]),
    23: ('안쪽 절벽의 두 접근면', [
        (.48,.62,.35,.26,2,0), (.26,.40,.17,.40,0,0), (.76,.43,.20,.44,1,2), (.53,.17,.30,.16,4,0)]),
    24: ('방향이 다른 세 사면', [
        (.40,.60,.31,.40,4,0), (.68,.43,.29,.34,4,1), (.22,.31,.20,.30,4,1), (.70,.82,.22,.15,5,0)]),
    25: ('초입 단층과 후반 공터', [
        (.45,.64,.32,.27,1,2), (.72,.48,.22,.31,0,0), (.20,.35,.15,.37,0,0), (.50,.19,.25,.15,5,0)]),
    26: ('열린 두 갈고리', [
        (.38,.63,.29,.41,1,1), (.70,.38,.29,.39,1,3), (.70,.84,.25,.13,4,0), (.21,.21,.18,.19,5,0)]),
    27: ('넓은 중심 암반의 양옆', [
        (.48,.51,.35,.36,0,0), (.78,.29,.25,.22,2,0), (.21,.33,.18,.25,5,0), (.75,.81,.28,.14,0,0)]),
    28: ('세 방향으로 열린 바위마당', [
        (.32,.56,.19,.43,0,0), (.61,.78,.34,.19,2,0), (.76,.39,.28,.33,1,3), (.47,.22,.29,.17,0,0), (.18,.82,.16,.18,5,0)]),
    29: ('비대칭 삼각 산괴', [
        (.48,.45,.25,.44,1,1), (.69,.73,.27,.31,0,0), (.29,.76,.23,.25,2,2), (.82,.25,.17,.22,5,0)]),
    30: ('큰 사면과 낮은 긴 턱', [
        (.55,.65,.36,.40,4,0), (.38,.28,.39,.17,0,0), (.79,.31,.22,.25,1,3), (.19,.70,.15,.26,5,0)]),
    31: ('북쪽 대암반과 남쪽 선택', [
        (.39,.69,.36,.39,0,0), (.73,.50,.25,.34,1,2), (.29,.24,.27,.18,4,1), (.78,.23,.16,.20,5,0)]),
    32: ('안뜰 앞 엇갈린 암벽', [
        (.69,.39,.28,.39,1,1), (.75,.74,.26,.25,0,0), (.35,.25,.23,.30,2,3), (.30,.82,.25,.16,0,0), (.18,.49,.16,.20,5,0)]),
    33: ('작은 군도와 한쪽 큰 섬', [
        (.70,.42,.34,.46,1,3), (.40,.60,.25,.21,0,0), (.24,.77,.20,.26,5,0), (.20,.38,.17,.21,5,0), (.74,.82,.18,.19,4,0)]),
    34: ('높낮이가 다른 세 능선', [
        (.57,.73,.42,.19,0,0), (.43,.44,.36,.21,4,1), (.63,.20,.36,.15,0,0), (.20,.56,.17,.31,1,0), (.84,.46,.14,.24,5,0)]),
    35: ('중심봉 둘레와 열린 동쪽', [
        (.47,.54,.28,.39,5,0), (.42,.25,.39,.19,1,3), (.73,.71,.24,.27,4,0), (.20,.77,.19,.20,2,1)]),
    36: ('갈라진 두 산괴의 앞뒤', [
        (.43,.69,.35,.21,0,0), (.57,.40,.27,.36,5,0), (.25,.44,.18,.33,1,0), (.79,.46,.17,.32,1,2), (.76,.83,.20,.18,5,0)]),
    37: ('서쪽 절벽과 남쪽 큰 굽이', [
        (.36,.65,.28,.49,0,0), (.64,.31,.37,.27,1,3), (.80,.74,.24,.23,4,1), (.20,.21,.18,.18,5,0)]),
    38: ('엇갈린 세 마름모', [
        (.53,.68,.30,.36,5,0), (.76,.35,.26,.39,5,0), (.31,.37,.25,.31,5,0), (.22,.80,.23,.14,0,0), (.83,.78,.14,.22,1,1)]),
    39: ('안쪽 갈림과 바깥 사면', [
        (.50,.53,.29,.38,2,3), (.73,.36,.29,.32,4,0), (.24,.40,.20,.36,1,0), (.77,.80,.22,.19,5,0)]),
    40: ('교차 방향의 분리된 사면', [
        (.56,.43,.33,.41,4,0), (.34,.66,.26,.36,4,1), (.78,.73,.23,.29,1,3), (.19,.29,.18,.24,0,0), (.49,.84,.22,.14,5,0)]),
    41: ('중심봉과 두 긴 날개', [
        (.50,.53,.30,.43,5,0), (.54,.81,.40,.15,0,0), (.42,.23,.39,.17,0,0), (.23,.51,.17,.34,1,1), (.79,.47,.17,.38,1,3)]),
    42: ('크기가 다른 이중 협곡', [
        (.37,.39,.33,.44,0,0), (.73,.61,.31,.43,1,2), (.27,.78,.27,.18,2,0), (.77,.23,.22,.23,4,1), (.17,.27,.13,.20,5,0)]),
    43: ('길이가 다른 세 사선', [
        (.58,.55,.37,.47,4,0), (.30,.73,.23,.30,4,1), (.32,.30,.27,.31,4,0), (.82,.28,.17,.23,5,0), (.81,.83,.18,.16,0,0)]),
    44: ('안쪽 갈고리와 바깥 단층', [
        (.73,.69,.29,.35,1,3), (.61,.23,.39,.18,0,0), (.24,.43,.19,.30,5,0), (.50,.79,.18,.22,2,1), (.24,.84,.25,.13,0,0)]),
    45: ('세 높이에서 고르는 큰 암반', [
        (.38,.32,.29,.29,0,0), (.62,.55,.32,.28,1,3), (.39,.80,.35,.20,2,0), (.80,.83,.17,.19,5,0), (.18,.62,.16,.25,4,0), (.83,.24,.17,.23,4,1)]),
    46: ('큰 대각 산맥과 양쪽 섬', [
        (.52,.53,.43,.48,4,0), (.24,.72,.23,.28,5,0), (.73,.24,.24,.28,5,0), (.80,.71,.23,.15,0,0), (.28,.26,.22,.15,1,3)]),
    47: ('서로 마주 보는 열린 암벽', [
        (.64,.72,.30,.32,1,0), (.72,.42,.28,.41,1,3), (.22,.27,.21,.22,0,0), (.39,.85,.24,.14,2,2), (.19,.78,.15,.19,5,0)]),
    48: ('큰 섬 둘과 작은 갈림봉', [
        (.36,.60,.28,.44,1,0), (.64,.34,.31,.38,0,0), (.71,.80,.28,.19,0,0), (.84,.56,.15,.22,5,0), (.22,.25,.20,.22,4,1)]),
    49: ('남북으로 어긋난 큰 절벽', [
        (.40,.66,.25,.48,0,0), (.73,.40,.27,.43,4,0), (.29,.22,.29,.17,1,3), (.71,.82,.28,.15,2,0), (.17,.49,.13,.22,5,0)]),
    50: ('양쪽 사면과 가운데 큰 봉우리', [
        (.50,.53,.32,.41,5,0), (.24,.64,.22,.33,4,1), (.77,.40,.25,.39,4,0), (.64,.83,.37,.14,0,0), (.39,.20,.28,.15,2,2), (.18,.23,.14,.19,5,0)]),
    51: ('쌍봉 사이와 서쪽 넓은 땅', [
        (.46,.65,.29,.37,0,0), (.61,.34,.29,.36,5,0), (.78,.72,.21,.28,5,0), (.25,.31,.25,.16,4,1), (.27,.83,.20,.14,1,2)]),
    52: ('두 긴 단층과 엇갈린 사면', [
        (.45,.66,.39,.19,0,0), (.67,.42,.31,.35,4,1), (.29,.34,.27,.34,4,0), (.79,.80,.24,.17,0,0), (.39,.16,.30,.13,2,2), (.16,.71,.16,.24,5,0)]),
    53: ('양쪽 열린 네 갈고리', [
        (.34,.66,.28,.38,1,0), (.71,.68,.29,.34,1,2), (.41,.28,.30,.33,1,1), (.77,.29,.24,.30,1,3), (.17,.38,.14,.23,5,0)]),
    54: ('세 산괴 사이의 넓은 교차점', [
        (.38,.71,.30,.35,0,0), (.72,.44,.31,.35,0,0), (.32,.32,.27,.30,0,0), (.57,.48,.17,.19,2,1), (.82,.79,.17,.21,5,0), (.16,.59,.14,.20,4,0)]),
    55: ('긴 가로봉과 두 세로봉', [
        (.55,.73,.43,.20,0,0), (.31,.43,.19,.40,1,0), (.73,.36,.20,.43,0,0), (.50,.45,.22,.25,5,0), (.22,.81,.19,.18,4,0), (.51,.16,.29,.13,0,0)]),
    56: ('큰 안쪽 암반과 바깥 작은 군도', [
        (.35,.61,.30,.47,0,0), (.69,.42,.31,.36,1,3), (.69,.79,.22,.22,5,0), (.85,.65,.15,.24,4,0), (.48,.21,.26,.16,0,0), (.17,.31,.15,.24,1,1)]),
    57: ('긴 사면을 나누는 두 바위섬', [
        (.55,.63,.40,.37,4,1), (.32,.33,.29,.25,0,0), (.73,.32,.29,.28,1,3), (.26,.78,.26,.15,0,0), (.84,.80,.17,.21,5,0), (.15,.52,.14,.22,2,1)]),
    58: ('세 층의 암반과 넓은 옆 공간', [
        (.53,.72,.37,.20,2,0), (.43,.45,.31,.22,1,0), (.68,.26,.33,.20,0,0), (.78,.58,.20,.29,1,1), (.20,.61,.17,.25,5,0), (.27,.22,.20,.17,4,1)]),
    59: ('서쪽 갈림봉과 동쪽 긴 사면', [
        (.64,.47,.31,.48,4,0), (.32,.62,.28,.34,2,1), (.30,.27,.26,.23,1,0), (.74,.82,.25,.17,5,0), (.18,.82,.17,.18,4,1), (.84,.30,.13,.22,0,0)]),
}


def rectangle(box):
    return {(x, y) for x in range(box[0], box[2]+1) for y in range(box[1], box[3]+1)}


def expand(cells, radius):
    return {(x+dx, y+dy) for x, y in cells
            for dx in range(-radius, radius+1) for dy in range(-radius, radius+1)}


def authored_landmark(stage, spec, index, forbidden, occupied):
    w, h = stage['width'], stage['height']
    cx, cy, fraction_w, fraction_h, shape, rotation = spec
    target_x, target_y = round(cx*(w-1)), round(cy*(h-1))
    desired_w, desired_h = max(5, round(fraction_w*w)), max(5, round(fraction_h*h))
    resources = [(r['x'], r['y']) for r in stage['resources']]
    access_cells = {}
    prior_blocked = Counter()
    for resource_index, (rx, ry) in enumerate(resources):
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            access = (rx+dx, ry+dy)
            access_cells.setdefault(access, []).append(resource_index)
            if access in occupied:
                prior_blocked[resource_index] += 1
    # Adjust an entire solid object around the authored resources, never notch
    # out resource cells or clear a chain of tiles between journey endpoints.
    best = None
    factors = (1, .9, .8, .7, .6) if index < 2 else (1, .8, .6)
    dimensions = sorted({(max(5 if index < 2 else 4, round(desired_w*fw)),
                         max(5 if index < 2 else 4, round(desired_h*fh)))
                        for fw in factors for fh in factors}, reverse=True)
    for bw, bh in dimensions:
        margin_x = math.ceil(w*(.18 if index < 2 else .22))
        margin_y = math.ceil(h*(.20 if index < 2 else .24))
        prototype = dict(x=0, y=0, width=bw, height=bh,
            cornerCut=1 if shape == 0 and min(bw, bh) >= 6 else 0,
            shape=shape, rotation=rotation, thickness=max(2, round(min(bw, bh)*.47)))
        offsets = tuple(rock_cells(prototype))
        for x in range(max(3, target_x-bw//2-margin_x), min(w-3-bw, target_x-bw//2+margin_x)+1):
            for y in range(max(3, target_y-bh//2-margin_y), min(h-3-bh, target_y-bh//2+margin_y)+1):
                if any((x+dx, y+dy) in forbidden for dx, dy in offsets):
                    continue
                displacement = abs(x+(bw-1)/2-target_x) + abs(y+(bh-1)/2-target_y)
                # Keep the first two landmarks substantial. Smaller accents
                # may move less or shrink more to leave breathing room.
                size_weight = 2.4 if index < 2 else 1.2
                score = displacement + size_weight*((desired_w-bw)+(desired_h-bh))
                key = (score, -len(offsets), x, y)
                if best is not None and key >= best[0]:
                    continue
                cells = {(x+dx, y+dy) for dx, dy in offsets}
                added_blocks = Counter(resource_index for cell in cells
                    for resource_index in access_cells.get(cell, ()))
                if any(prior_blocked[resource_index] + count > 2
                       for resource_index, count in added_blocks.items()):
                    continue
                best = (key, dict(prototype, x=x, y=y), cells)
    if best is None:
        raise ValueError(f"{stage['title']}: landmark {index+1} needs a different authored position/size")
    return best[1:]


def compose(stage, number):
    if number not in PLANS or stage.get('journeyLayoutVersion', 0) >= VERSION:
        return stage
    name, specifications = PLANS[number]
    start, end = stage['start'], stage['destination']
    forbidden = {(r['x'], r['y']) for r in stage['resources']}
    forbidden |= rectangle((start['x']-1, start['y']-3, start['x']+9, start['y']+2))
    forbidden |= rectangle((end['x']-3, end['y']-2, end['x']+4, end['y']+4))
    obstacles, occupied = [], set()
    for index, specification in enumerate(specifications):
        obstacle, cells = authored_landmark(stage, specification, index, forbidden, occupied)
        obstacles.append(obstacle)
        occupied |= cells
        # Separate rock masses retain two cells of spacing; every resource keeps
        # at least two cardinal work cells. The outside border also stays open.
        forbidden |= expand(cells, 2)
    return dict(stage, obstacles=obstacles, terrainStyle=name, journeyLayoutVersion=VERSION)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, default=DATA)
    parser.add_argument('--output', type=Path, default=DATA)
    args = parser.parse_args()
    stages = json.loads(args.source.read_text(encoding='utf-8'))['stages']
    authored, adjustments = [], []
    for index, stage in enumerate(stages):
        try:
            authored.append(compose(stage, index+1))
        except ValueError as error:
            adjustments.append(f'{index+1:02d}: {error}')
    if adjustments:
        raise SystemExit('Adjust the authored landmark specifications before saving:\n' + '\n'.join(adjustments))
    args.output.write_text('{\n  "stages": [\n' + ',\n'.join(
        '    '+json.dumps(stage, ensure_ascii=False, separators=(',', ':')) for stage in authored) +
        '\n  ]\n}\n', encoding='utf-8')
    for number in PLANS:
        stage = authored[number-1]
        sizes = ', '.join(f"{o['width']}x{o['height']}" for o in stage['obstacles'])
        print(f'{number:02d} {stage["terrainStyle"]}: {sizes}')
    print('Saved fixed landmark compositions. No route solver, simulation, or tests were run.')
