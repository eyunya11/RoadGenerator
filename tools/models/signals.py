"""日本の信号機（灯器、柱、押しボタン）のモデルを一から作り、FBXに書き出す。

使い方（Blender 5.2）:
  blender --background --factory-startup --python tools/models/signals.py -- <種類かall> <出力フォルダ> [確認画像のフォルダ]
出力フォルダには、薄型の灯りの粒の絵 SignalLed.png も書き出す。
種類は MODELS の名前。確認画像のうち、柱と組み合わせた絵は、all のときだけ作る。

座標: Blenderの中では +X が正面から見る人の右、-Y が表（灯りの側）、+Z が上。単位は m。
FBXには Y が上、+Z が表になるように書く。Unity が X を反転して読むと、右と左も正しくなる。
原点は、どのモデルも柱の中心の根元。灯器とボタンは、柱と同じ位置に重ねて置けば、決まった高さに付く。

大きさの決め方:
  箱の高さ、幅、奥行は、前へ傾ける前の値。奥行は、裏の面から表の面まで（ひさしと、裏の金具は含まない）。
  「下の端」は、傾けたあとの箱のいちばん低い点の高さ（ひさしは含まない）。
  腕の長さは、柱の中心から箱の左端まで。
標準値と出典は docs/claude/road_standards.md。人の形とひさしの形は、実物の写真の比率を見て、ここで点を決めた。
"""

import itertools
import math
import os
import struct
import sys
import zlib

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

# ---- 寸法（m） ----

SINK = 0.002                # 接する部品どうしを、面が重ならないようにめり込ませる量
POST_BOTTOM = -0.5
TALL_POST = (0.095, 7.5)    # 半径、高さ
SHORT_POST = (0.055, 4.0)

CAR_ARM, VERTICAL_ARM = 1.5, 0.5
CAR_BOTTOM, VERTICAL_BOTTOM, WALK_BOTTOM = 5.5, 5.0, 3.0
ARM_PIPE_R = 0.021
BAND_R = TALL_POST[0] + 0.006

WALK_BACK_Y = -0.120        # 歩行者用の箱の裏。太い柱の表（-0.095）より前
BUTTON_BACK_Y = -0.105
BUTTON_CENTER = 1.1

# 材質の名前、確認画像の色、確認画像で点けたときに光らせる強さ。モデルの材質は、使うものだけをこの順に並べる。
MATERIALS = {
    "SignalBody": (0xB9BDBE, 0.0),
    "OldSignalBody": (0x8F9A93, 0.0),
    "SignalPost": (0xA9ADAF, 0.0),
    "SignalBlack": (0x101112, 0.0),
    "LampGreen": (0x00A884, 0.90),
    "LampYellow": (0xE8A400, 0.90),
    "LampRed": (0xD01818, 0.90),
    "WalkGreen": (0x00A884, 0.90),
    "WalkRed": (0xD01818, 0.90),
    "WalkFigureGreen": (0xF2F2EC, 0.90),
    "WalkFigureRed": (0xF2F2EC, 0.90),
    "ButtonBox": (0xF0B400, 0.0),
    "ButtonRed": (0xC81414, 0.0),
}
LAMP_ON = {"Green": 0x18E0A8, "Yellow": 0xFFB400, "Red": 0xFF2430}      # 確認画像の、点いた灯りの色
LED_PICTURE = "SignalLed.png"
LIGHTS = [name for name in MATERIALS if name.startswith(("Lamp", "Walk"))]

# 三角形の数の上限（LOD0、LOD1）
CAR_LIMIT, WALK_LIMIT, SMALL_LIMIT = (3000, 150), (2000, 150), (600, 150)


# ---- 平面の図形 ----
# 正面から見た図形は (x, z)、左回りにそろえる。

def direction(degrees):
    return Vector((math.cos(math.radians(degrees)), math.sin(math.radians(degrees))))


def circle(center, radius, sides, start=0.0):
    return [Vector(center) + direction(start + 360.0 * i / sides) * radius for i in range(sides)]


def rounded_rect(center, width, height, radius, steps):
    """角を丸めた四角の点と、点ごとの外向きの法線。steps が0なら、角は丸めない。"""
    points, normals = [], []
    for sx, sz, start in ((1, -1, -90), (1, 1, 0), (-1, 1, 90), (-1, -1, 180)):
        corner = Vector(center) + Vector((sx * (width / 2.0 - radius), sz * (height / 2.0 - radius)))
        for i in range(steps + 1):
            normal = direction(start + (90.0 * i / steps if steps else 45.0))
            points.append(corner + normal * radius if steps else corner)
            normals.append(normal)
    return points, normals


def inside(point, loop):
    result = False
    for i, a in enumerate(loop):
        b = loop[i - 1]
        if (a.y > point.y) != (b.y > point.y) and point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x:
            result = not result
    return result


def middle(tri):
    return (tri[0] + tri[1] + tri[2]) / 3.0


def triangulate(loops, extra=()):
    """輪郭で区切った面を、三角形（左回り）に分ける。extra は、面の中に足す点。"""
    points, edges = [], []
    for loop in loops:
        base, count = len(points), len(loop)
        points.extend(Vector(p) for p in loop)
        edges.extend((base + i, base + (i + 1) % count) for i in range(count))
    points.extend(Vector(p) for p in extra)
    verts, _, faces, origins, _, _ = delaunay_2d_cdt(points, edges, [], 1, 1e-7)
    assert len(verts) == len(points), "輪郭どうしが交わっているか、点が重なっている"
    return [[points[origins[i][0]] for i in face] for face in faces]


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


# ---- 人の形 ----
# 単位は cm、灯りの面の中央が原点。点は (x, z, 角を丸める大きさ) で、右回りに並べる。

def polygon(*points):
    return [Vector(p) for p in points]


def rounded(points):
    """角を丸めた輪郭。丸めは、角から両側の辺へ同じ長さだけ取って、なめらかな曲線でつなぐ。"""
    result = []
    for i, (x, z, radius) in enumerate(points):
        corner = Vector((x, z))
        if radius == 0.0:
            result.append(corner)
            continue
        ends = [Vector(points[j][:2]) - corner for j in (i - 1, (i + 1) % len(points))]
        a, b = (corner + end * min(radius / end.length, 0.48) for end in ends)
        steps = 8
        for k in range(steps + 1):
            t = k / steps
            result.append(a * (1 - t) ** 2 + corner * (2 * t * (1 - t)) + b * t ** 2)
    return result[::-1]


def mirrored(half):
    """右半分の点から、左右が同じ形を作る。最初と最後の点は中央にある。"""
    return rounded(half + [(-x, z, r) for x, z, r in half[-2:0:-1]])


def standing_person():
    """帽子と上着の人が、腕を体から少し離して立つ形。"""
    return mirrored([
        (0.00, 10.95, 0), (1.35, 10.90, 0.45), (1.70, 9.95, 0.3), (2.20, 9.45, 0.12), (1.45, 9.00, 0.15),   # 帽子
        (1.40, 8.30, 0.5), (0.80, 7.55, 0.2), (1.05, 7.15, 0.3), (3.60, 6.60, 0.6), (4.45, 6.05, 0.8),      # 顔、首、肩
        (5.55, 2.40, 0.8), (6.45, -1.60, 0.5), (5.95, -2.70, 0.35), (5.25, -2.60, 0.2), (4.85, -1.55, 0.1),  # 腕、手
        (4.50, -1.40, 0.1), (3.45, 3.15, 0.15), (3.20, 2.70, 0.3), (3.30, -1.45, 0.1), (2.95, -1.60, 0.1),   # わき、上着のすそ
        (2.95, -9.65, 0.2), (3.75, -10.40, 0.4), (3.75, -10.95, 0.3), (1.10, -10.95, 0.25),                 # 脚、靴
        (1.00, -10.30, 0.2), (0.17, -2.55, 0.12), (0.00, -2.45, 0),
    ])


def old_standing_person():
    """腕を体に付けて立つ、細い形。"""
    return mirrored([
        (0.00, 10.50, 0), (0.95, 10.45, 0.3), (1.10, 9.75, 0.1), (1.90, 9.50, 0.1), (1.20, 9.10, 0.1),
        (1.10, 8.30, 0.4), (0.55, 7.55, 0.1), (0.60, 6.95, 0.15), (2.60, 6.60, 0.4), (3.25, 6.20, 0.4),
        (3.10, 0.10, 0.1), (3.00, -0.15, 0.1), (2.50, -0.40, 0.1), (2.40, -0.95, 0.2), (2.00, -1.15, 0.2),
        (2.00, -5.40, 0.5), (1.80, -9.25, 0.1), (2.70, -9.80, 0.3), (2.70, -10.35, 0.2), (0.45, -10.35, 0.1),
        (0.50, -8.40, 0.3), (0.25, -7.00, 0.1), (0.00, -6.90, 0),
    ])


