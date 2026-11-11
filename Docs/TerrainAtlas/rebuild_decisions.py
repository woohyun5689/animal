"""Author intermediate route choices as finite, independent landforms.

No rail route, waypoint, simulation, or difficulty score is an input. Stations
sit inside the landscape; separated ridges, hooks and islands leave choices
at several locations. Resource cells and their working spaces are retained.
The atlas illustrates the saved result separately for human design review.
"""
import argparse
from collections import Counter
from copy import deepcopy
import json
from pathlib import Path

from render_terrain import rock_cells
from refine_landmarks import expand

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / 'Assets/RailwayAnimals/Resources/CampaignStages.json'
VERSION = 4


def R(x, y, w, h): return (x, y, w, h, 0, 0, 3)
def L(x, y, w, h, turn=0): return (x, y, w, h, 1, turn, 3)
def T(x, y, w, h, turn=0): return (x, y, w, h, 2, turn, 3)
def D(x, y, w, h, turn=0): return (x, y, w, h, 4, turn, 3)
def I(x, y, w, h): return (x, y, w, h, 5, 0, 3)


# Start anchors refer to the TIP of the existing eight rails, not the train.
# Center x/y and extent of each finite object; positions are saved as integers.
# Every composition has its own arrival relationship and intermediate choices.
PLANS = {
  5: ('두 능선 사이에서 방향 바꾸기', (.50,.18), (.55,.84), [
      R(.32,.36,.46,.10), R(.68,.66,.46,.10), I(.79,.35,.15,.20), I(.26,.72,.17,.18)]),
  6: ('위쪽 고개와 아래쪽 숲 사이', (.24,.48), (.83,.51), [
      R(.39,.33,.07,.49), R(.61,.68,.07,.47), I(.80,.34,.15,.22), I(.21,.80,.18,.20),
      I(.51,.32,.09,.20), I(.51,.72,.09,.22)]),
  8: ('갈고리의 안쪽과 바위섬의 양쪽', (.48,.17), (.57,.84), [
      L(.34,.34,.43,.22,0), I(.56,.51,.22,.20), L(.61,.71,.54,.22,2),
      I(.82,.38,.14,.23), I(.21,.66,.16,.22)]),
  10: ('세 고개의 엇갈린 진입', (.48,.17), (.56,.85), [
      R(.33,.31,.46,.08), R(.68,.51,.45,.08), R(.32,.73,.48,.08),
      I(.80,.29,.16,.18), I(.22,.52,.16,.18), I(.78,.75,.16,.18)]),
  14: ('비탈 사이에서 갈아타는 고개', (.64,.90), (.48,.17), [
      R(.33,.72,.44,.08), R(.68,.49,.45,.09), D(.33,.29,.45,.17,1),
      I(.78,.76,.16,.17), I(.22,.49,.16,.20), I(.80,.25,.17,.18)]),
  15: ('마주 보는 안뜰과 가운데 바위섬', (.25,.52), (.81,.48), [
      L(.40,.34,.14,.48,0), I(.54,.53,.13,.21), L(.65,.67,.16,.48,2),
      R(.81,.28,.16,.08), I(.19,.78,.17,.19), I(.80,.79,.15,.18),
      I(.57,.26,.13,.23), I(.53,.82,.12,.20)]),
  19: ('북쪽 숲에서 세 능선 건너기', (.52,.85), (.42,.14), [
      R(.68,.77,.43,.08), T(.34,.56,.44,.16,2), R(.72,.20,.40,.08),
      I(.22,.72,.16,.19), I(.81,.49,.16,.19), I(.22,.27,.17,.18)]),
  20: ('갈라진 암반과 두 안마당', (.50,.16), (.54,.85), [
      L(.33,.31,.45,.18,0), I(.56,.47,.16,.16), L(.69,.55,.40,.20,2),
      R(.34,.75,.48,.08), I(.82,.29,.15,.17), I(.21,.54,.16,.19), I(.79,.78,.17,.17)]),
  22: ('폭이 다른 세 고개의 선택', (.27,.52), (.82,.49), [
      T(.38,.33,.13,.45,1), R(.57,.67,.07,.44), L(.75,.35,.13,.47,1),
      I(.37,.81,.16,.16), I(.56,.21,.17,.16), I(.77,.79,.16,.18)]),
  23: ('긴 비탈과 갈라진 중간 능선', (.23,.51), (.82,.55), [
      D(.37,.35,.12,.44,0), L(.57,.68,.12,.44,2), R(.76,.34,.05,.45),
      I(.35,.81,.16,.17), I(.57,.21,.16,.17), I(.79,.81,.17,.17)]),
  26: ('안뜰을 나와 다시 고르는 산길', (.26,.48), (.82,.54), [
      L(.38,.35,.13,.46,0), T(.58,.69,.16,.44,3), R(.76,.33,.07,.44),
      I(.40,.81,.17,.16), I(.57,.21,.16,.19), I(.77,.81,.16,.16), I(.45,.57,.10,.14)]),
  27: ('가운데 봉우리의 양쪽 갈림길', (.51,.18), (.58,.85), [
      R(.33,.31,.46,.08), I(.50,.51,.21,.22), R(.80,.51,.22,.08),
      R(.20,.51,.18,.08), R(.68,.72,.42,.09), I(.83,.29,.14,.17), I(.23,.76,.17,.18)]),
  31: ('네 단층에서 고르는 안쪽 고개', (.48,.14), (.55,.88), [
      R(.32,.26,.47,.07), R(.69,.43,.44,.07), R(.32,.61,.48,.07), R(.68,.79,.43,.07),
      I(.82,.24,.15,.13), I(.21,.44,.15,.14), I(.82,.60,.15,.14), I(.23,.81,.16,.13)]),
  32: ('두 안뜰과 두 바위섬의 갈림길', (.53,.86), (.50,.15), [
      L(.68,.73,.42,.19,2), I(.49,.56,.17,.17), R(.22,.55,.18,.09),
      L(.33,.39,.44,.19,0), I(.57,.23,.17,.16), I(.82,.37,.15,.19)]),
  33: ('세 번 엇갈리는 동서 고개', (.22,.48), (.85,.52), [
      R(.35,.34,.07,.47), D(.55,.68,.13,.44,0), L(.75,.34,.13,.46,1),
      I(.34,.82,.17,.17), I(.55,.20,.16,.18), I(.77,.82,.17,.15)]),
  36: ('엇갈린 갈고리 안팎의 선택', (.52,.87), (.53,.14), [
      L(.35,.76,.47,.17,3), L(.69,.56,.44,.18,1), R(.31,.37,.45,.07),
      I(.55,.22,.18,.16), I(.81,.77,.16,.14), I(.22,.56,.16,.17), I(.80,.36,.16,.18)]),
  40: ('비스듬한 세 능선과 중간 합류', (.49,.15), (.55,.85), [
      D(.33,.30,.46,.16,0), D(.69,.51,.44,.16,1), D(.34,.72,.47,.16,0),
      I(.80,.27,.16,.18), I(.21,.51,.16,.19), I(.81,.77,.16,.18)]),
  42: ('네 암반 사이의 바뀌는 진입로', (.23,.51), (.85,.48), [
      L(.36,.33,.13,.44,0), I(.49,.51,.14,.21), T(.61,.68,.15,.44,3),
      R(.77,.35,.04,.47), I(.36,.81,.16,.18), I(.60,.20,.17,.18), I(.80,.82,.15,.17),
      I(.48,.27,.10,.18)]),
  45: ('북쪽으로 이어지는 네 갈림목', (.49,.13), (.55,.88), [
      T(.33,.26,.47,.12,2), R(.69,.43,.45,.07), R(.33,.56,.47,.07), L(.69,.78,.44,.14,2),
      I(.81,.23,.15,.13), I(.21,.44,.15,.15), I(.82,.61,.15,.15), I(.22,.81,.16,.15)]),
  47: ('세 안뜰 사이에서 고르는 문', (.52,.87), (.51,.14), [
      R(.34,.69,.46,.07), L(.69,.49,.44,.18,1), L(.33,.30,.46,.17,0),
      I(.58,.20,.17,.15), I(.82,.78,.16,.15), I(.21,.55,.16,.19), I(.80,.34,.16,.18),
      I(.57,.79,.12,.06), I(.45,.35,.12,.09)]),
  49: ('사선과 바위섬을 잇는 네 선택', (.23,.50), (.86,.51), [
      D(.36,.34,.14,.47,0), I(.49,.52,.14,.23), R(.62,.68,.04,.46), L(.78,.34,.12,.47,1),
      I(.35,.83,.16,.17), I(.60,.19,.17,.16), I(.80,.83,.15,.16)]),
  53: ('엇갈린 네 지붕과 숲의 샛길', (.51,.88), (.54,.13), [
      R(.68,.80,.45,.07), D(.33,.62,.47,.13,1), R(.64,.43,.30,.07), L(.32,.25,.46,.15,0),
      I(.22,.81,.16,.13), I(.83,.63,.15,.15), I(.21,.43,.15,.14), I(.81,.23,.16,.14)]),
  54: ('네 층의 암반 사이에서 재진입', (.49,.13), (.55,.88), [
      L(.32,.25,.47,.15,0), D(.69,.43,.45,.13,0), L(.33,.62,.47,.15,3), R(.69,.80,.44,.07),
      I(.82,.23,.15,.14), I(.21,.43,.15,.15), I(.82,.62,.15,.15), I(.22,.82,.16,.13)]),
  55: ('세로 능선과 섬 사이의 네 갈림길', (.22,.50), (.87,.50), [
      R(.35,.34,.07,.47), I(.48,.52,.14,.23), L(.61,.68,.13,.45,2), D(.78,.34,.13,.47,1),
      I(.34,.82,.16,.16), I(.59,.19,.17,.16), I(.80,.81,.16,.18)]),
  56: ('갈고리와 중심봉의 연속 선택', (.51,.14), (.54,.88), [
      L(.33,.27,.47,.17,0), I(.52,.44,.20,.18), R(.21,.44,.16,.08), R(.82,.44,.17,.08),
      L(.69,.62,.43,.18,2), R(.33,.80,.47,.07), I(.82,.25,.16,.15), I(.21,.62,.17,.18)]),
  57: ('동서로 엇갈린 비탈의 갈림목', (.23,.50), (.86,.51), [
      L(.35,.33,.13,.46,0), D(.54,.69,.14,.46,1), T(.73,.34,.15,.47,1),
      I(.87,.56,.12,.20), I(.34,.82,.17,.17), I(.53,.19,.17,.16), I(.76,.83,.17,.16)]),
  58: ('네 능선의 안팎을 바꿔 가는 길', (.53,.88), (.52,.13), [
      D(.68,.80,.44,.13,0), L(.33,.62,.47,.16,3), R(.69,.43,.45,.07), T(.32,.25,.46,.13,2),
      I(.21,.82,.16,.13), I(.82,.63,.16,.16), I(.21,.43,.15,.15), I(.82,.23,.16,.14)]),
}


