"""Author the 27 stages selected in the user's difficulty review.

Finite landforms and journey endpoints are authored separately. Local placement
keeps the saved resource cells and their working space. This tool never reads
an expected rail route or runs the game; the separate atlas draws proposed
routes for human review after the terrain has been saved.
"""
import argparse
from collections import Counter
from copy import deepcopy
import json
from pathlib import Path

from render_terrain import rock_cells
from recompose_journeys import endpoint_candidates, overlaps
from refine_landmarks import expand, rectangle

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / 'Assets/RailwayAnimals/Resources/CampaignStages.json'
VERSION = 3

# Name, departure/arrival anchors, and individually authored landforms.
# Landform: center x/y, width/height fractions, shape, rotation, arm thickness.
# Shapes retain the existing game schema: block, L, T, cross, diagonal, diamond.
PLANS = {
    5: ('엇갈린 두 절벽과 북쪽 역', (.06,.22), (.88,.77), [
        (.42,.44,.07,.69,0,0,3), (.70,.65,.08,.59,0,0,3),
        (.51,.76,.22,.13,4,1,3), (.82,.29,.21,.17,1,1,3), (.16,.78,.17,.17,5,0,3)]),
    6: ('양끝이 어긋난 쌍봉 횡단', (.06,.72), (.89,.22), [
        (.32,.57,.17,.71,1,3,3), (.65,.35,.18,.62,1,1,3),
        (.82,.72,.15,.23,5,0,3), (.20,.17,.21,.13,0,0,3)]),
    8: ('큰 숲 안뜰의 반대편 출구', (.75,.22), (.16,.81), [
        (.64,.46,.38,.58,1,1,3), (.31,.69,.32,.40,1,3,3),
        (.34,.25,.17,.34,0,0,3), (.79,.79,.20,.17,5,0,3), (.12,.18,.14,.19,5,0,3)]),
    10: ('긴 사면 뒤에서 다시 꺾는 언덕', (.06,.79), (.89,.20), [
        (.39,.58,.20,.70,1,3,3), (.64,.45,.44,.36,4,0,4),
        (.76,.21,.30,.18,1,1,3), (.68,.83,.30,.12,0,0,3), (.17,.30,.18,.26,5,0,3)]),
    14: ('세 사면 사이의 남북 왕복', (.70,.16), (.18,.81), [
        (.54,.33,.62,.12,0,0,3), (.42,.59,.53,.13,4,1,3),
        (.67,.78,.41,.13,0,0,3), (.22,.42,.15,.35,1,0,3), (.83,.55,.13,.35,1,2,3)]),
    15: ('서로 반대로 열린 두 안뜰', (.76,.75), (.15,.22), [
        (.67,.63,.35,.50,1,2,3), (.31,.37,.37,.51,1,0,3),
        (.49,.77,.12,.31,0,0,3), (.50,.20,.28,.13,2,2,3), (.84,.27,.14,.28,4,0,3)]),
    19: ('엇갈린 세 봉우리의 긴 귀환', (.08,.80), (.87,.68), [
        (.31,.65,.15,.58,0,0,4), (.55,.38,.18,.64,1,1,3),
        (.78,.66,.15,.57,0,0,4), (.43,.16,.25,.13,0,0,3), (.53,.83,.27,.13,2,2,3)]),
    20: ('안쪽 마당을 둘러 나오는 여정', (.07,.25), (.88,.76), [
        (.34,.47,.37,.55,1,0,4), (.68,.66,.32,.53,1,2,4),
        (.51,.43,.13,.35,0,0,3), (.77,.21,.27,.15,4,0,3), (.19,.82,.24,.12,0,0,3)]),
    22: ('엇갈린 산괴와 두 갈림목', (.75,.17), (.14,.80), [
        (.65,.36,.43,.27,2,2,3), (.36,.62,.44,.28,2,0,3),
        (.69,.79,.34,.13,0,0,3), (.20,.27,.14,.39,0,0,4), (.84,.57,.13,.28,1,2,3)]),
    23: ('긴 절벽의 양끝을 잇는 숲', (.07,.77), (.88,.21), [
        (.34,.57,.17,.66,1,3,4), (.68,.45,.17,.66,1,1,4),
        (.51,.57,.26,.24,5,0,3), (.76,.83,.31,.11,0,0,3), (.22,.17,.22,.13,4,0,3)]),
    26: ('갈고리 안팎을 오가는 고개', (.75,.24), (.16,.79), [
        (.66,.40,.37,.48,1,1,4), (.31,.65,.38,.48,1,3,4),
        (.50,.57,.14,.32,0,0,3), (.20,.21,.24,.15,2,2,3), (.82,.79,.18,.17,5,0,3)]),
    27: ('큰 중심봉과 세 방향 진입', (.08,.18), (.86,.81), [
        (.49,.51,.38,.51,5,0,4), (.21,.34,.08,.55,0,0,4),
        (.80,.49,.06,.57,0,0,4), (.48,.82,.38,.11,1,2,3), (.56,.15,.33,.12,1,0,3), (.85,.35,.16,.23,4,0,3)]),
    31: ('세 단층 안쪽으로 돌아오는 역', (.07,.81), (.64,.39), [
        (.28,.63,.13,.61,0,0,4), (.52,.34,.14,.63,0,0,4),
        (.76,.66,.14,.59,1,2,4), (.47,.82,.27,.12,2,0,3), (.81,.22,.22,.15,4,1,3), (.16,.21,.20,.16,5,0,3)]),
    32: ('두 겹 안마당의 돌아오는 문', (.75,.16), (.16,.81), [
        (.64,.38,.40,.48,1,1,4), (.34,.65,.42,.46,1,3,4),
        (.50,.52,.18,.31,5,0,3), (.21,.22,.26,.14,2,2,3), (.79,.80,.26,.15,4,1,3), (.15,.50,.11,.28,0,0,3)]),
    33: ('네 바위섬을 가르는 큰 굽이', (.07,.77), (.88,.20), [
        (.33,.65,.26,.40,1,3,4), (.57,.38,.26,.42,1,1,4),
        (.79,.65,.19,.43,0,0,4), (.29,.22,.30,.17,4,0,4), (.56,.83,.29,.12,0,0,3), (.12,.45,.14,.22,5,0,3)]),
    36: ('북벽과 남벽 사이 두 번의 귀환', (.75,.80), (.15,.18), [
        (.58,.65,.56,.14,0,0,4), (.39,.36,.55,.14,0,0,4),
        (.55,.48,.15,.44,1,2,3), (.20,.75,.17,.31,2,1,3), (.80,.24,.16,.31,1,1,3), (.40,.17,.29,.11,4,0,3)]),
    40: ('엇갈린 대각선의 긴 횡단', (.07,.20), (.88,.78), [
        (.35,.42,.36,.48,4,1,4), (.65,.65,.37,.47,4,1,4),
        (.46,.79,.32,.13,2,0,3), (.68,.20,.32,.14,2,2,3), (.17,.70,.14,.30,1,3,3), (.85,.41,.12,.30,0,0,3)]),
    42: ('교차하는 긴 암벽의 두 고개', (.07,.79), (.88,.18), [
        (.31,.58,.17,.68,1,3,4), (.63,.40,.17,.66,1,1,4),
        (.48,.59,.29,.24,3,0,3), (.80,.73,.20,.34,1,2,3), (.20,.16,.22,.13,0,0,3), (.48,.17,.19,.17,5,0,3)]),
    45: ('높이가 다른 네 암반의 왕복', (.76,.18), (.15,.82), [
        (.59,.30,.57,.13,0,0,4), (.36,.52,.51,.13,0,0,4),
        (.64,.75,.53,.13,0,0,4), (.82,.50,.13,.40,1,2,3), (.17,.29,.15,.34,4,1,4), (.24,.80,.15,.26,2,1,3)]),
    47: ('마주 보는 큰 암벽의 뒷길', (.07,.21), (.88,.80), [
        (.33,.44,.32,.56,1,0,4), (.65,.64,.35,.55,1,2,4),
        (.50,.28,.12,.41,0,0,4), (.47,.81,.28,.12,0,0,3), (.83,.30,.16,.27,5,0,3), (.15,.77,.17,.20,4,0,3)]),
    49: ('남북으로 교차하는 네 절벽', (.75,.79), (.15,.18), [
        (.34,.69,.47,.13,0,0,4), (.65,.45,.49,.14,0,0,4),
        (.35,.22,.45,.13,0,0,4), (.82,.56,.16,.18,4,1,3), (.81,.75,.13,.30,2,3,3), (.19,.47,.14,.27,5,0,3)]),
    53: ('네 갈고리 사이의 긴 횡단', (.07,.80), (.88,.17), [
        (.28,.68,.28,.42,1,3,4), (.50,.38,.31,.46,1,1,4),
        (.74,.67,.28,.43,1,2,4), (.30,.21,.28,.23,1,0,3), (.51,.83,.28,.11,0,0,3), (.83,.26,.15,.27,4,0,4)]),
    54: ('층이 어긋난 네 협곡의 역', (.75,.17), (.15,.82), [
        (.58,.28,.58,.14,0,0,4), (.34,.51,.51,.13,0,0,4),
        (.64,.74,.55,.14,0,0,4), (.52,.63,.18,.15,5,0,3), (.18,.26,.15,.30,1,0,3), (.84,.49,.13,.31,4,1,4)]),
    55: ('세 봉우리와 가로 능선의 귀환', (.76,.80), (.15,.18), [
        (.66,.65,.49,.14,1,2,4), (.32,.60,.13,.60,0,0,4),
        (.57,.32,.14,.57,1,1,4), (.79,.38,.13,.46,0,0,4), (.20,.19,.28,.13,4,0,3), (.43,.83,.23,.12,5,0,3)]),
    56: ('암반 안쪽에서 반대편 바깥으로', (.07,.18), (.88,.82), [
        (.31,.42,.34,.53,1,0,4), (.67,.67,.35,.50,1,2,4),
        (.50,.56,.18,.38,3,0,3), (.23,.81,.29,.13,0,0,4), (.73,.21,.31,.13,4,0,4), (.86,.45,.13,.27,1,1,3)]),
    57: ('방향이 바뀌는 세 산맥 횡단', (.76,.18), (.15,.82), [
        (.64,.32,.40,.37,4,0,4), (.37,.60,.42,.36,4,0,4),
        (.68,.82,.34,.12,0,0,4), (.21,.30,.16,.43,1,0,4), (.83,.63,.12,.36,1,2,3), (.42,.17,.24,.12,5,0,3)]),
    58: ('세 겹 산길의 긴 안팎 우회', (.07,.81), (.88,.18), [
        (.31,.62,.17,.68,1,3,4), (.59,.40,.17,.66,1,1,4),
        (.80,.65,.16,.59,1,2,4), (.46,.79,.27,.12,2,0,3), (.34,.20,.26,.13,0,0,3), (.69,.18,.25,.12,4,0,3)]),
}