def walking_person():
    """左へ歩く人。"""
    return rounded([
        (-2.15, 10.85, 0.5), (-0.50, 11.00, 0.5), (0.30, 10.15, 0.3), (0.95, 9.30, 0.12), (0.40, 9.10, 0.15),       # 帽子
        (0.15, 7.75, 0.2), (0.55, 7.25, 0.3), (2.65, 6.20, 0.8), (5.30, 5.10, 0.9), (6.25, 4.05, 0.8),              # 背中
        (6.75, 2.40, 0.8), (6.90, -0.20, 0.3), (6.50, -1.00, 0.3), (5.90, -1.05, 0.2), (5.70, -0.55, 0.1),  # 後ろの腕
        (5.20, -0.45, 0.1), (4.70, 2.30, 0.5), (4.40, 3.05, 0.3), (3.30, 3.45, 0.12), (3.70, 1.70, 0.4),            # わき
        (3.80, -0.40, 0.1), (3.45, -0.60, 0.1), (3.80, -3.10, 0.8), (5.20, -6.40, 0.8), (6.85, -9.75, 0.3),  # 後ろの脚
        (4.45, -11.15, 0.3), (4.15, -10.75, 0.1), (4.55, -9.95, 0.1), (3.85, -9.75, 0.1), (2.30, -6.00, 0.8),
        (0.75, -1.95, 0.15), (0.65, -1.95, 0.15), (-1.00, -5.60, 0.8), (-2.00, -9.40, 0.8), (-2.75, -11.15, 0.2),  # 前の脚
        (-5.25, -10.15, 0.2), (-5.05, -9.70, 0.15), (-4.20, -9.50, 0.1), (-4.80, -9.10, 0.1), (-3.60, -4.60, 0.8),
        (-1.75, -0.20, 0.3), (-1.95, 1.75, 0.12), (-4.00, 0.70, 0.8), (-6.00, 0.05, 0.2), (-6.45, 0.40, 0.1),  # 前の腕
        (-7.45, 0.15, 0.15), (-8.15, 0.60, 0.15), (-7.10, 1.30, 0.3), (-4.30, 3.15, 0.8), (-2.55, 5.60, 0.8),
        (-1.70, 7.80, 0.15), (-2.85, 8.45, 0.15), (-2.80, 9.60, 0.1), (-3.15, 10.00, 0.1), (-3.05, 10.30, 0.1),     # 顔
        (-2.45, 10.40, 0.1),
    ])


def old_walking_person():
    return [p * 0.92 for p in walking_person()]


def figure_loop(outline, center, tolerance):
    """人の形の輪郭を、間引いて m に直し、center へ動かす。"""
    return [Vector(center) + p * 0.01 for p in simplify(outline, tolerance * 100.0)]


# ---- メッシュの組み立て ----

class Part:
    """閉じた部品の集まり。面の角ごとに、法線とUVを持つ。"""

    def __init__(self):
        self.verts, self.faces, self.materials, self.normals, self.uvs = [], [], [], [], []
        self.log = []
        self.matrix = Matrix.Identity(4)        # これから足す形にかける、傾きと移動
        self._index = {}

    def begin(self, name):
        # 部品をまたいで頂点を共有しない。
        self._index = {}
        self.log.append((name, len(self.faces)))

    def _vertex(self, co):
        # 計算の誤差（1/1000 mm まで）で、同じ点が2つに分かれないようにする。
        for key in itertools.product(*((round((c - 1e-6) * 1e5), round((c + 1e-6) * 1e5)) for c in co)):
            if key in self._index:
                return self._index[key]
        self._index[tuple(round(c * 1e5) for c in co)] = len(self.verts)
        self.verts.append(tuple(co))
        return len(self.verts) - 1

    def triangle(self, corners, material, normals=None, uvs=((0.0, 0.0),) * 3):
        a, b, c = corners = [self.matrix @ Vector(p) for p in corners]
        if normals is None:
            normals = [(b - a).cross(c - a).normalized()] * 3
        else:
            turn = self.matrix.to_3x3()
            normals = [(turn @ Vector(n)).normalized() for n in normals]
        self.faces.append(tuple(self._vertex(p) for p in corners))
        self.materials.append(material)
        self.normals.extend(tuple(n) for n in normals)
        self.uvs.extend(tuple(uv) for uv in uvs)

    def quad(self, corners, material, normals=None):
        for i, j, k in ((0, 1, 2), (0, 2, 3)):
            self.triangle([corners[i], corners[j], corners[k]], material,
                          [normals[i], normals[j], normals[k]] if normals else None)

    def strip(self, first, second, material, first_normals=None, second_normals=None):
        """同じ数の点の輪を2つつなぐ。法線は点ごと。second_normals を省くと、first_normals と同じ。"""
        second_normals = second_normals or first_normals
        count = len(first)
        for i in range(count):
            j = (i + 1) % count
            self.quad([first[i], first[j], second[j], second[i]], material,
                      [first_normals[i], first_normals[j], second_normals[j], second_normals[i]]
                      if first_normals else None)

    def ranges(self):
        """部品ごとの (名前, 面の始まり, 面の終わり)。"""
        ends = [start for _, start in self.log[1:]] + [len(self.faces)]
        return [(name, start, end) for (name, start), end in zip(self.log, ends)]

    def triangle_counts(self):
        counts = {}
        for name, start, end in self.ranges():
            counts[name] = counts.get(name, 0) + end - start
        return counts


def at(points, y):
    return [(p.x, y, p.y) for p in points]


def leaning(normals, degrees):
    """外向きの法線を、表（+90度）か裏（-90度）へ倒した向き。"""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return [(n.x * c, -s, n.y * c) for n in normals]


def add_face(part, loops, y, material, back=False):
    """平らな面。loops の1つ目が外周で、残りは穴。"""
    for tri in triangulate(loops):
        if not any(inside(middle(tri), loop) for loop in loops[1:]):
            part.triangle(at(reversed(tri) if back else tri, y), material)


def add_shell(part, outline, bands, material):
    """箱の裏と横。outline(寄せる量) は、輪郭の点と法線を返す。

    bands は、裏から表への帯の列。帯は (寄せる量, y, 法線の倒れ) の2つ組。倒れが None なら平らな面にする。
    """
    points, _ = outline(bands[0][0][0])
    add_face(part, [points], bands[0][0][1], material, back=True)
    for (inset_a, y_a, lean_a), (inset_b, y_b, lean_b) in bands:
        (a, normals), (b, _) = outline(inset_a), outline(inset_b)
        if lean_a is None:
            part.strip(at(a, y_a), at(b, y_b), material)
        else:
            part.strip(at(a, y_a), at(b, y_b), material, leaning(normals, lean_a), leaning(normals, lean_b))


def fillet(inset, y, radius, steps, to_front):
    """丸めた縁の帯。横の面から表へ（to_front）か、裏から横の面へ。y は、丸める前の角の位置。"""
    side = -1.0 if to_front else 1.0
    result = []
    for i in range(steps + 1):
        t = 90.0 * i / steps if to_front else 90.0 - 90.0 * i / steps
        c, s = math.cos(math.radians(t)), math.sin(math.radians(t))
        result.append((inset + radius * (1.0 - c), y + side * radius * (s - 1.0), t if to_front else -t))
    return list(zip(result, result[1:]))


def case_bands(depth, step, front_radius, front_steps, back_radius, seam):
    """ふたと胴に分かれた箱の縦の断面。胴は step だけ細く、seam（表からの距離）で段になる。"""
    bands = fillet(step, depth, back_radius, 1, to_front=False)
    bands.append(((step, depth - back_radius, 0.0), (step, seam, 0.0)))
    bands.append(((step, seam, -90.0), (0.0, seam, -90.0)))
    bands.append(((0.0, seam, 0.0), (0.0, front_radius, 0.0)))
    return bands + fillet(0.0, 0.0, front_radius, front_steps, to_front=True)


def add_prism(part, outline, place, material, normals=None):
    """左回りの断面 outline を押し出す。place(点, 0か1) で、手前と奥の座標を決める。"""
    count = len(outline)
    for i in range(count):
        j = (i + 1) % count
        part.quad([place(outline[i], 0), place(outline[j], 0), place(outline[j], 1), place(outline[i], 1)], material,
                  [normals[i], normals[j], normals[j], normals[i]] if normals else None)
    for tri in triangulate([outline]):
        part.triangle([place(p, 1) for p in tri], material)
        part.triangle([place(p, 0) for p in reversed(tri)], material)


def add_block(part, name, x, y, z, material):
    """軸に沿った直方体。x、y、z は、それぞれの両端。"""
    part.begin(name)
    add_prism(part, polygon((x[0], y[0]), (x[1], y[0]), (x[1], y[1]), (x[0], y[1])),
              lambda p, end: (p.x, p.y, z[end]), material)


# 断面の2つの座標と、押し出す向きの、空間での並べ方。
AXES = {"x": lambda u, v, w: (w, u, v), "y": lambda u, v, w: (v, w, u), "z": lambda u, v, w: (u, v, w)}


