"""「止まれ」の道路標識のモデルを一から作り、FBXに書き出す。

使い方（Blender 5.2）:
  blender --background --factory-startup --python tools/models/stop_sign.py -- <種類> <出力のFBXのパス> [確認画像のフォルダ]
種類は、330-A（「止まれ」と「STOP」）か 330-B（「止まれ」だけ）。

座標: Blenderの中では +X が見る人の右、-Y が板の表、+Z が上。単位は m。
FBXには Y が上、+Z が板の表になるように書く。Unity が X を反転して読むと、右と左も正しくなる。

手本は「道路標識、区画線及び道路標示に関する命令」の別表第二の図。
文字は、フォントを使わず、図をなぞってこのファイルに書いた中心線に、太さを付けて作る。
"""

import math
import os
import sys

import bpy
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

# ---- 寸法（m） ----

# 命令で決まっている寸法（ほかに、「止まれ」の高さ 13 cm、「STOP」の高さ 10 cm）
SIDE = 0.80             # 板の一辺（角を丸める前）
CORNER_R = 0.05         # 角の丸み（いちばん外）
RED_EDGE = 0.015        # 赤い縁
WHITE_LINE = 0.015      # 白い縁線

# 図から測った値。板の上の端から、行の下の線までの距離
KANA_BASE_A = 0.210     # 330-Aの「止まれ」
STOP_BASE_A = 0.3545    # 330-Aの「STOP」
KANA_BASE_B = 0.260     # 330-Bの「止まれ」

# 板の下の端（丸めた角の、いちばん下）の高さ。上の端を 2.453 m、柱の高さを約 2.47 m に保つ値。
PLATE_BOTTOM = 1.81
TOLERANCE = 0.00022     # 文字の輪郭を間引くときの、もとの曲線とのずれの上限

SHEET = 0.0016          # 板の厚み
FLANGE = 0.012          # 裏へ折り返した縁の深さ
SINK = 0.0005           # 接する部品どうしを、面が重ならないようにめり込ませる量

POLE_R = 0.03025        # 柱の半径（直径 60.5 mm）
POLE_SIDES = 20
POLE_BOTTOM = -0.5
CAP_R = 0.0325          # 柱の蓋と帯の金具の、外側の半径

FRONT_Y = -0.0470       # 板の表
RIB_BACK_Y = -0.0300    # リブの裏（柱の前の端に接する）
RIB_HEIGHT = 0.040
RIB_WALL = 0.0025
RIB_LIP = 0.010
RIBS = ((0.110, 0.560), (0.400, 0.240))     # 板の上の端からの距離、長さ
BAND_WIDTH = 0.028
BAND_THICK = 0.00225
EAR_X = 0.0605          # 帯の耳の端
BOLT_X = 0.0470
BOLT_R = 0.0088
BOLT_HEAD = 0.0064

MAX_TRIANGLES = {"StopSign_LOD0": 1500, "StopSign_LOD1": 100}

RED, WHITE, GRAY = 0, 1, 2
MATERIALS = (("SignRed", 0xC8161D), ("SignWhite", 0xF2F2F0), ("SignGray", 0xA3A8AB))

ROOT3 = math.sqrt(3.0)
SHARP_BOTTOM = PLATE_BOTTOM - CORNER_R          # 丸める前の、下の角の高さ
PLATE_TOP = SHARP_BOTTOM + SIDE * ROOT3 / 2.0

# ---- 文字の中心線 ----
# 図から測った値。単位は cm。x は板の中央から右へ、y は行の下の線から上へ。
# 字の間隔と、行の中央からのずれも含む。
# ("L", 点...) は直線、("C", 点, 点, 点) は3次のベジェ曲線。
# 各画は (太さの半分, 始点, 区間の列, 始まりを丸めるか, 終わりを丸めるか)。