# Optional openings divide selected landforms into separate finite rocks.
# These are local passages, not a linked route or compulsory checkpoints.
# Object index, fraction along its long axis, clear width in cells.
PASSAGES = {
    5: [(0,.48,4)],
    6: [(0,.37,4),(1,.68,4)],
    8: [(0,.36,4),(2,.78,4)],
    10: [(0,.36,4),(2,.68,4)],
    14: [(0,.40,4),(1,.64,4)],
    15: [(0,.35,4),(2,.70,4)],
    19: [(0,.70,4),(1,.35,4)],
    20: [(0,.32,4),(2,.70,4),(3,.40,4)],
    22: [(0,.37,4),(1,.73,4),(2,.72,4)],
    23: [(0,.34,4),(1,.74,4)],
    26: [(0,.32,4),(1,.74,4),(2,.69,4)],
    27: [(0,.35,4),(4,.70,4)],
    31: [(0,.34,5),(1,.73,5),(2,.70,5)],
    32: [(0,.72,5),(3,.35,5)],
    33: [(0,.32,5),(1,.72,5),(2,.62,5)],
    36: [(0,.35,5),(1,.72,5),(2,.70,5)],
    40: [(0,.35,5),(1,.68,5)],
    42: [(0,.32,5),(2,.75,5),(3,.68,5)],
    45: [(0,.34,5),(1,.72,5),(2,.70,5),(3,.47,5)],
    47: [(0,.35,5),(1,.73,5),(2,.72,5)],
    49: [(0,.35,5),(2,.74,5),(3,.66,5)],
    53: [(0,.68,5),(1,.36,5),(3,.72,5)],
    54: [(0,.34,5),(1,.72,5),(2,.70,5),(3,.47,5)],
    55: [(0,.32,5),(2,.74,5),(3,.68,5)],
    56: [(0,.33,5),(4,.72,5),(5,.43,5)],
    57: [(0,.33,5),(1,.73,5),(2,.66,5)],
    58: [(0,.68,5),(1,.35,5),(2,.42,5),(3,.74,5)],
}