def add_rod(part, name, axis, center, radius, span, sides, material, smooth=True):
    """軸に沿った丸い棒。center は、断面の座標（AXES の u と v）。smooth でなければ、角のある棒（ボルトの頭）。"""
    part.begin(name)
    place = AXES[axis]
    normals = [place(n.x, n.y, 0.0) for n in circle((0, 0), 1.0, sides)] if smooth else None
    add_prism(part, circle(center, radius, sides), lambda p, end: place(p.x, p.y, span[end]), material, normals)


def add_turned(part, sections, sides, material):
    """+Z を軸にした回転体の側面。sections は、下から上へ、((半径, 高さ, 法線の仰角), (半径, 高さ, 法線の仰角)) の列。"""
    turn = circle((0, 0), 1.0, sides)

    def ring(radius, height):
        return [(p.x * radius, p.y * radius, height) for p in turn]

    def tilt(degrees):
        c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
        return [(p.x * c, p.y * c, s) for p in turn]

    for (r_a, h_a, n_a), (r_b, h_b, n_b) in sections:
        part.strip(ring(r_a, h_a), ring(r_b, h_b), material, tilt(n_a), tilt(n_b))


def add_disc(part, radius, height, sides, material, up=True, rim=90.0):
    """回転体の、上か下のふた。rim は、縁の法線の仰角（90度なら平ら）。"""
    lean, rise = math.cos(math.radians(rim)) / radius, math.sin(math.radians(rim))
    for tri in triangulate([circle((0, 0), radius, sides)]):
        tri = tri if up else tri[::-1]
        part.triangle([(p.x, p.y, height) for p in tri], material,
                      [(p.x * lean, p.y * lean, rise if up else -1.0) for p in tri])


def dome(radius, base, height, angles):
    """半球をつぶした形の断面。angles は、輪を置く角度（0が縁、90がてっぺん）。最後の輪の半径と高さと法線も返す。"""
    def point(degrees):
        c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
        return radius * c, base + height * s, math.degrees(math.atan2(s / height, c / radius))
    points = [point(a) for a in angles]
    return list(zip(points, points[1:])), points[-1]


# ---- 灯りの面 ----

def lens_uv(offset):
    """レンズの中心からのずれ (右, 上) を、UVに直す。中心±半径が 0〜1。"""
    return offset / (2.0 * CAR_LENS) + Vector((0.5, 0.5))


def add_led_lens(part, center, rim, y, material):
    """薄型の灯りの、平らな面。粒は SignalLed.png で描く。"""
    for tri in triangulate([rim]):
        part.triangle(at(tri, y), material, uvs=[lens_uv(p - Vector(center)) for p in tri])


def write_led_picture(path, size=512, rings=9, gap=150):
    """LEDの粒の絵。中心の1個と、まわりの輪に、輪 k なら 6k 個の点を並べる。白が点。
    すき間も少し光らせる。遠くで絵が縮んで点が混ざっても、灯りが暗くならないように。"""
    pitch = size / 2.0 / (rings + 0.5)
    rows = bytearray()
    for row in range(size):
        rows.append(0)          # PNGの、行ごとの圧縮の種類（なし）
        for column in range(size):
            x, y = column + 0.5 - size / 2.0, size / 2.0 - row - 0.5
            ring = min(round(math.hypot(x, y) / pitch), rings)
            # 隣の輪と点がそろって筋に見えないように、奇数の輪は半分ずらす。
            step = 2.0 * math.pi / max(6 * ring, 1)
            start = step / 2.0 if ring % 2 else 0.0
            angle = round((math.atan2(y, x) - start) / step) * step + start
            distance = math.hypot(x - ring * pitch * math.cos(angle), y - ring * pitch * math.sin(angle))
            inside = min(max((pitch * 0.25 - distance) / 2.0 + 0.5, 0.0), 1.0)
            rows.append(round(gap + (255 - gap) * inside))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    with open(path, "wb") as file:
        file.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 0, 0, 0, 0))
                   + chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b""))


def add_grid_lens(part, center, radius, sides, y, pitch, bulge, material):
    """細かい格子の付いた、少しふくらんだガラスの面。ます目ごとに法線を外へ倒し、粒立ちを見せる。"""
    center = Vector(center)
    rim = circle(center, radius, sides)
    limit = radius * math.cos(math.pi / sides) - pitch * 0.30
    count = int(radius / pitch) + 1
    extra = [center + Vector((i, j)) * pitch for i in range(-count, count + 1) for j in range(-count, count + 1)
             if Vector((i, j)).length * pitch < limit]
    for tri in triangulate([rim], extra):
        cell = Vector([(math.floor(c / pitch) + 0.5) * pitch for c in middle(tri) - center])
        corners, normals = [], []
        for p in tri:
            offset = p - center
            corners.append((p.x, y - bulge * (1.0 - (offset.length / radius) ** 2), p.y))
            slope = offset * (2.0 * bulge / radius ** 2) + (offset - cell) / pitch * 1.10
            normals.append((slope.x, -1.0, slope.y))
        part.triangle(corners, material, normals)


def add_round_hole(part, center, radius, hole, sides, depth):
    """丸い灯りのまわりの、奥へすぼまる黒い縁。"""
    outer, inner = circle(center, hole, sides), circle(center, radius, sides)
    lean = math.degrees(math.atan2(hole - radius, depth))
    part.strip(at(outer, 0.0), at(inner, depth), "SignalBlack",
               leaning([-n for n in circle((0, 0), 1.0, sides)], lean))


def add_figure_panel(part, window, loop, y, ground, figure):
    """人の形の面。背景と人は、同じ平面を切り分けて色を変える。"""
    for tri in triangulate([window, loop]):
        part.triangle(at(tri, y), figure if inside(middle(tri), loop) else ground)


def hood_length(longest, drop):
    """ひさしの長さ。drop は、0（いちばん長い所の下の端）から1（根元）まで。先は、S字の曲線で短くなる。"""
    drop = min(max(drop, 0.0), 1.0)
    return longest - (longest - 0.012) * drop * drop * (3.0 - 2.0 * drop)


def add_hood(part, path, thickness, root, flare, outside, underside):
    """ひさし。path は、右下から上を回って左下への (内側の点, 外向きの法線, 長さ) の列。

    root は、箱の中へ差し込む深さ。flare は、先での内側の広がり。厚みは、箱に隠れる根元では0にする。
    """
    part.begin("ひさし")
    rows = []
    for p, n, length in path:
        inner, outer = p + n * flare, p + n * (flare + thickness)
        rows.append(((p.x, root, p.y), (inner.x, -length, inner.y), (outer.x, -length, outer.y)))
    normals = [Vector((n.x, 0.0, n.y)) for _, n, _ in path]
    for (b0, i0, o0), (b1, i1, o1), n0, n1 in zip(rows, rows[1:], normals, normals[1:]):
        part.quad([b0, b1, o1, o0], outside, [n0, n1, n1, n0])
        part.quad([i0, i1, b1, b0], underside, [-n0, -n1, -n1, -n0])
        part.quad([o0, o1, i1, i0], outside)
    base, inner, outer = rows[0]
    part.triangle([base, outer, inner], outside)
    base, inner, outer = rows[-1]
    part.triangle([base, inner, outer], outside)


def add_far_hood(part, path, outside, underside):
    """遠く用のひさし。厚みは根元だけにし、先は1本の線にする。path は add_hood と同じ。"""
    part.begin("ひさし")
    rows = [((p.x, SINK, p.y), (p.x + n.x * 0.006, -length, p.y + n.y * 0.006),
             (p.x + n.x * 0.012, SINK, p.y + n.y * 0.012)) for p, n, length in path]
    for (ib0, f0, ob0), (ib1, f1, ob1) in zip(rows, rows[1:]):
        part.quad([ob0, ob1, f1, f0], outside)
        part.quad([f0, f1, ib1, ib0], underside)
        part.quad([ib0, ib1, ob1, ob0], outside)
    part.triangle([rows[0][2], rows[0][1], rows[0][0]], outside)
    part.triangle([rows[-1][0], rows[-1][1], rows[-1][2]], outside)


def round_hood(center, radius, longest, steps=0):
    """丸い灯りの、ひさしの道筋。灯りの真横までは同じ長さで、7時と5時の辺りで根元に戻る。

    steps を省くと、遠く用の、四角いひさしにする。
    """
    angles = [-54.0 + 288.0 * i / steps for i in range(steps + 1)] if steps else (-45, 45, 135, 225)
    return [(Vector(center) + direction(a) * radius, direction(a),
             hood_length(longest, max(-a, a - 180) / 54.0)) for a in angles]


# ---- 車用の灯器 ----

class CarStyle:
    """車用の灯器の、新旧の違い。寸法は、横型の向きで書く。"""

    def __init__(self, body, length, width, depth, tilt, corner, pipe_gap, hood):
        self.body, self.length, self.width, self.depth = body, length, width, depth
        self.tilt, self.corner = math.radians(tilt), corner
        self.pipe_gap = pipe_gap        # 横型の、上下の腕の間隔の半分
        self.hood = hood                # ひさしの、レンズの中心からの半径、長さ、円弧を分ける数