def kana_strokes():
    h = 1.03
    tomaru = [
        (h, (-12.55, 11.97), [("L", (-12.55, h))], True, False),
        (h, (-12.55, 6.81), [("L", (-8.95, 8.83))], False, True),
        (h, (-16.75, 7.97), [("L", (-16.75, h))], True, False),
        (h, (-19.02, h), [("L", (-7.37, h))], True, True),
    ]
    ma = [
        (h, (-3.55, 10.27), [("L", (4.45, 10.27))], True, True),
        (h, (-3.55, 6.56), [("L", (4.45, 6.56))], True, True),
        (h, (1.05, 11.97), [("L", (1.05, 1.65))], True, False),
        # 下の輪は、ほかの画より少し細い。
        (0.86, (1.23, 3.43), [
            ("L", (1.23, 1.80)),
            ("C", (1.23, 1.20), (0.85, 0.87), (0.25, 0.87)),
            ("L", (-2.45, 0.87)),
            ("C", (-3.35, 0.87), (-3.76, 1.40), (-3.76, 2.05)),
            ("C", (-3.76, 2.93), (-2.95, 3.43), (-1.65, 3.43)),
            ("L", (1.23, 3.43)),
        ], False, False),
        (h, (1.20, 3.35), [("L", (4.40, 1.83))], False, True),
    ]
    re = [
        (h, (12.93, 11.97), [("L", (12.93, h))], True, True),
        (h, (8.48, 9.27), [("L", (10.40, 9.12))], True, True),
        (h, (10.40, 9.12), [("L", (9.07, 1.65))], True, True),
        (h, (9.07, 1.65), [
            ("L", (15.60, 8.40)),
            ("C", (15.75, 8.555), (16.03, 8.86), (16.50, 8.86)),
            ("C", (17.08, 8.86), (17.63, 8.43), (17.63, 7.62)),
            ("L", (17.63, 1.62)),
        ], True, True),
        (h, (17.63, 1.62), [("L", (19.70, 2.92))], True, True),
    ]
    return [tomaru, ma, re]


def stop_strokes():
    h = 0.73
    stem, bar = 0.76, 0.69      # TとPの、縦の線と横の線
    s = [(h, (-8.30, 7.04), [
        ("L", (-8.30, 7.80)),
        ("C", (-8.30, 8.65), (-9.05, 9.31), (-9.95, 9.31)),
        ("C", (-10.90, 9.31), (-11.68, 8.65), (-11.68, 7.30)),
        ("C", (-11.68, 6.05), (-11.25, 5.67), (-10.20, 5.25)),
        ("C", (-8.95, 4.75), (-8.30, 4.55), (-8.30, 3.15)),
        ("L", (-8.30, 2.40)),
        ("C", (-8.30, 1.30), (-9.00, 0.66), (-9.98, 0.66)),
        ("C", (-11.00, 0.66), (-11.75, 1.30), (-11.75, 2.40)),
        ("L", (-11.75, 2.83)),
    ], False, False)]
    t = [
        (bar, (-5.24, 9.31), [("L", (-0.46, 9.31))], False, False),
        (stem, (-2.86, 9.31), [("L", (-2.86, 0.0))], False, False),
    ]
    o = [(h, (4.29, 9.30), [
        ("C", (3.25, 9.30), (2.62, 8.65), (2.62, 7.57)),
        ("L", (2.62, 2.39)),
        ("C", (2.62, 1.31), (3.25, 0.66), (4.29, 0.66)),
        ("C", (5.33, 0.66), (5.99, 1.31), (5.99, 2.39)),
        ("L", (5.99, 7.57)),
        ("C", (5.99, 8.65), (5.33, 9.30), (4.29, 9.30)),
    ], False, False)]
    p = [
        (stem, (10.56, 10.0), [("L", (10.56, 0.0))], False, False),
        (bar, (10.56, 9.31), [
            ("L", (12.05, 9.31)),
            ("C", (13.20, 9.31), (13.82, 8.55), (13.82, 7.43)),
            ("L", (13.82, 6.41)),
            ("C", (13.82, 5.29), (13.20, 4.58), (12.05, 4.58)),
            ("L", (10.56, 4.58)),
        ], False, False),
    ]
    return [s, t, o, p]


# 種類ごとの、(文字, 板の上の端から行の下の線まで) の列
SIGNS = {
    "330-A": ((kana_strokes, KANA_BASE_A), (stop_strokes, STOP_BASE_A)),
    "330-B": ((kana_strokes, KANA_BASE_B),),
}