HORIZONTAL = {6,15,22,23,26,33,42,49,55,57}


def edge_spur(stage, side, anchor, forbidden, extent):
    """A short finite headland breaks the otherwise empty perimeter ring.

    Only its base touches the boundary. Keep its inward tip and both sides
    separated from other rocks; no wall spans the map or encloses a corridor.
    """
    w,h=stage['width'],stage['height']
    horizontal = side in ('left','right')
    inward,along = (w,h) if horizontal else (h,w)
    desired = max(7,round(inward*extent))
    target = round(anchor*(along-1))
    options = []
    margin = max(4,round(along*.15))
    for length in range(desired,4,-1):
        for thickness in (3,2):
            for at in range(max(3,target-margin),min(along-3-thickness,target+margin)+1):
                if horizontal:
                    x,y,bw,bh = (0 if side=='left' else w-length),at,length,thickness
                else:
                    x,y,bw,bh = at,(0 if side=='bottom' else h-length),thickness,length
                cells={(x+dx,y+dy) for dx in range(bw) for dy in range(bh)}
                if cells & forbidden: continue
                score=3*(desired-length)+abs(at+(thickness-1)/2-target)+2*(3-thickness)
                obstacle=dict(x=x,y=y,width=bw,height=bh,cornerCut=0,shape=0,rotation=0,thickness=thickness)
                options.append((score,x,y,-length,obstacle,cells))
    if not options: raise ValueError(f'{side} headland near {anchor} needs adjustment')
    return min(options,key=lambda item:item[:4])[-2:]