CAR_LENS = 0.150            # 車用のレンズの半径
LID = 0.016                 # 薄型の、ふたの厚み
LED = CarStyle("SignalBody", 1.25, 0.44, 0.10, 10.0, 0.030, 0.130, (0.181, 0.22, 56))
OLD = CarStyle("OldSignalBody", 1.25, 0.45, 0.20, 5.0, 0.080, 0.130, (0.170, 0.30, 40))


class CarHead:
    """車用の灯器1つの置き方。箱の表の中央を原点にした座標から、柱の根元を原点にした座標への変換を持つ。"""

    def __init__(self, style, vertical):
        self.style, self.vertical = style, vertical
        self.size = (style.width, style.length) if vertical else (style.length, style.width)
        step = style.length / 3.0
        if vertical:
            self.lamps = [((0.0, step), "LampRed"), ((0.0, 0.0), "LampYellow"), ((0.0, -step), "LampGreen")]
        else:
            self.lamps = [((-step, 0.0), "LampGreen"), ((0.0, 0.0), "LampYellow"), ((step, 0.0), "LampRed")]
        self.arm = VERTICAL_ARM if vertical else CAR_ARM
        self.pipe_gap = style.length * 0.30 if vertical else style.pipe_gap
        self.x = self.arm + self.size[0] / 2.0

        # 箱の裏が、傾いても腕の管に当たらない所まで前へ出す。
        c, s = math.cos(style.tilt), math.sin(style.tilt)
        back = -(ARM_PIPE_R + 0.012 + self.pipe_gap * s / c)
        self.z = (VERTICAL_BOTTOM if vertical else CAR_BOTTOM) + self.lowest()
        self.matrix = Matrix.Translation((self.x, back - style.depth / c, self.z)) @ Matrix.Rotation(style.tilt, 4, "X")

        self.back_y = lambda z: back - (z - self.z) * s / c     # 高さ z での、箱の裏の y

    def bands(self):
        if self.style is LED:
            # 胴だけ。表には、3枚のふたが付く。
            return fillet(0.006, self.style.depth, 0.010, 1, to_front=False) + [
                ((0.006, self.style.depth - 0.010, 0.0), (0.006, LID, 0.0))]
        return case_bands(self.style.depth, 0.006, 0.018, 2, 0.016, 0.060)

    def lowest(self):
        """箱の中央から、傾けたあとのいちばん低い点までの深さ。"""
        c, s = math.cos(self.style.tilt), math.sin(self.style.tilt)
        edges = [edge for band in self.bands() for edge in band] + [(0.004, 0.0, 0.0), (0.0, 0.004, 0.0)]
        return max((self.size[1] / 2.0 - inset) * c - y * s for inset, y, _ in edges)


def add_car_mount(part, head):
    """腕と、柱に巻く帯と、灯器の裏の金具。"""
    material = "SignalBody"
    inner_end = head.x + (0.05 if head.vertical else 0.27)
    brackets = (head.x,) if head.vertical else (head.x - 0.22, head.x + 0.22)
    for side in (-1, 1):
        z = head.z + side * head.pipe_gap
        add_rod(part, "腕", "x", (0.0, z), ARM_PIPE_R, (0.080, inner_end), 12, material)
        if head.style is OLD:       # 薄型は、レンズの輪とひさしに三角形を回すため、小さな部品を省く
            add_rod(part, "腕の受け", "x", (0.0, z), ARM_PIPE_R + 0.008, (0.085, 0.150), 10, material)
            add_rod(part, "ボルト", "y", (z, -0.119), 0.009, (-0.023, 0.023), 6, material, smooth=False)
        add_rod(part, "柱の帯", "z", (0.0, 0.0), BAND_R, (z - 0.030, z + 0.030), 24 if head.style is OLD else 16,
                material)
        # 帯を締める耳。灯器と反対の側に出す。
        add_block(part, "帯の耳", (-0.135, -0.090), (-0.014, 0.014), (z - 0.026, z + 0.026), material)
        for x in brackets:
            low, high = z - 0.036, z + 0.036
            section = polygon((head.back_y(low) - 0.004, low), (0.030, low), (0.030, high),
                              (head.back_y(high) - 0.004, high))
            for shift in (-0.026, 0.026) if head.style is OLD else (0.0,):
                part.begin("灯器の金具")
                add_prism(part, section, lambda p, end: (x + shift + (end - 0.5) * 0.006, p.x, p.y), material)
    # 上下の腕をつなぐ縦の板
    ties = (0.30,) if head.vertical else (0.42, 1.02)
    for x in ties:
        add_block(part, "腕のつなぎ", (x - 0.018, x + 0.018), (-0.004, 0.004),
                  (head.z - head.pipe_gap, head.z + head.pipe_gap), material)
    part.matrix = head.matrix
    for x in brackets:
        reach = head.pipe_gap / math.cos(head.style.tilt) + 0.039
        drop = head.style.depth * math.tan(head.style.tilt)     # 腕の中央の高さは、傾いた裏の面ではこれだけ下になる
        add_block(part, "灯器の裏の板", (x - head.x - 0.045, x - head.x + 0.045),
                  (head.style.depth - SINK, head.style.depth + 0.006), (-reach - drop, reach - drop), material)
    part.matrix = Matrix.Identity(4)


def add_led_lid(part, head, center, lamp):
    """薄型の、灯り1つ分のふた。レンズのまわりに、箱と同じ色の輪が出っ張る。"""
    style, sides = head.style, 64
    width, height = head.size
    pitch = style.length / 3.0
    size = (width, pitch - 0.005) if head.vertical else (pitch - 0.005, height)

    def outline(inset):
        return rounded_rect(center, size[0] - inset * 2, size[1] - inset * 2, style.corner - inset, 3)

    part.begin("箱")
    front, back = 0.004, LID + 0.004        # 胴の中へめり込ませる
    add_shell(part, outline, [((0.0, back, 0.0), (0.0, front, 0.0)), ((0.0, front, 45.0), (front, 0.0, 45.0))],
              style.body)
    hole, lip, lens = (circle(center, r, sides) for r in (0.176, 0.163, CAR_LENS))
    add_face(part, [outline(front)[0], hole], 0.0, style.body)
    outward = circle((0, 0), 1.0, sides)
    part.strip(at(hole, 0.0), at(lip, -0.008), style.body, leaning(outward, 50))
    part.strip(at(lip, -0.008), at(lens, 0.004), style.body, leaning([-n for n in outward], 45))
    add_led_lens(part, center, lens, 0.004, lamp)
    x, z = center[0], center[1] - size[1] / 2.0
    add_block(part, "ふたの留め具", (x - 0.022, x + 0.022), (-0.008, 0.010), (z + 0.006, z + 0.024), style.body)


def build_car(style, vertical):
    head, part = CarHead(style, vertical), Part()
    width, height = head.size
    is_led = style is LED

    def outline(inset):
        return rounded_rect((0, 0), width - inset * 2, height - inset * 2, style.corner - inset, 3 if is_led else 5)

    part.matrix = head.matrix
    part.begin("箱")
    bands = head.bands()
    add_shell(part, outline, bands, style.body)
    front, _ = outline(bands[-1][1][0])
    if is_led:
        add_face(part, [front], LID, style.body)
        for center, lamp in head.lamps:
            add_led_lid(part, head, center, lamp)
    else:
        sides, hole, depth = 40, CAR_LENS + 0.010, 0.018
        add_face(part, [front] + [circle(center, hole, sides) for center, _ in head.lamps], 0.0, style.body)
        for center, lamp in head.lamps:
            add_round_hole(part, center, CAR_LENS, hole, sides, depth)
            add_grid_lens(part, center, CAR_LENS, sides, depth, 0.0205, 0.008, lamp)
    for center, _ in head.lamps:
        add_hood(part, round_hood(center, *style.hood), 0.003, 0.004, 0.0 if is_led else 0.010,
                 style.body, "SignalBlack")
    part.matrix = Matrix.Identity(4)
    add_car_mount(part, head)
    return part, build_far_car(head), head