def sample_path(start, segments, steps=48):
    points = [Vector(start)]
    for segment in segments:
        a = points[-1].copy()
        if segment[0] == "L":
            points.append(Vector(segment[1]))
            continue
        b, c, d = (Vector(p) for p in segment[1:])
        for i in range(1, steps + 1):
            t = i / steps
            u = 1.0 - t
            points.append(a * u ** 3 + b * (3 * u * u * t) + c * (3 * u * t * t) + d * t ** 3)
    return points


def stroke_pieces(stroke):
    """中心線を、四角と丸い端（どれも凸の、左回りの多角形）に分ける。"""
    half, start, segments, round_start, round_end = stroke
    points = sample_path(start, segments)
    count = len(points)
    closed = (points[0] - points[-1]).length < 1e-9
    directions = [(points[i + 1] - points[i]).normalized() for i in range(count - 1)]

    left, right = [], []
    for i in range(count):
        before = directions[i - 1] if i > 0 else directions[-1 if closed else 0]
        after = directions[i] if i < count - 1 else directions[0 if closed else -1]
        middle = (before + after).normalized()
        offset = Vector((-middle.y, middle.x)) * (half / middle.dot(after))
        left.append(points[i] + offset)
        right.append(points[i] - offset)

    pieces = [[right[i], right[i + 1], left[i + 1], left[i]] for i in range(count - 1)]
    for wanted, center, direction in (
            (round_start, points[0], -directions[0]), (round_end, points[-1], directions[-1])):
        if wanted:
            base = math.atan2(direction.y, direction.x) - math.pi / 2.0
            pieces.append([
                center + Vector((math.cos(base + math.pi * i / 60), math.sin(base + math.pi * i / 60))) * half
                for i in range(61)])
    return pieces


def union_outlines(pieces):
    """重なり合う多角形を1つにまとめ、輪郭（外側は左回り、穴は右回り）を返す。"""
    points, faces = [], []
    for piece in pieces:
        faces.append(list(range(len(points), len(points) + len(piece))))
        points.extend(piece)
    verts, _, triangles, _, _, origins = delaunay_2d_cdt(points, [], faces, 1, 1e-6)
    edges = set()
    for triangle, origin in zip(triangles, origins):
        if origin:
            edges.update((triangle[i], triangle[(i + 1) % 3]) for i in range(3))
    following = {}
    for a, b in edges:
        if (b, a) not in edges:
            assert a not in following, "輪郭が1点で触れ合っている"
            following[a] = b
    outlines = []
    while following:
        first = min(following)
        loop, current = [], first
        while current in following:
            loop.append(verts[current])
            current = following.pop(current)
        assert current == first
        outlines.append(loop)
    return outlines


def simplify(loop, tolerance):
    """閉じた輪郭を、もとの点からのずれが tolerance を超えない範囲で、なるべく少ない点に間引く。

    点の数が同じなら、ずれの2乗の和が小さいほう（丸みが均等に分かれるほう）を選ぶ。
    """
    loop = [p for i, p in enumerate(loop) if (p - loop[i - 1]).length > 1e-6]
    count = len(loop)

    def turn(i):
        return abs((loop[i] - loop[i - 1]).angle_signed(loop[(i + 1) % count] - loop[i]))

    first = max(range(count), key=lambda i: (round(turn(i), 4), -i))    # いちばん鋭い角から始める
    points = loop[first:] + loop[:first + 1]
    best = [(0, 0.0, 0)] + [None] * count       # (点の数, ずれの2乗の和, 1つ前の点)
    for end in range(1, count + 1):
        for start in range(end - 1, -1, -1):
            chord = points[end] - points[start]
            if chord.length < 1e-9:
                continue
            chord.normalize()
            errors = [abs(chord.cross(p - points[start])) for p in points[start + 1:end]]
            worst = max(errors, default=0.0)
            if worst > tolerance * 8.0:
                break
            if worst > tolerance:
                continue
            candidate = (best[start][0] + 1, best[start][1] + sum(e * e for e in errors), start)
            if best[end] is None or candidate < best[end]:
                best[end] = candidate
    result, current = [], count
    while current > 0:
        current = best[current][2]
        result.append(points[current])
    return result[::-1]


def text_outlines(glyphs, base_z):
    """1行の文字の輪郭を、板の表の座標（x, z）で返す。"""
    move = Vector((0.0, base_z))
    result = []
    for strokes in glyphs:
        # 座標の精度が足りるように、cmのまままとめてから m に直す。
        outlines = union_outlines([piece for stroke in strokes for piece in stroke_pieces(stroke)])
        result += [simplify([p * 0.01 + move for p in loop], TOLERANCE) for loop in outlines]
    return result


