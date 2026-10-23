"""Authored composition choices for stages 11-60. No rail routes or simulation."""

# Name, spatial composition, satellite shape palette, supply arrangement.
# Each chapter mixes silhouettes and orientations, instead of repeating pillars.
PLANS = [
    ('단층과 사선 섬', 0, (0, 4, 4), 0),
    ('세 봉우리 분기', 1, (0, 5, 5), 1),
    ('네 방향 꺾인 바위', 2, (1, 1, 0), 2),
    ('부채꼴 사면', 3, (4, 5, 0), 3),
    ('크기가 다른 쌍봉', 4, (0, 0, 5), 0),
    ('끊어진 아치', 5, (2, 0, 1), 1),
    ('바람개비 암반', 6, (0, 4, 3), 2),
    ('한쪽 절벽과 돌밭', 7, (5, 0, 1), 3),
    ('엇갈린 삼단 지형', 8, (0, 1, 4), 0),
    ('산개한 큰 바위섬', 9, (5, 3, 0), 1),
    ('비대칭 쌍봉과 사선', 4, (4, 0, 4), 2),
    ('세 갈래 바위 무리', 1, (1, 3, 0), 3),
    ('회전 단층과 돌섬', 6, (5, 0, 0), 0),
    ('대각 분기 지대', 3, (4, 4, 1), 1),
    ('넓은 암반과 짧은 턱', 7, (0, 2, 0), 2),
    ('엇갈린 꺾임 지대', 2, (1, 4, 1), 3),
    ('층마다 다른 바위', 8, (2, 5, 0), 0),
    ('열린 아치와 너덜', 5, (5, 5, 0), 1),
    ('흩어진 T자 암반', 9, (2, 3, 0), 2),
    ('가로 능선과 교차 사면', 0, (0, 4, 1), 3),
    ('큰 섬과 작은 군도', 7, (5, 1, 0), 0),
    ('분리된 네 갈고리', 2, (1, 1, 3), 1),
    ('양쪽으로 열린 삼봉', 1, (0, 4, 5), 2),
    ('아치 아래 엇갈린 턱', 5, (0, 2, 1), 3),
    ('층진 사선 지대', 8, (4, 4, 0), 0),
    ('장단 능선 회전 배치', 6, (0, 1, 4), 1),
    ('갈라진 쌍봉 군락', 4, (1, 3, 5), 2),
    ('흩어진 마름모 군도', 9, (5, 0, 5), 3),
    ('사선 부채와 꺾인 바위', 3, (4, 1, 2), 0),
    ('상하가 다른 두 지대', 0, (0, 4, 3), 1),
    ('회전 암반과 외곽 군집', 6, (3, 0, 1), 2),
    ('두 산괴 사이 분기', 4, (0, 4, 5), 3),
    ('비대칭 사선 부채', 3, (4, 4, 0), 0),
    ('삼각 군도와 돌밭', 1, (5, 0, 3), 1),
    ('교대 단층 세 구역', 8, (0, 1, 2), 2),
    ('흩어진 돌섬과 사면', 9, (5, 4, 0), 3),
    ('네 갈고리와 짧은 능선', 2, (1, 0, 4), 0),
    ('끊긴 아치의 양쪽 길', 5, (2, 1, 0), 1),
    ('큰 암반과 교차 사면', 7, (4, 0, 1), 2),
    ('서로 다른 두 산맥', 0, (0, 5, 4), 3),
    ('분산된 다섯 산괴', 9, (3, 5, 0), 0),
    ('가로 단층과 사선 군도', 0, (4, 0, 1), 1),
    ('갈고리 군도와 마름모', 2, (1, 5, 0), 2),
    ('삼각 산괴와 갈림돌', 1, (0, 3, 4), 3),
    ('비대칭 능선 바람개비', 6, (1, 0, 4), 0),
    ('이중 산괴와 작은 사면', 4, (4, 0, 5), 1),
    ('세 높이의 혼합 암반', 8, (0, 2, 4), 2),
    ('양쪽 열린 아치 군도', 5, (1, 5, 2), 3),
    ('대각 사면과 돌무더기', 3, (4, 5, 0), 0),
    ('대암반과 복합 군도', 7, (0, 1, 4, 5), 1),
]


def landmarks(plan, number, w, h, anchor):
    """Place independent masses. Centers describe rocks, never rail waypoints."""
    _, composition, palette, _ = plan
    chapter = (number-11)//10
    scale = 1 + chapter*.08
    # Alternating vertical placement changes access around the large groups.
    flip = number % 3 == 0

    def rock(x, y, bw, bh, shape=0, turn=0):
        if flip:
            y = 1-y
            turn = (turn+2) % 4
        anchor(w*x, h*y, round(bw*scale), round(bh*scale), shape, turn)

    if composition == 0:
        for x,y,bw,bh in [(.30,.73,17,5),(.69,.78,18,6),(.43,.32,11,10),(.78,.28,12,11)]:
            rock(x,y,bw,bh,0 if y>.5 else 4,0 if x<.6 else 1)
    elif composition == 1:
        rock(.34,.73,14,12,0)
        rock(.73,.68,15,13,1,chapter % 4)
        rock(.55,.25,17,10,0)
        rock(.86,.27,7,7,5)
    elif composition == 2:
        for j,(x,y) in enumerate([(.30,.75),(.69,.75),(.38,.25),(.78,.29)]):
            rock(x,y,13+(j%2)*2,11+(j%3),1,(j+chapter) % 4)
    elif composition == 3:
        for j,(x,y) in enumerate([(.25,.78),(.49,.65),(.73,.78),(.38,.26),(.75,.27)]):
            rock(x,y,12+(j%2)*2,11,4,(j+chapter) % 2)
    elif composition == 4:
        rock(.35,.66,18,16,0)
        rock(.73,.40,20,13,0)
        rock(.31,.20,12,6,2,2)
        rock(.79,.82,11,7,4,1)
    elif composition == 5:
        rock(.50,.78,20,9,2,0)
        rock(.23,.55,10,12,1,2)
        rock(.78,.57,12,13,1,1)
        rock(.49,.23,19,6,0)
    elif composition == 6:
        rock(.53,.80,22,6,0)
        rock(.26,.54,7,12,0)
        rock(.80,.54,7,14,0)
        rock(.50,.22,20,6,0)
        rock(.53,.50,12,11,5)
    elif composition == 7:
        rock(.38,.64,20,17,1,chapter % 4)
        for j,(x,y) in enumerate([(.75,.80),(.77,.50),(.72,.20),(.35,.20)]):
            rock(x,y,10+(j%2)*3,8+(j%3),palette[j % len(palette)],j % 4)
    elif composition == 8:
        for j,(x,y) in enumerate([(.28,.78),(.67,.78),(.46,.50),(.82,.47),(.30,.20),(.68,.20)]):
            rock(x,y,14+(j%2)*2,7+(j%3),palette[j % len(palette)],j % 4)
    else:
        for j,(x,y) in enumerate([(.22,.77),(.51,.74),(.80,.76),(.39,.30),(.74,.28)]):
            rock(x,y,12+(j%3)*2,11+(j%2),palette[j % len(palette)],(j+chapter) % 4)