def build_far_car(head):
    """遠く用。粒と金具は省き、灯りは同じ広さの八角形にする。"""
    style, part, sides = head.style, Part(), 8
    grow = math.sqrt(2.0 * math.pi / (sides * math.sin(2.0 * math.pi / sides)))     # 円と面積をそろえる

    def outline(_):
        return rounded_rect((0, 0), *head.size, 0.0, 0)

    part.matrix = head.matrix
    part.begin("箱")
    add_shell(part, outline, [((0.0, style.depth, None), (0.0, 0.0, None))], style.body)
    holes = [circle(center, CAR_LENS * grow, sides, 22.5) for center, _ in head.lamps]
    add_face(part, [outline(0)[0]] + holes, 0.0, style.body)
    for (center, lamp), rim in zip(head.lamps, holes):
        if style is LED:
            add_led_lens(part, center, rim, 0.0, lamp)
        else:
            add_face(part, [rim], 0.0, lamp)
    for center, _ in head.lamps:
        # 辺が3本しかないので、辺の中ほどがレンズにかからないように、半径を広げる。
        add_far_hood(part, round_hood(center, CAR_LENS + 0.065, style.hood[1]), style.body, "SignalBlack")
    part.matrix = Matrix.Identity(4)
    for side in (-1, 1):
        z = head.z + side * head.pipe_gap
        # 四角い管。太さの平均を丸い管に合わせる。
        add_rod(part, "腕", "x", (0.0, z), ARM_PIPE_R * 1.2, (0.0, head.x), 4, "SignalBody", smooth=False)
    return part


# ---- 歩行者用の灯器 ----

class WalkStyle:
    def __init__(self, body, width, height, depth, corner, window, gap, hood, colors, people):
        self.body, self.width, self.height, self.depth, self.corner = body, width, height, depth, corner
        self.window, self.gap = window, gap     # 灯りの面の一辺と、上下の灯りの中心の間隔
        self.hood = hood                        # ひさしの長さ
        self.colors, self.people = colors, people       # 上の段と下の段の、(背景, 人) の材質と、人の形


NEW_WALK = WalkStyle("SignalBody", 0.36, 0.67, 0.12, 0.055, 0.240, 0.307, 0.11,
                     (("SignalBlack", "WalkRed"), ("SignalBlack", "WalkGreen")), (standing_person, walking_person))
OLD_WALK = WalkStyle("OldSignalBody", 0.38, 0.73, 0.22, 0.060, 0.250, 0.348, 0.16,
                     (("WalkRed", "WalkFigureRed"), ("WalkGreen", "WalkFigureGreen")),
                     (old_standing_person, old_walking_person))


def walk_hood(style, center, near):
    """歩行者用の、上と左右を囲む角の丸いひさしの道筋。横は、S字の曲線で下へ行くほど短い。"""
    half = style.window / 2.0 + 0.015
    if not near:
        points = [(half, -half, 1, 0), (half, half, 0.7, 0.7), (-half, half, -0.7, 0.7), (-half, -half, -1, 0)]
        points = [(Vector((x, z)), Vector((nx, nz))) for x, z, nx, nz in points]
    else:
        corners, normals = rounded_rect((0, 0), half * 2, half * 2, 0.040, 5)
        heights = [half * h for h in (-0.90, -0.72, -0.54, -0.36, -0.18, 0.05, 0.35)]
        points = ([(Vector((half, z)), Vector((1, 0))) for z in heights] + list(zip(corners[6:18], normals[6:18]))
                  + [(Vector((-half, z)), Vector((-1, 0))) for z in reversed(heights)])
    return [(Vector(center) + p, n, hood_length(style.hood, 0.44 - p.y / half * 0.64)) for p, n in points]


def add_pole_bracket(part, z, back, half_height, material):
    """箱の裏と柱をつなぐ金具。太さ0.19と0.11のどちらの柱にも届く。

    細い柱に巻く帯は、太い柱では中に隠れる。
    """
    reach = -0.040      # 細い柱の面（x が0.03の所で -0.046）より奥
    add_block(part, "箱の裏の板", (-0.055, 0.055), (back - SINK, back + 0.006),
              (z - half_height - 0.012, z + half_height + 0.012), material)
    for x in (-0.027, 0.027):
        add_block(part, "柱への金具", (x - 0.003, x + 0.003), (back + 0.004, reach),
                  (z - half_height, z + half_height), material)
    add_block(part, "柱への金具", (-0.025, 0.025), (back + 0.003, reach - 0.002), (z - 0.003, z + 0.003), material)
    add_rod(part, "細い柱の帯", "z", (0.0, 0.0), SHORT_POST[0] + 0.004,
            (z - half_height + 0.008, z + half_height - 0.008), 24, material)


def build_walk(style):
    part = Part()
    is_new = style is NEW_WALK
    front_y = WALK_BACK_Y - style.depth
    centers = [(0.0, style.gap / 2.0), (0.0, -style.gap / 2.0)]
    part.matrix = Matrix.Translation((0.0, front_y, WALK_BOTTOM + style.height / 2.0))
    depth = 0.012
    seam = 0.045 if is_new else 0.080
    bands = case_bands(style.depth, 0.006, 0.020, 3, 0.020, seam)

    def outline(inset):
        return rounded_rect((0, 0), style.width - inset * 2, style.height - inset * 2, style.corner - inset, 6)

    part.begin("箱")
    add_shell(part, outline, bands, style.body)
    windows = [rounded_rect(center, style.window, style.window, 0.022, 4) for center in centers]
    frames = [rounded_rect(center, style.window + 0.012, style.window + 0.012, 0.028, 4)[0] for center in centers]
    add_face(part, [outline(bands[-1][1][0])[0]] + frames, 0.0, style.body)
    for center, (window, normals), frame, (ground, figure), person in zip(
            centers, windows, frames, style.colors, style.people):
        part.strip(at(frame, 0.0), at(window, depth), "SignalBlack", leaning([-n for n in normals], 26.6))
        add_figure_panel(part, window, figure_loop(person(), center, 0.00015), depth, ground, figure)
    for center in centers:
        add_hood(part, walk_hood(style, center, near=True), 0.003, 0.004, 0.0, style.body, "SignalBlack")
    # ふたの、右のちょうつがいと左の留め具
    for side in (-1, 1):
        for z in (-0.30, 0.30):
            x, z, half = side * style.width / 2.0, z * style.height, 0.030 if side > 0 else 0.018
            add_block(part, "ふたの金具", (min(x * 0.96, x + side * 0.012), max(x * 0.96, x + side * 0.012)),
                      (seam - 0.018, seam + 0.018), (z - half, z + half), style.body)
    part.matrix = Matrix.Identity(4)
    for fraction in (0.2, 0.8):
        add_pole_bracket(part, WALK_BOTTOM + style.height * fraction, WALK_BACK_Y, 0.040, "SignalBody")
    return part, build_far_walk(style, front_y)


def build_far_walk(style, front_y):
    part = Part()
    part.matrix = Matrix.Translation((0.0, front_y, WALK_BOTTOM + style.height / 2.0))

    def outline(_):
        return rounded_rect((0, 0), style.width, style.height, 0.0, 0)

    part.begin("箱")
    add_shell(part, outline, [((0.0, style.depth, None), (0.0, 0.0, None))], style.body)
    centers = [(0.0, style.gap / 2.0), (0.0, -style.gap / 2.0)]
    windows = [rounded_rect(center, style.window, style.window, 0.0, 0)[0] for center in centers]
    add_face(part, [outline(0)[0]] + windows, 0.0, style.body)
    for center, window, (ground, figure), person in zip(centers, windows, style.colors, style.people):
        add_figure_panel(part, window, figure_loop(person(), center, 0.0070), 0.0, ground, figure)
    for center in centers:
        add_far_hood(part, walk_hood(style, center, near=False), style.body, "SignalBlack")
    part.matrix = Matrix.Identity(4)
    add_block(part, "柱への金具", (-0.030, 0.030), (WALK_BACK_Y - SINK, -0.040),
              (WALK_BOTTOM + style.height * 0.16, WALK_BOTTOM + style.height * 0.84), "SignalBody")
    return part


# ---- 押しボタンの箱 ----