# ---- メッシュの組み立て ----

class Part:
    """閉じた部品の集まり。面の角ごとに法線を持つ。"""

    def __init__(self):
        self.verts, self.faces, self.materials, self.normals = [], [], [], []
        self.log = []
        self._index = {}

    def begin(self, name):
        # 部品をまたいで頂点を共有しない。
        self._index = {}
        self.log.append([name, len(self.faces)])

    def _vertex(self, co):
        key = tuple(round(c, 7) for c in co)
        if key not in self._index:
            self._index[key] = len(self.verts)
            self.verts.append(tuple(co))
        return self._index[key]

    def triangle(self, corners, material, normals=None):
        a, b, c = (Vector(p) for p in corners)
        if normals is None:
            normals = [(b - a).cross(c - a).normalized()] * 3
        self.faces.append(tuple(self._vertex(p) for p in corners))
        self.materials.append(material)
        self.normals.extend(tuple(n) for n in normals)

    def quad(self, corners, material, normals=None):
        n = normals or [None] * 4
        for i, j, k in ((0, 1, 2), (0, 2, 3)):
            self.triangle([corners[i], corners[j], corners[k]], material, [n[i], n[j], n[k]] if normals else None)

    def strip(self, first, second, material, normals=None):
        """同じ数の点の輪を2つつなぐ。normals は点ごとの法線。"""
        count = len(first)
        for i in range(count):
            j = (i + 1) % count
            self.quad([first[i], first[j], second[j], second[i]], material,
                      [normals[i], normals[j], normals[j], normals[i]] if normals else None)

    def triangle_counts(self):
        ends = [start for _, start in self.log[1:]] + [len(self.faces)]
        counts = {}
        for (name, start), end in zip(self.log, ends):
            counts[name] = counts.get(name, 0) + end - start
        return counts


def triangulate(loops):
    """左回りの外周と内側の輪郭で区切った面を、三角形（左回り）に分ける。"""
    points, edges = [], []
    for loop in loops:
        base, count = len(points), len(loop)
        points.extend(Vector(p) for p in loop)
        edges.extend((base + i, base + (i + 1) % count) for i in range(count))
    verts, _, faces, origins, _, _ = delaunay_2d_cdt(points, edges, [], 1, 1e-7)
    assert len(verts) == len(points), "輪郭どうしが交わっているか、点が重なっている"
    return [[points[origins[i][0]] for i in face] for face in faces]


def inside(point, loop):
    result = False
    for i, a in enumerate(loop):
        b = loop[i - 1]
        if (a.y > point.y) != (b.y > point.y) and point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x:
            result = not result
    return result


def corners(step):
    """板の3つの角で、丸みに点を置く向き（度）。下、右上、左上の順。"""
    return [range(-150 + turn, -29 + turn, step) for turn in (0, 120, 240)]


def plate_loop(inset, angles):
    """板の外形を inset だけ内側へ寄せた輪郭（左回り）と、点ごとの外向きの法線。"""
    half = SIDE / 2.0 - CORNER_R * ROOT3
    centers = ((0.0, SHARP_BOTTOM + CORNER_R * 2.0), (half, PLATE_TOP - CORNER_R), (-half, PLATE_TOP - CORNER_R))
    points, normals = [], []
    for center, corner in zip(centers, angles):
        for angle in corner:
            normal = Vector((math.cos(math.radians(angle)), math.sin(math.radians(angle))))
            points.append(Vector(center) + normal * (CORNER_R - inset))
            normals.append(normal)
    return points, normals


def at(points, y):
    return [(p.x, y, p.y) for p in points]


def add_front(part, outer, white_outer, white_inner, texts):
    """板の表。縁線と文字は、同じ平面を切り分けて色を変える。"""
    for tri in triangulate([outer, white_outer, white_inner] + texts):
        center = (tri[0] + tri[1] + tri[2]) / 3.0
        if not inside(center, white_outer):
            material = RED
        elif not inside(center, white_inner):
            material = WHITE
        else:
            material = WHITE if sum(inside(center, loop) for loop in texts) % 2 else RED
        part.triangle(at(tri, FRONT_Y), material)