def divided_landform(obstacle, fraction, gap):
    """Store two separated shapes as compact rectangles with identical cells."""
    axis = 0 if obstacle['width'] >= obstacle['height'] else 1
    origin = obstacle['x'] if axis == 0 else obstacle['y']
    extent = obstacle['width'] if axis == 0 else obstacle['height']
    first = origin + max(3, min(extent-gap-3, round(fraction*extent)-gap//2))
    kept = {cell for cell in rock_cells(obstacle) if not first <= cell[axis] < first+gap}
    rectangles = []
    active = {}
    for y in range(obstacle['y'], obstacle['y']+obstacle['height']):
        row = sorted(x for x,cy in kept if cy == y)
        spans = []
        for x in row:
            if spans and spans[-1][1] == x-1: spans[-1] = spans[-1][0],x
            else: spans.append((x,x))
        following = {}
        for span in spans:
            if span in active:
                rectangle = active.pop(span)
                rectangle['height'] += 1
            else:
                rectangle = dict(x=span[0],y=y,width=span[1]-span[0]+1,height=1,
                                 cornerCut=0,shape=0,rotation=0,thickness=1)
            following[span] = rectangle
        rectangles.extend(active.values())
        active = following
    rectangles.extend(active.values())
    return rectangles


def protected_cells(x, y, departure):
    if departure:
        seeds = {(x+i, y) for i in range(8)} | {(x+i, y-2) for i in range(4)}
    else:
        seeds = {(x-i, y) for i in range(3)} | {(i, y+1) for i in range(x-1, x+3)}
    return seeds | {(x+dx,y+dy) for x,y in seeds for dx,dy in ((1,0),(-1,0),(0,1),(0,-1))}


def endpoint(stage, anchor, departure, forbidden):
    w,h=stage['width'],stage['height']
    tx,ty=round(anchor[0]*(w-1))-(7 if departure else 0),round(anchor[1]*(h-1))
    options=[]
    for x in range(max(2,tx-4),min(w-10 if departure else w-4,tx+4)+1):
        for y in range(max(4,ty-3),min(h-4,ty+3)+1):
            cells=protected_cells(x,y,departure)
            if cells & forbidden: continue
            options.append((abs(x-tx)+2*abs(y-ty),x,y,cells))
    if not options: raise ValueError('station anchor needs adjustment')
    _,x,y,cells=min(options,key=lambda o:o[:3])
    return dict(x=x,y=y),cells


def landform(stage, spec, forbidden, occupied):
    w,h=stage['width'],stage['height']
    cx,cy,fw,fh,shape,rotation,arm=spec
    dw,dh=max(3,round(fw*w)),max(3,round(fh*h))
    tx,ty=round(cx*(w-1)),round(cy*(h-1))
    resources={(r['x'],r['y']) for r in stage['resources']}
    adjacent={}
    old_blocks=Counter()
    for r in resources:
        for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)):
            cell=r[0]+dx,r[1]+dy
            adjacent.setdefault(cell,[]).append(r)
            if cell in occupied: old_blocks[r]+=1
    best=None
    for bw,bh in sorted({(max(3,round(dw*fx)),max(3,round(dh*fy)))
                         for fx in (1,.9,.8) for fy in (1,.9,.8)},reverse=True):
        proto=dict(x=0,y=0,width=bw,height=bh,cornerCut=0,shape=shape,rotation=rotation,thickness=min(arm,bw,bh))
        offsets=tuple(rock_cells(proto))
        for x in range(max(2,tx-bw//2-4),min(w-2-bw,tx-bw//2+4)+1):
            for y in range(max(2,ty-bh//2-3),min(h-2-bh,ty-bh//2+3)+1):
                key=(2*abs(x+(bw-1)/2-tx)+3*abs(y+(bh-1)/2-ty)+2*(dw-bw+dh-bh),x,y,bw,bh)
                if best and key>=best[0]: continue
                cells={(x+dx,y+dy) for dx,dy in offsets}
                if cells & forbidden: continue
                blocks=Counter(r for cell in cells for r in adjacent.get(cell,()))
                if any(old_blocks[r]+n>2 for r,n in blocks.items()): continue
                best=key,dict(proto,x=x,y=y),cells
    if best is None: raise ValueError(f'landform at {cx},{cy} needs adjustment')
    return best[1:]


def compose(stage, number):
    if number not in PLANS or stage.get('journeyLayoutVersion',0)>=VERSION: return stage
    name,start_anchor,end_anchor,specs=PLANS[number]
    stage=deepcopy(stage)
    resources={(r['x'],r['y']) for r in stage['resources']}
    stage['start'],start_cells=endpoint(stage,start_anchor,True,resources)
    stage['destination'],end_cells=endpoint(stage,end_anchor,False,resources|start_cells)
    forbidden=resources|start_cells|end_cells
    obstacles,occupied=[],set()
    for spec in specs:
        obstacle,cells=landform(stage,spec,forbidden,occupied)
        obstacles.append(obstacle)
        occupied |= cells
        forbidden |= expand(cells,2)
    passages = {index:(fraction,gap) for index,fraction,gap in PASSAGES.get(number,())}
    obstacles = [part for index,obstacle in enumerate(obstacles)
                 for part in (divided_landform(obstacle,*passages[index]) if index in passages else [obstacle])]
    # Interior routes stay open. The outer rim is also a landscape to navigate,
    # rather than an unobstructed three-cell ring around every stage.
    occupied = {cell for obstacle in obstacles for cell in rock_cells(obstacle)}
    forbidden = start_cells | end_cells | expand(occupied,1) | resources
    sides = ('bottom','top') if number in HORIZONTAL else ('left','right')
    edge_specs = [(sides[0],.46),(sides[1],.59)] if number < 21 else [
        (sides[0],.35),(sides[1],.62),(sides[0],.73),(sides[1],.27)]
    for side,anchor in edge_specs:
        working_space = set()
        for x,y in resources:
            neighbors = {(x+dx,y+dy) for dx,dy in ((1,0),(-1,0),(0,1),(0,-1))}
            if len(neighbors & occupied)>=2: working_space |= neighbors
        obstacle,cells = edge_spur(stage,side,anchor,forbidden|working_space,.22 if number>=31 else .19)
        obstacles.append(obstacle)
        occupied |= cells
        forbidden |= expand(cells,1)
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
    if errors: raise SystemExit('Adjust the content before saving:\n'+'\n'.join(errors))
    args.output.write_text('{\n  "stages": [\n'+',\n'.join(
        '    '+json.dumps(s,ensure_ascii=False,separators=(',',':')) for s in after)+'\n  ]\n}\n',encoding='utf-8')
    print(f'Saved {len(PLANS)} authored compositions to {args.output}')