# Branches extend or join finite mountains, or stand as separate obstacles.
# They are authored terrain pieces, never cells cut out around a rail path.
BRANCHES = {
    5: [(.27,.52,.29,.10,0,0,3)],
    6: [(.30,.45,.40,.10,0,0,3)],
    10: [(.22,.40,.36,.10,0,0,3)],
    14: [(.35,.48,.06,.60,0,0,3)],
    15: [(.46,.35,.06,.50,0,0,3)],
    19: [(.56,.77,.42,.08,0,0,3)],
    22: [(.39,.28,.06,.37,0,0,3)],
    23: [(.55,.77,.06,.36,0,0,3)],
    26: [(.38,.80,.07,.31,0,0,3)],
    27: [(.46,.22,.06,.34,0,0,3),(.68,.57,.30,.07,0,0,3)],
    31: [(.67,.54,.34,.07,0,0,3),(.65,.19,.34,.07,0,0,3)],
    32: [(.78,.48,.28,.07,0,0,3)],
    33: [(.73,.53,.34,.07,0,0,3)],
    36: [(.79,.53,.30,.07,0,0,3),(.39,.22,.06,.30,0,0,3)],
    45: [(.35,.62,.06,.36,0,0,3)],
    47: [(.48,.22,.06,.29,0,0,3),(.79,.55,.24,.07,0,0,3)],
    49: [(.40,.80,.06,.32,0,0,3),(.15,.52,.22,.07,0,0,3)],
    53: [(.51,.17,.06,.32,0,0,3),(.71,.40,.29,.07,0,0,3)],
    54: [(.36,.68,.06,.35,0,0,3)],
    55: [(.57,.76,.06,.37,0,0,3),(.25,.41,.29,.08,0,0,3),(.13,.70,.20,.08,0,0,3)],
    56: [(.38,.20,.06,.31,0,0,3),(.79,.57,.23,.07,0,0,3)],
    57: [(.50,.16,.06,.25,0,0,3),(.16,.50,.25,.06,0,0,3)],
    58: [(.23,.47,.30,.06,0,0,3)],
}