def add_plate(part, texts):
    part.begin("板")
    # 丸みの半径が小さい輪郭と、裏で目立たない折り返しの内側は、粗く分ける。
    outer, normals = plate_loop(0.0, corners(15))
    inner, inner_normals = plate_loop(SHEET, corners(20))
    white_outer, _ = plate_loop(RED_EDGE, corners(20))
    white_inner, _ = plate_loop(RED_EDGE + WHITE_LINE, corners(30))
    add_front(part, outer, white_outer, white_inner, texts)
    outward = [(n.x, 0.0, n.y) for n in normals]
    inward = [(-n.x, 0.0, -n.y) for n in inner_normals]
    front, back, sheet = FRONT_Y, FRONT_Y + FLANGE, FRONT_Y + SHEET
    part.strip(at(outer, back), at(outer, front), GRAY, outward)
    for tri in triangulate([outer, inner]):
        if not inside((tri[0] + tri[1] + tri[2]) / 3.0, inner):
            part.triangle(at(reversed(tri), back), GRAY)
    part.strip(at(inner, sheet), at(inner, back), GRAY, inward)
    for tri in triangulate([inner]):
        part.triangle(at(reversed(tri), sheet), GRAY)


def add_prism(part, outline, place, normals=None):
    """左回りの断面 outline を押し出す。place(点, 0か1) で、手前と奥の座標を決める。"""
    count = len(outline)
    for i in range(count):
        j = (i + 1) % count
        part.quad([place(outline[i], 0), place(outline[j], 0), place(outline[j], 1), place(outline[i], 1)], GRAY,
                  normals and normals[i])
    for tri in triangulate([outline]):
        part.triangle([place(p, 1) for p in tri], GRAY)
        part.triangle([place(p, 0) for p in reversed(tri)], GRAY)


def add_rib(part, z, length):
    """裏に口の開いた、溝形の横リブ。断面は (y, z)。"""
    part.begin("リブ")
    front, back, half = FRONT_Y + SHEET - SINK, RIB_BACK_Y, RIB_HEIGHT / 2.0
    t, lip = RIB_WALL, RIB_LIP
    section = [
        (front, -half), (back, -half), (back, -half + lip), (back - t, -half + lip), (back - t, -half + t),
        (front + t, -half + t), (front + t, half - t), (back - t, half - t), (back - t, half - lip),
        (back, half - lip), (back, half), (front, half)]
    add_prism(part, [Vector(p) for p in section],
              lambda p, end: ((end - 0.5) * length, p.x, z + p.y))


def add_band(part, z):
    """柱を後ろから抱き、両わきの耳をリブに留める帯。断面は (x, y)。"""
    part.begin("帯の金具")
    ear_front, ear_back = RIB_BACK_Y - SINK, RIB_BACK_Y + BAND_THICK
    inner = CAP_R - BAND_THICK
    hidden = POLE_R - 2.0 * SINK        # 柱の中に隠れる端
    steps = POLE_SIDES // 2
    arc = [math.pi * i / steps for i in range(steps + 1)]
    outline = [(EAR_X, ear_front), (EAR_X, ear_back), (CAP_R, ear_back)]
    outline += [(CAP_R * math.cos(a), CAP_R * math.sin(a)) for a in arc]
    outline += [(-CAP_R, ear_back), (-EAR_X, ear_back), (-EAR_X, ear_front),
                (-inner, ear_front), (-hidden, 0.0), (hidden, 0.0), (inner, ear_front)]
    normals = [None] * len(outline)
    for i in range(steps):
        a, b = ((math.cos(angle), math.sin(angle), 0.0) for angle in arc[i:i + 2])
        normals[3 + i] = [a, b, b, a]
    add_prism(part, [Vector(p) for p in outline],
              lambda p, end: (p.x, p.y, z + (end - 0.5) * BAND_WIDTH), normals)


def add_bolt(part, x, z):
    part.begin("ボルト")
    base = RIB_BACK_Y + BAND_THICK
    hexagon = [Vector((math.cos(math.pi * i / 3), math.sin(math.pi * i / 3))) * BOLT_R for i in range(6)]
    # 断面は (z, x)。+Y へ押し出す。
    add_prism(part, hexagon, lambda p, end: (x + p.y, base + (BOLT_HEAD if end else -SINK), z + p.x))