def build_button():
    width, height, depth = 0.14, 0.25, 0.10
    front_y = BUTTON_BACK_Y - depth
    part = Part()
    part.matrix = Matrix.Translation((0.0, front_y, BUTTON_CENTER))

    def outline(inset):
        return rounded_rect((0, 0), width - inset * 2, height - inset * 2, 0.016 - inset, 3)

    part.begin("箱")
    bands = [((0.0, depth, 0.0), (0.0, 0.007, 0.0))] + fillet(0.0, 0.0, 0.007, 2, to_front=True)
    add_shell(part, outline, bands, "ButtonBox")
    # 上に、表示の出る黒い窓（文字は入れない）。下に、輪で囲んだ赤いボタン。
    window, normals = rounded_rect((0, 0.058), 0.098, 0.058, 0.005, 2)
    frame, _ = rounded_rect((0, 0.058), 0.104, 0.064, 0.008, 2)
    button, sides = Vector((0, -0.048)), 28
    add_face(part, [outline(0.007)[0], frame, circle(button, 0.041, sides)], 0.0, "ButtonBox")
    part.strip(at(frame, 0.0), at(window, 0.004), "SignalBlack", leaning([-n for n in normals], 37))
    add_face(part, [window], 0.004, "SignalBlack")

    # 回転体の軸（+Z）を、箱の表の向き（-Y）に合わせる。
    part.matrix = (Matrix.Translation((button.x, front_y, BUTTON_CENTER + button.y))
                   @ Matrix.Rotation(math.radians(90.0), 4, "X"))
    add_turned(part, [((0.041, 0.0, 0.0), (0.040, 0.009, 0.0)), ((0.040, 0.009, 60.0), (0.036, 0.011, 90.0)),
                      ((0.036, 0.011, 150.0), (0.031, 0.003, 150.0))], sides, "SignalBlack")
    curve, (radius, top, lean) = dome(0.030, 0.012, 0.005, (0, 25, 60))
    add_turned(part, [((0.031, 0.003, 0.0), (0.030, 0.012, 0.0))] + curve, sides, "ButtonRed")
    add_disc(part, radius, top, sides, "ButtonRed", rim=lean)
    part.matrix = Matrix.Identity(4)
    for x in (-0.027, 0.027):
        add_block(part, "柱への金具", (x - 0.003, x + 0.003), (BUTTON_BACK_Y - SINK, -0.040),
                  (BUTTON_CENTER - 0.07, BUTTON_CENTER + 0.07), "SignalBody")

    far = Part()
    far.matrix = Matrix.Translation((0.0, front_y, BUTTON_CENTER))
    far.begin("箱")

    def far_outline(_):
        return rounded_rect((0, 0), width, height, 0.0, 0)

    add_shell(far, far_outline, [((0.0, depth, None), (0.0, 0.0, None))], "ButtonBox")
    window = rounded_rect((0, 0.058), 0.104, 0.064, 0.0, 0)[0]
    rim, top = circle(button, 0.034, 10), circle(button, 0.028, 10)
    add_face(far, [far_outline(0)[0], window, rim], 0.0, "ButtonBox")
    add_face(far, [window], 0.0, "SignalBlack")
    far.strip(at(rim, 0.0), at(top, -0.016), "ButtonRed")
    add_face(far, [top], -0.016, "ButtonRed")
    far.matrix = Matrix.Identity(4)
    add_block(far, "柱への金具", (-0.030, 0.030), (BUTTON_BACK_Y - SINK, -0.040),
              (BUTTON_CENTER - 0.05, BUTTON_CENTER + 0.05), "SignalBody")
    return part, far


# ---- 柱 ----

def build_post(radius, height):
    material, sides = "SignalPost", 28
    part = Part()
    part.begin("柱と先のキャップ")
    lip = radius + 0.004
    rise = radius * 0.35
    base = height - rise * math.sin(math.radians(63))       # いちばん上の面が、ちょうど height になる高さ
    cap_bottom = base - 0.040
    curve, (top_radius, top, lean) = dome(lip, base, rise, (0, 32, 63))
    add_disc(part, radius, POST_BOTTOM, sides, material, up=False)
    add_turned(part, [((radius, POST_BOTTOM, 0.0), (radius, cap_bottom, 0.0)),
                      ((radius, cap_bottom, -90.0), (lip, cap_bottom, -90.0)),
                      ((lip, cap_bottom, 0.0), (lip, base, 0.0))] + curve, sides, material)
    add_disc(part, top_radius, top, sides, material, rim=lean)

    part.begin("根元のふた")
    foot, neck, sides = radius + 0.055, radius + 0.012, 32
    add_disc(part, foot, -0.030, sides, material, up=False)
    add_turned(part, [((foot, -0.030, 0.0), (foot, 0.030, 0.0)), ((foot, 0.030, 0.0), (neck, 0.075, 50.0)),
                      ((neck, 0.075, 0.0), (neck, 0.110, 0.0))], sides, material)
    add_disc(part, neck, 0.110, sides, material)

    far = Part()
    sides = 12
    add_rod(far, "柱", "z", (0.0, 0.0), radius, (POST_BOTTOM, top), sides, material)
    far.begin("根元のふた")
    add_disc(far, foot, -0.030, sides, material, up=False)
    add_turned(far, [((foot, -0.030, 0.0), (foot, 0.030, 0.0)), ((foot, 0.030, 30.0), (radius * 0.9, 0.100, 30.0))],
               sides, material)
    add_disc(far, radius * 0.9, 0.100, sides, material)
    return part, far


# ---- モデルの一覧 ----

def car(style, vertical):
    def build():
        near, far, _ = build_car(style, vertical)
        return near, far
    build.head = CarHead(style, vertical)
    return build


# 名前: (作る関数, 三角形の上限)
MODELS = {
    "SignalTallPost": (lambda: build_post(*TALL_POST), SMALL_LIMIT),
    "SignalShortPost": (lambda: build_post(*SHORT_POST), SMALL_LIMIT),
    "CarSignal": (car(LED, False), CAR_LIMIT),
    "CarSignalVertical": (car(LED, True), CAR_LIMIT),
    "WalkSignal": (lambda: build_walk(NEW_WALK), WALK_LIMIT),
    "OldCarSignal": (car(OLD, False), CAR_LIMIT),
    "OldCarSignalVertical": (car(OLD, True), CAR_LIMIT),
    "OldWalkSignal": (lambda: build_walk(OLD_WALK), WALK_LIMIT),
    "PushButton": (build_button, SMALL_LIMIT),
}


# ---- Blenderのデータ ----

def linear(hex_color):
    """16進の色（sRGB）を、BlenderとFBXで使うリニアの値にする。"""
    channels = [((hex_color >> shift) & 255) / 255.0 for shift in (16, 8, 0)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels]


def shader_of(material):
    if material.node_tree is None:
        material.use_nodes = True
    return next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def make_material(name):
    material = bpy.data.materials.new(name)
    rgba = (*linear(MATERIALS[name][0]), 1.0)
    material.diffuse_color = rgba
    shader = shader_of(material)
    shader.inputs["Base Color"].default_value = rgba
    shader.inputs["Roughness"].default_value = 0.5
    shader.inputs["Metallic"].default_value = 0.0
    return material


def make_object(name, part, names, materials):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(part.verts, [], part.faces)
    for material in materials:
        mesh.materials.append(material)
    mesh.polygons.foreach_set("material_index", [names.index(m) for m in part.materials])
    if any(u or v for u, v in part.uvs):        # 絵を貼る面があるモデルだけ
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", [c for uv in part.uvs for c in uv])
    mesh.normals_split_custom_set(part.normals)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def export(path):
    # Unityの「Bake Axis Conversion」なしの設定で、回転が0、大きさが1になる組み合わせ。
    bpy.ops.export_scene.fbx(
        filepath=path, object_types={"MESH"}, use_selection=False, axis_forward="-Z", axis_up="Y",
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
        use_mesh_modifiers=False, mesh_smooth_type="OFF", use_triangles=False, add_leaf_bones=False,
        bake_anim=False, path_mode="STRIP", embed_textures=False)


# ---- 検査 ----

def check(obj, part, limit):
    """閉じているか、裏返りがないか、つぶれた面がないかを確かめる。"""
    mesh = obj.data
    assert not mesh.validate(verbose=True), "不正な面がある"
    count = len(mesh.polygons)
    print(f"{obj.name}: 三角形 {count}（上限 {limit}）、頂点 {len(mesh.vertices)}、部品 {len(part.log)}")
    print("  内訳:", part.triangle_counts())
    assert count <= limit, f"{obj.name}: 三角形が多すぎる（{count}）"
    assert len({i for p in mesh.polygons for i in p.vertices}) == len(mesh.vertices), "使わない頂点がある"
    assert min(p.area for p in mesh.polygons) > 1e-9, "面積のない面がある"

    # どの辺も、2つの面が逆向きに1回ずつ使う = 閉じていて、面の向きがそろっている。
    directed = [(p.vertices[i], p.vertices[(i + 1) % 3]) for p in mesh.polygons for i in range(3)]
    used = set(directed)
    assert len(used) == len(directed) and all((b, a) in used for a, b in used), "開いた辺か、向きの違う面がある"

    # 部品ごとの体積が正 = 面が外を向いている。
    for name, start, end in part.ranges():
        volume = 0.0
        for face in part.faces[start:end]:
            a, b, c = (Vector(part.verts[i]) for i in face)
            volume += a.dot(b.cross(c)) / 6.0
        assert volume > 0.0, f"裏返った部品がある（{name}）"

    corner = mesh.corner_normals
    least = 1.0
    for p in mesh.polygons:
        for loop in p.loop_indices:
            normal = corner[loop].vector
            assert (normal - Vector(part.normals[loop])).length < 1e-3, "法線が指定と違う"
            least = min(least, normal.dot(p.normal))
    assert least > 0.5, "法線が面の向きと合わない"
    print(f"  面の向き: 部品はすべて閉じていて外向き。法線は面の角 {len(mesh.loops)} か所で指定どおり、"
          f"面とのずれは最大 {math.degrees(math.acos(min(1.0, least))):.0f} 度")


def triangles_of(obj):
    mesh = obj.data
    return [[obj.matrix_world @ mesh.vertices[i].co for i in p.vertices] for p in mesh.polygons]