def choose_endpoints(stage, start_anchor, end_anchor):
    starts = endpoint_candidates(stage, [], start_anchor, True)
    ends = endpoint_candidates(stage, [], end_anchor, False)
    pairs = [(s[0]+e[0], s, e) for s in starts for e in ends if not overlaps(s[3],e[3])]
    if not pairs:
        raise ValueError(f"{stage['title']}: endpoint anchors need adjustment")
    _, start, end = min(pairs, key=lambda v: (v[0],v[1][1:3],v[2][1:3]))
    return dict(x=start[1],y=start[2]), dict(x=end[1],y=end[2])


def place_landform(stage, spec, index, forbidden, occupied, components=None):
    w,h=stage['width'],stage['height']
    cx,cy,fw,fh,shape,rotation,arm=spec
    dw,dh=max(3,round(fw*w)),max(3,round(fh*h))
    target_x,target_y=round(cx*(w-1)),round(cy*(h-1))
    resources=[(r['x'],r['y']) for r in stage['resources']]
    expanded_components=[expand(group,2) for group in components] if components is not None else None
    adjacent={}
    old_blocks=Counter()
    for i,(rx,ry) in enumerate(resources):
        for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)):
            p=rx+dx,ry+dy
            adjacent.setdefault(p,[]).append(i)
            if p in occupied: old_blocks[i]+=1
    best=None
    xfactors=(1,.9,.8,.7,.5) if dw<dh*.4 else (1,.9,.8,.7)
    yfactors=(1,.9,.8,.7,.5) if dh<dw*.4 else (1,.9,.8,.7)
    dimensions={(max(3,round(dw*fx)),max(3,round(dh*fy)))
                for fx in xfactors for fy in yfactors}
    for bw,bh in sorted(dimensions,reverse=True):
        for thickness in sorted({arm,max(2,arm-1)}):
            proto=dict(x=0,y=0,width=bw,height=bh,cornerCut=1 if shape==0 and min(bw,bh)>4 else 0,
                       shape=shape,rotation=rotation,thickness=thickness)
            offsets=tuple(rock_cells(proto))
            mx,my=max(5,round(w*.15)),max(4,round(h*.16))
            for x in range(max(3,target_x-bw//2-mx),min(w-3-bw,target_x-bw//2+mx)+1):
                for y in range(max(3,target_y-bh//2-my),min(h-3-bh,target_y-bh//2+my)+1):
                    score=(abs(x+(bw-1)/2-target_x)+abs(y+(bh-1)/2-target_y)
                           +2.7*(dw-bw+dh-bh)+.8*(arm-thickness))
                    key=(score,-len(offsets),x,y)
                    if best is not None and key>=best[0]: continue
                    if any((x+dx,y+dy) in forbidden for dx,dy in offsets): continue
                    cells={(x+dx,y+dy) for dx,dy in offsets}
                    if expanded_components is not None and sum(bool(cells & group) for group in expanded_components)>2:
                        continue
                    blocks=Counter(i for cell in cells-occupied for i in adjacent.get(cell,()))
                    if any(old_blocks[i]+count>2 for i,count in blocks.items()): continue
                    best=key,dict(proto,x=x,y=y),cells
    if best is None:
        raise ValueError(f"{stage['title']}: landform {index+1} needs another position")
    return best[1:]


def compose(stage,number):
    if number not in PLANS or stage.get('journeyLayoutVersion',0)>=VERSION: return stage
    name,start_anchor,end_anchor,specs=PLANS[number]
    stage=deepcopy(stage)
    stage['start'],stage['destination']=choose_endpoints(stage,start_anchor,end_anchor)
    s,e=stage['start'],stage['destination']
    forbidden={(r['x'],r['y']) for r in stage['resources']}
    forbidden |= rectangle((s['x']-1,s['y']-3,s['x']+9,s['y']+2))
    forbidden |= rectangle((e['x']-3,e['y']-2,e['x']+4,e['y']+4))
    protected=set(forbidden)
    obstacles,occupied,components=[],set(),[]
    for i,spec in enumerate(specs):
        obstacle,cells=place_landform(stage,spec,i,forbidden,occupied)
        obstacles.append(obstacle)
        components.append(cells)
        occupied |= cells
        forbidden |= expand(cells,2)
    for i,spec in enumerate(BRANCHES.get(number,())):
        obstacle,cells=place_landform(stage,spec,len(specs)+i,protected,occupied,components)
        obstacles.append(obstacle)
        nearby=[j for j,group in enumerate(components) if cells & expand(group,2)]
        joined=set(cells)
        for j in reversed(nearby): joined |= components.pop(j)
        components.append(joined)
        occupied |= cells
    stage.update(obstacles=obstacles,terrainStyle=name,journeyLayoutVersion=VERSION)
    return stage


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source',type=Path,default=DATA)
    parser.add_argument('--output',type=Path,default=DATA)
    args=parser.parse_args()
    before=json.loads(args.source.read_text(encoding='utf-8'))['stages']
    after,errors=[],[]
    for i,s in enumerate(before):
        try: after.append(compose(s,i+1))
        except ValueError as error: errors.append(f'{i+1:02d}: {error}')
    if errors: raise SystemExit('Adjust these authored landforms before saving:\n'+'\n'.join(errors))
    args.output.write_text('{\n  "stages": [\n'+',\n'.join(
        '    '+json.dumps(s,ensure_ascii=False,separators=(',',':')) for s in after)+'\n  ]\n}\n',encoding='utf-8')
    for n in PLANS:
        s=after[n-1]
        print(f'{n:02d} {s["terrainStyle"]}: {s["start"]} -> {s["destination"]}, '+
              ', '.join(f'{o["width"]}x{o["height"]}' for o in s['obstacles']))