def ring(radius, z, sides):
    return [(radius * math.cos(2 * math.pi * i / sides), radius * math.sin(2 * math.pi * i / sides), z)
            for i in range(sides)]


def add_disc(part, points, up):
    # 1点に細い三角形が集まらないように、隣り合う点から順に組む。
    for tri in triangulate([[Vector(p[:2]) for p in points]]):
        tri = tri if up else list(reversed(tri))
        part.triangle([(p.x, p.y, points[0][2]) for p in tri], GRAY)


def add_pole(part):
    part.begin("柱と蓋")
    sides = POLE_SIDES
    radial = ring(1.0, 0.0, sides)
    cap_bottom, dome = PLATE_TOP - 0.002, 0.022
    foot, neck = ring(POLE_R, POLE_BOTTOM, sides), ring(POLE_R, cap_bottom, sides)
    add_disc(part, foot, up=False)
    part.strip(foot, neck, GRAY, radial)
    part.strip(neck, ring(CAP_R, cap_bottom, sides), GRAY)     # 蓋のふち

    def dome_ring(degrees, count):
        """半球をつぶした形の、高さごとの輪。点と法線の組を返す。"""
        t = math.radians(degrees)
        points = ring(CAP_R * math.cos(t), cap_bottom + dome * math.sin(t), count)
        normals = [Vector((x * math.cos(t) / CAP_R, y * math.cos(t) / CAP_R, math.sin(t) / dome)).normalized()
                   for x, y, _ in ring(1.0, 0.0, count)]
        return list(zip(points, normals))

    def dome_triangle(*corners_with_normals):
        points, normals = zip(*corners_with_normals)
        part.triangle(points, GRAY, normals)

    half = sides // 2       # てっぺんに近い輪は、点を半分にする
    low, middle, high = dome_ring(0, sides), dome_ring(35, sides), dome_ring(65, half)
    apex = ((0.0, 0.0, cap_bottom + dome), (0.0, 0.0, 1.0))
    for i in range(sides):
        j = (i + 1) % sides
        dome_triangle(low[i], low[j], middle[j])
        dome_triangle(low[i], middle[j], middle[i])
    for i in range(half):
        j = (i + 1) % half
        a, b, c = middle[2 * i], middle[2 * i + 1], middle[2 * j]
        dome_triangle(a, b, high[i])
        dome_triangle(b, c, high[j])
        dome_triangle(b, high[j], high[i])
        dome_triangle(high[i], high[j], apex)
    return apex[0][2]


def build_lod0(sign):
    part = Part()
    texts = [loop for glyphs, base in SIGNS[sign] for loop in text_outlines(glyphs(), PLATE_TOP - base)]
    clearance = text_clearance(texts)
    print(f"文字と白い縁線のすき間の最小: {clearance * 1000:.1f} mm")
    assert clearance > 0.01, "文字が縁線に近すぎる"

    add_plate(part, texts)
    for from_top, length in RIBS:
        z = PLATE_TOP - from_top
        add_rib(part, z, length)
        add_band(part, z)
        for x in (-BOLT_X, BOLT_X):
            add_bolt(part, x, z)
    top = add_pole(part)
    return part, top


def text_clearance(texts):
    """文字の点から、縁線の内側の3本の直線までの、いちばん短い距離。"""
    inset = RED_EDGE + WHITE_LINE
    return min(min(PLATE_TOP - p.y, (p.y - SHARP_BOTTOM - ROOT3 * abs(p.x)) / 2.0) - inset
               for loop in texts for p in loop)


def build_lod1(top):
    """遠く用。文字と金具は省く。

    全体の大きさをLOD0と同じにするため、板の角は左右と下のいちばん出る所に点を置き、
    柱の半径は蓋と金具に合わせる（八角形なので、この半径で太さの平均が丸い柱に近くなる）。
    """
    part = Part()
    part.begin("板")
    outer, _ = plate_loop(0.0, [(-150, -90, -30), (-30, 0, 45, 90), (90, 135, 180, 210)])
    white_outer, _ = plate_loop(RED_EDGE, corners(60))
    white_inner, _ = plate_loop(RED_EDGE + WHITE_LINE, corners(120))
    add_front(part, outer, white_outer, white_inner, [])
    back = FRONT_Y + FLANGE
    part.strip(at(outer, back), at(outer, FRONT_Y), GRAY)
    for tri in triangulate([outer]):
        part.triangle(at(reversed(tri), back), GRAY)

    part.begin("柱")
    low, high = ring(CAP_R, POLE_BOTTOM, 8), ring(CAP_R, top, 8)
    add_disc(part, low, up=False)
    part.strip(low, high, GRAY, ring(1.0, 0.0, 8))
    add_disc(part, high, up=True)
    return part