def overlap_area(first, second):
    """同じ平面にある三角形2つの、重なりの広さ。"""
    normal = (first[1] - first[0]).cross(first[2] - first[0]).normalized()
    side = (first[1] - first[0]).normalized()
    up = normal.cross(side)
    clip = [Vector((p.dot(side), p.dot(up))) for p in first]
    shape = [Vector((p.dot(side), p.dot(up))) for p in second]
    for i in range(3):
        a, edge = clip[i], clip[(i + 1) % 3] - clip[i]
        result = []
        for j, p in enumerate(shape):
            q = shape[j - 1]
            dp, dq = edge.cross(p - a), edge.cross(q - a)
            if (dp >= 0.0) != (dq >= 0.0):
                result.append(q + (p - q) * (dq / (dq - dp)))
            if dp >= 0.0:
                result.append(p)
        shape = result
        if len(shape) < 3:
            return 0.0
    return abs(sum(shape[i - 1].cross(p) for i, p in enumerate(shape))) / 2.0


def check_flicker(name, triangles):
    """同じ向きで、0.3 mm以内に重なる面（ちらつく面）がないことを確かめる。"""
    flat = [p for tri in triangles for p in tri]
    tree = BVHTree.FromPolygons(flat, [(i, i + 1, i + 2) for i in range(0, len(flat), 3)], epsilon=0.0003)
    normals = [(t[1] - t[0]).cross(t[2] - t[0]).normalized() for t in triangles]
    for i, j in tree.overlap(tree):
        if i >= j or normals[i].dot(normals[j]) < 0.9998:
            continue
        a, b = triangles[i], triangles[j]
        if max(abs(normals[i].dot(p - a[0])) for p in b) > 0.0003:
            continue
        area = overlap_area(a, b)
        assert area < 1e-7, f"{name}: 重なってちらつく面がある（{middle(a)}、{area * 1e6:.2f} mm2）"


def spread(points, axis):
    values = [p.dot(axis) for p in points]
    return max(values) - min(values)


def measure(name, obj, part):
    """FBXから読み直したモデルの、向き、大きさ、灯りを確かめて、書き出す。"""
    triangles = triangles_of(obj)
    names = [m.name for m in obj.data.materials]
    print(f"  材質の順: {names}")
    points = [p for tri in triangles for p in tri]
    low = [min(p[i] for p in points) for i in range(3)]
    high = [max(p[i] for p in points) for i in range(3)]
    print("  全体: " + "、".join(f"{axis} {a:.3f}〜{b:.3f}" for axis, a, b in zip("xyz", low, high)))
    for i in range(3):
        values = [v[i] for v in part.verts]
        assert abs(min(values) - low[i]) < 1e-4 and abs(max(values) - high[i]) < 1e-4, "FBXで大きさか向きが変わった"

    head = getattr(MODELS[name][0], "head", None)
    turn = head.matrix.to_3x3() if head else Matrix.Identity(3)
    right, inward, up = (turn @ Vector(axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1)))
    box = [Vector(part.verts[i]) for title, start, end in part.ranges() if title == "箱"
           for face in part.faces[start:end] for i in face]
    if name == "PushButton":        # ボタンの出っ張りを除く
        box = [p for p in box if p.y > BUTTON_BACK_Y - 0.1001]
    if box:
        print(f"  箱: 幅 {spread(box, right):.3f}、高さ {spread(box, up):.3f}、奥行 {spread(box, inward):.3f}、"
              f"左端 {min(p.x for p in box):.3f}、下の端 {min(p.z for p in box):.3f}、上の端 {max(p.z for p in box):.3f}、"
              f"裏の端の y {max(p.y for p in box):.3f}")

    lights = [m for m in names if m in LIGHTS]
    if not lights:
        return
    corners = {m: [] for m in lights}
    faces = {m: [] for m in lights}
    for polygon_, tri in zip(obj.data.polygons, triangles):
        material = names[polygon_.material_index]
        if material in corners:
            corners[material] += tri
            faces[material].append(tri)
    centers = {m: sum(ps, Vector()) / len(ps) for m, ps in corners.items()}
    for m in lights:
        print(f"  {m}: 幅 {spread(corners[m], right):.3f}、高さ {spread(corners[m], up):.3f}、"
              f"中央 x {centers[m].x:.3f}、z {centers[m].z:.3f}")
    if head and head.vertical:
        assert centers["LampRed"].z > centers["LampYellow"].z > centers["LampGreen"].z, "灯りの順が違う"
    elif head:
        assert centers["LampGreen"].x < centers["LampYellow"].x < centers["LampRed"].x, "灯りの順が違う"
    else:
        assert centers["WalkRed"].z > centers["WalkGreen"].z, "灯りの順が違う"

    if head and head.style is LED:
        # 灯りの面のUVが、正面から見た位置と合い、ほかの面では0なこと。
        lens_centers = {lamp: head.matrix @ Vector((x, 0.0, z)) for (x, z), lamp in head.lamps}
        uvs = obj.data.uv_layers.active.data
        for polygon_, tri in zip(obj.data.polygons, triangles):
            material = names[polygon_.material_index]
            for loop, p in zip(polygon_.loop_indices, tri):
                offset = p - lens_centers[material] if material in lens_centers else None
                wanted = lens_uv(Vector((offset.dot(right), offset.dot(up)))) if offset else Vector((0.0, 0.0))
                assert (uvs[loop].uv - wanted).length < 1e-3, f"UVが違う（{material}）"
        print("  UV: 灯りの面は中心±半径が0〜1で、ほかの面は0")

    # 灯りの面のどこからも、見る人まで何もさえぎらないことを、面の角と中央から線を延ばして確かめる。
    flat = [p for tri in triangles for p in tri]
    tree = BVHTree.FromPolygons(flat, [(i, i + 1, i + 2) for i in range(0, len(flat), 3)])
    middle_x = sum(c.x for c in centers.values()) / len(centers)
    eyes = {"正面": None, "同じ高さ": Vector((middle_x, -500.0, centers[lights[0]].z)),
            "30 m手前の運転席": Vector((middle_x, -30.0, 1.2)), "8 m手前の歩行者": Vector((middle_x, -8.0, 1.5))}
    for title, eye in eyes.items():
        hidden = total = 0
        for m in lights:
            for tri in faces[m]:
                center = middle(tri)
                for p in [center] + [center.lerp(c, 0.98) for c in tri]:
                    way = -inward if eye is None else (eye - p).normalized()
                    total += 1
                    hidden += tree.ray_cast(p + way * 1e-4, way)[0] is not None
        print(f"  {title}から見て隠れる灯りの点: {hidden}/{total}")
        assert hidden == 0 or title != "正面", "灯りが隠れている"


# ---- 確認画像 ----

HIGH_SUN, LOW_SUN = (0.45, 0.8, -0.75), (0.55, 0.8, -0.12)      # 光の向き


def aim(obj, way):
    obj.rotation_euler = Vector(way).to_track_quat("-Z", "Y").to_euler()