# ---- Blenderのデータ ----

def linear(hex_color):
    """16進の色（sRGB）を、BlenderとFBXで使うリニアの値にする。"""
    channels = [((hex_color >> shift) & 255) / 255.0 for shift in (16, 8, 0)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels]


def make_materials():
    materials = []
    for name, color in MATERIALS:
        material = bpy.data.materials.new(name)
        rgba = (*linear(color), 1.0)
        material.diffuse_color = rgba
        if material.node_tree is None:
            material.use_nodes = True
        shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = rgba
        shader.inputs["Roughness"].default_value = 0.5
        shader.inputs["Metallic"].default_value = 0.0
        materials.append(material)
    return materials


def make_object(name, part, materials):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(part.verts, [], part.faces)
    for material in materials:
        mesh.materials.append(material)
    mesh.polygons.foreach_set("material_index", part.materials)
    mesh.normals_split_custom_set(part.normals)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def check(obj, part):
    """閉じているか、裏返りがないか、つぶれた面がないかを確かめる。"""
    mesh = obj.data
    assert not mesh.validate(verbose=True), "不正な面がある"
    count = len(mesh.polygons)
    assert count <= MAX_TRIANGLES[obj.name], f"{obj.name}: 三角形が多すぎる（{count}）"
    assert all(len(p.vertices) == 3 for p in mesh.polygons)
    assert len({tuple(round(c, 6) for c in v.co) for v in mesh.vertices}) == len(mesh.vertices), "重なった頂点がある"
    assert len({i for p in mesh.polygons for i in p.vertices}) == len(mesh.vertices), "使わない頂点がある"
    assert min(p.area for p in mesh.polygons) > 1e-9, "面積のない面がある"

    # どの辺も、2つの面が逆向きに1回ずつ使う = 閉じていて、面の向きがそろっている。
    directed = [(p.vertices[i], p.vertices[(i + 1) % 3]) for p in mesh.polygons for i in range(3)]
    used = set(directed)
    assert len(used) == len(directed) and all((b, a) in used for a, b in used), "開いた辺か、向きの違う面がある"

    # つながった部品ごとの体積が正 = 面が外を向いている。
    group = list(range(len(mesh.vertices)))

    def find(i):
        while group[i] != i:
            group[i] = group[group[i]]
            i = group[i]
        return i

    for a, b in directed:
        group[find(a)] = find(b)
    volumes = {}
    for p in mesh.polygons:
        a, b, c = (mesh.vertices[i].co for i in p.vertices)
        root = find(p.vertices[0])
        volumes[root] = volumes.get(root, 0.0) + a.dot(b.cross(c)) / 6.0
    assert len(volumes) == len(part.log) and min(volumes.values()) > 0.0, "裏返った部品がある"

    corner = mesh.corner_normals
    for p in mesh.polygons:
        for loop in p.loop_indices:
            normal = corner[loop].vector
            assert (normal - Vector(part.normals[loop])).length < 1e-3, "法線が指定と違う"
            assert normal.dot(p.normal) > 0.5, "法線が面の向きと合わない"
    print(f"{obj.name}: 三角形 {count}、頂点 {len(mesh.vertices)}、部品 {len(volumes)}")


def export(path):
    # Unityの「Bake Axis Conversion」なしの設定で、回転が0、大きさが1になる組み合わせ。
    bpy.ops.export_scene.fbx(
        filepath=path, object_types={"MESH"}, use_selection=False, axis_forward="-Z", axis_up="Y",
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
        use_mesh_modifiers=False, mesh_smooth_type="OFF", use_triangles=False, add_leaf_bones=False,
        bake_anim=False, path_mode="STRIP", embed_textures=False)


# ---- 確認画像 ----

def render_previews(fbx_path, folder):
    """書き出したFBXを空のシーンに読み直し、それを写す。"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    lod0, lod1 = bpy.data.objects["StopSign_LOD0"], bpy.data.objects["StopSign_LOD1"]
    scene = bpy.context.scene

    # 裏返った面があれば、穴になって見えるようにする。
    for material in bpy.data.materials:
        material.use_backface_culling = True

    ground = bpy.data.meshes.new("Ground")
    ground.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
    asphalt = bpy.data.materials.new("Ground")
    asphalt.use_nodes = True
    shader = next(n for n in asphalt.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (0.13, 0.13, 0.13, 1.0)
    shader.inputs["Roughness"].default_value = 0.95
    ground.materials.append(asphalt)
    scene.collection.objects.link(bpy.data.objects.new("Ground", ground))

    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs["Color"].default_value = (0.62, 0.74, 0.90, 1.0)
    background.inputs["Strength"].default_value = 0.5
    scene.world = world
    # 表を照らす太陽と、裏を見るための弱い光。
    for name, energy, direction in (("Sun", 2.4, (0.45, 0.8, -0.75)), ("Back", 2.2, (-0.85, -0.45, -0.7))):
        light = bpy.data.lights.new(name, "SUN")
        light.energy, light.angle = energy, 0.02
        sun = bpy.data.objects.new(name, light)
        sun.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(sun)

    camera_data = bpy.data.cameras.new("Camera")
    camera_data.clip_start = 0.01
    camera = bpy.data.objects.new("Camera", camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 64
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"

    middle = 2.16       # 板の中ほどの高さ
    shots = (
        # 名前、カメラの位置、見る所、焦点距離、幅、高さ、写すLOD
        ("front_1_5m", (0, FRONT_Y - 1.5, middle), (0, 0, middle), 58, 800, 800, lod0),
        ("front_text", (0, FRONT_Y - 0.8, 2.23), (0, 0, 2.23), 58, 1200, 800, lod0),
        ("oblique", (-1.0, -1.25, 1.75), (0, 0, 2.12), 55, 800, 900, lod0),
        ("side", (1.6, 0.0, 2.15), (0, 0, 2.15), 65, 800, 800, lod0),
        ("back", (0.55, 1.25, 2.35), (0, 0, 2.15), 55, 800, 800, lod0),
        ("back_bracket", (0.28, 0.42, 2.50), (0, 0, 2.35), 60, 800, 800, lod0),
        ("pole_base", (0.45, -0.75, 0.45), (0, 0, 0.12), 45, 800, 800, lod0),
        ("front_10m", (0, FRONT_Y - 10.0, 1.5), (0, 0, 1.45), 50, 800, 800, lod0),
        ("lod1_10m", (0, FRONT_Y - 10.0, 1.5), (0, 0, 1.45), 50, 800, 800, lod1),
        ("lod1_oblique", (-1.0, -1.25, 1.75), (0, 0, 2.12), 55, 800, 900, lod1),
    )
    for name, position, target, lens, width, height, shown in shots:
        lod0.hide_render, lod1.hide_render = shown is not lod0, shown is not lod1
        camera.location = position
        camera.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
        camera_data.lens = lens
        scene.render.resolution_x, scene.render.resolution_y = width, height
        scene.render.filepath = os.path.join(folder, f"{name}.png")
        bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(args) not in (2, 3) or args[0] not in SIGNS:
        raise SystemExit("使い方: blender --background --factory-startup --python stop_sign.py -- "
                         "<330-A か 330-B> <FBXのパス> [確認画像のフォルダ]")
    fbx_path = os.path.abspath(args[1])
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    materials = make_materials()
    lod0, top = build_lod0(args[0])
    lod1 = build_lod1(top)
    print("LOD0の内訳:", lod0.triangle_counts())
    for name, part in (("StopSign_LOD0", lod0), ("StopSign_LOD1", lod1)):
        check(make_object(name, part, materials), part)
    export(fbx_path)
    print("書き出し:", fbx_path)

    if len(args) == 3:
        folder = os.path.abspath(args[2])
        os.makedirs(folder, exist_ok=True)
        render_previews(fbx_path, folder)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        # Blenderは、スクリプトが失敗しても終了コードを0にするため。
        import traceback
        traceback.print_exc()
        sys.stdout.flush()
        os._exit(1)