def start_scene():
    """地面、空、光、カメラを置いた、空のシーンを作る。"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    ground = bpy.data.meshes.new("Ground")
    ground.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)])
    asphalt = bpy.data.materials.new("Ground")
    shader = shader_of(asphalt)
    shader.inputs["Base Color"].default_value = (0.13, 0.13, 0.13, 1.0)
    shader.inputs["Roughness"].default_value = 0.95
    ground.materials.append(asphalt)
    scene.collection.objects.link(bpy.data.objects.new("Ground", ground))

    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs["Color"].default_value = (0.62, 0.74, 0.90, 1.0)
    background.inputs["Strength"].default_value = 0.6
    scene.world = world
    # 表を照らす太陽と、裏を見るための弱い光。
    for name, energy, way in (("Sun", 2.4, HIGH_SUN), ("Back", 1.8, (-0.85, -0.45, -0.7))):
        light = bpy.data.lights.new(name, "SUN")
        light.energy, light.angle = energy, 0.02
        sun = bpy.data.objects.new(name, light)
        aim(sun, way)
        scene.collection.objects.link(sun)

    data = bpy.data.cameras.new("Camera")
    data.clip_start = 0.01
    scene.camera = bpy.data.objects.new("Camera", data)
    scene.collection.objects.link(scene.camera)
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 64
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"


def load(folder, name, lod=0, on="Green"):
    """FBXを読み、使うLODだけを残す。灯りは、on の色だけを点ける。"""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + ".fbx"))
    result = None
    for obj in set(bpy.data.objects) - before:
        if obj.name.split(".")[0] == f"{name}_LOD{lod}":
            result = obj
        else:
            bpy.data.objects.remove(obj)
    for material in result.data.materials:
        # 裏返った面があれば、穴になって見えるようにする。
        material.use_backface_culling = True
        paint(folder, name, material, on)
    return result


def paint(folder, name, material, on):
    """灯りの材質を、点いた色か、消えた色にする。消えたLEDはほぼ黒、消えた電球の灯りは暗い色に見える。"""
    title = material.name.split(".")[0]
    if title not in LIGHTS:
        return
    is_on = title.endswith(on)
    color, glow = MATERIALS[title]
    if "Figure" not in title and is_on:
        color = LAMP_ON[title.replace("Lamp", "").replace("Walk", "")]
    rgb = linear(color)
    if not is_on:
        rgb = [c * (0.10 if "Old" in name else 0.02) + 0.006 for c in rgb]
    shader = shader_of(material)
    shader.inputs["Base Color"].default_value = (*(c * (0.1 if is_on else 1.0) for c in rgb), 1.0)
    shader.inputs["Roughness"].default_value = 0.25
    shader.inputs["Emission Color"].default_value = (*rgb, 1.0)
    shader.inputs["Emission Strength"].default_value = glow if is_on else 0.0
    if name.startswith("CarSignal"):
        # 薄型は、粒の絵で点とすき間の色を分ける。消えた点は、かすかに見える灰色。
        gap = [c * 0.05 + 0.006 for c in rgb] if is_on else [0.008] * 3
        dot = rgb if is_on else [c * 0.5 + 0.045 for c in rgb]
        nodes, links = material.node_tree.nodes, material.node_tree.links
        for node in [n for n in nodes if n.type in ("TEX_IMAGE", "VALTORGB")]:
            nodes.remove(node)
        picture, ramp = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeValToRGB")
        picture.image = bpy.data.images.load(os.path.join(folder, LED_PICTURE), check_existing=True)
        picture.image.colorspace_settings.name = "Non-Color"
        for element, tint in zip(ramp.color_ramp.elements, (gap, dot)):
            element.color = (*tint, 1.0)
        links.new(picture.outputs["Color"], ramp.inputs["Fac"])
        links.new(ramp.outputs["Color"], shader.inputs["Emission Color"])
        links.new(ramp.outputs["Color"], shader.inputs["Base Color"])


def shoot(path, position, target, lens, size):
    scene = bpy.context.scene
    camera = scene.camera
    camera.location = position
    aim(camera, Vector(target) - Vector(position))
    camera.data.lens = lens
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def post_for(name):
    return {"WalkSignal": "SignalShortPost", "OldWalkSignal": "SignalShortPost",
            "PushButton": "SignalShortPost"}.get(name, "SignalTallPost")


def render_model(folder, name, pictures):
    """1つのモデルを、柱（FBXがあれば）と重ねて写す。"""
    start_scene()
    model = load(folder, name)
    post = post_for(name)
    if not name.endswith("Post") and os.path.exists(os.path.join(folder, post + ".fbx")):
        load(folder, post)
    head = getattr(MODELS[name][0], "head", None)
    if name.endswith("Post"):
        top = max((model.matrix_world @ v.co).z for v in model.data.vertices)
        shots = (("front", (0, -14, 2.0), (0, 0, top / 2), 50, (500, 1000)),
                 ("base", (0.5, -0.9, 0.7), (0, 0, 0.12), 45, (900, 800)),
                 ("cap", (0.3, -0.6, top + 0.25), (0, 0, top - 0.05), 45, (900, 800)))
    else:
        # 灯器やボタンの、中央と大きさ
        x, z = (head.x, head.z) if head else (0.0, BUTTON_CENTER if name == "PushButton" else WALK_BOTTOM + 0.35)
        y = min((model.matrix_world @ v.co).y for v in model.data.vertices)
        size = max(head.size) if head else (0.30 if name == "PushButton" else 0.75)
        shots = (
            ("front", (x, y - size * 2.6, z), (x, 0, z), 70, (1100, 900)),
            ("photo", (x - size * 0.75, y - size * 2.4, z - size * 0.75), (x, y, z), 75, (1100, 900)),
            ("under", (x, y - size * 0.8, z - size * 2.2), (x, y, z), 70, (1100, 900)),
            ("below", (x - size * 0.9, y - size * 2.4, z - size * 1.5), (x - size * 0.1, 0, z), 62, (1100, 900)),
            ("back", (x + size * 0.7, size * 2.0, z + size * 0.6), (x - size * 0.35, 0, z), 45, (1100, 900)),
            ("side", (x + size * 2.2, y - size * 0.6, z + size * 0.1), (x, y * 0.5, z), 55, (1000, 900)),
            ("close", (x - size * 0.45, y - size * 0.55, z - size * 0.15), (x - size * 0.15, y, z), 42, (1100, 900)),
        )
    if head:
        # 青と黄の灯りの正面
        green = head.matrix @ (Vector((*head.lamps[2 if head.vertical else 0][0], 0.0)).xzy * 0.5)
        shots += (("lens", (green.x, y - size * 2.6, green.z), (green.x, 0, green.z), 125, (1100, 900)),)
    if head or "Walk" in name:
        shots += (("red", *shots[1][1:]),)
    for title, position, target, lens, size in shots:
        if title == "red":
            for material in model.data.materials:
                paint(folder, name, material, "Red")
        # すぐ近くの絵は、ひさしの奥まで光が届く低い日にして、レンズの凹凸を見る。
        aim(bpy.data.objects["Sun"], LOW_SUN if title == "close" else HIGH_SUN)
        shoot(os.path.join(pictures, f"{name}_{title}.png"), position, target, lens, size)
    aim(bpy.data.objects["Sun"], HIGH_SUN)
    if head:
        # 運転席から。30 m手前、目の高さ 1.2 m。
        shoot(os.path.join(pictures, f"{name}_driver.png"), (x + 1.0, -30, 1.2), (x, 0, z), 300, (1100, 900))


def render_together(folder, pictures):
    """柱と組み合わせた絵と、近くの形と遠くの形を並べた絵。"""
    sets = {
        "together_new": (("SignalTallPost", "CarSignal", "WalkSignal", "PushButton"),
                         ("SignalTallPost", "CarSignalVertical"),
                         ("SignalShortPost", "WalkSignal", "PushButton")),
        "together_old": (("SignalTallPost", "OldCarSignal", "OldWalkSignal", "PushButton"),
                         ("SignalTallPost", "OldCarSignalVertical"),
                         ("SignalShortPost", "OldWalkSignal", "PushButton")),
    }
    for title, groups in sets.items():
        for lod in (0, 1):
            start_scene()
            for x, names in zip((-3.0, 1.2, 3.4), groups):
                for name in names:
                    load(folder, name, lod).location.x += x
            shoot(os.path.join(pictures, f"{title}_LOD{lod}.png"), (0.6, -15, 1.6), (0.6, 0, 3.7), 55, (1100, 1000))
            if lod == 0:
                shoot(os.path.join(pictures, f"{title}_walk.png"), (-4.1, -3.2, 1.6), (-3.0, 0, 2.3), 30, (900, 1100))


# ---- 実行 ----

def build_and_export(name, folder):
    build, limits = MODELS[name]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = build()
    used = {m for part in parts for m in part.materials}
    names = [m for m in MATERIALS if m in used]
    materials = [make_material(m) for m in names]
    for lod, (part, limit) in enumerate(zip(parts, limits)):
        assert set(part.materials) == used, "LODで材質の組が違う"
        check(make_object(f"{name}_LOD{lod}", part, names, materials), part, limit)
    path = os.path.join(folder, name + ".fbx")
    export(path)
    print("書き出し:", path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    assert len(bpy.data.objects) == 2, "FBXに余計な物が入っている"
    for lod, part in enumerate(parts):
        obj = bpy.data.objects[f"{name}_LOD{lod}"]
        assert len(obj.data.polygons) == len(part.faces), "FBXで面の数が変わった"
        print(f" {obj.name}（読み直し）")
        measure(name, obj, part)
        triangles = triangles_of(obj)
        if not name.endswith("Post"):
            for post in ((TALL_POST, SHORT_POST) if name in ("WalkSignal", "OldWalkSignal", "PushButton")
                         else (TALL_POST,)):
                pole = build_post(*post)[lod]
                triangles += [[Vector(pole.verts[i]) for i in face] for face in pole.faces]
                check_flicker(obj.name, triangles)
                triangles = triangles_of(obj)
        else:
            check_flicker(obj.name, triangles)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(args) not in (2, 3) or args[0] not in (*MODELS, "all"):
        raise SystemExit("使い方: blender --background --factory-startup --python signals.py -- "
                         f"<{'、'.join(MODELS)} か all> <出力フォルダ> [確認画像のフォルダ]")
    folder = os.path.abspath(args[1])
    os.makedirs(folder, exist_ok=True)
    write_led_picture(os.path.join(folder, LED_PICTURE))
    names = list(MODELS) if args[0] == "all" else [args[0]]
    for name in names:
        build_and_export(name, folder)
    if len(args) == 3:
        pictures = os.path.abspath(args[2])
        os.makedirs(pictures, exist_ok=True)
        for name in names:
            render_model(folder, name, pictures)
        if args[0] == "all":
            render_together(folder, pictures)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        # Blenderは、スクリプトが失敗しても終了コードを0にするため。
        import traceback
        traceback.print_exc()
        sys.stdout.flush()
        os._exit(1)
