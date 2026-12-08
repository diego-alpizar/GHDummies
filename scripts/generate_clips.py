#! python3
"""
Generador de clips para GHDummies.

Que hace:
  Para cada clip, dibuja geometria en una vista flotante cuadro por cuadro, la captura
  a 240x160 px y guarda los PNG en clips/<clave>/frame_000.png ...
  Los clips son genericos: cada uno explica que hace el componente con un ejemplo simple.
  Estilo (CLAUDE.md seccion 6): lo que entra = blanco/gris, lo que sale = azul translucido.

Como usarlo (Rhino 8):
  1. Abre Rhino con un ARCHIVO NUEVO y VACIO (File > New).
  2. Escribe el comando ScriptEditor.
  3. En el Script Editor: File > Open > este archivo (scripts/generate_clips.py).
  4. Pulsa el boton Run (triangulo verde) o F5.
  5. Espera: veras los cuadros pasar en una vista flotante. Al final dice "Listo".

El script no agrega objetos al archivo: solo los dibuja en pantalla.
"""

import os
import math
import random

import Rhino
import Rhino.Geometry as rg
import scriptcontext as sc
import System
import System.Drawing as sd
import System.Drawing.Imaging
import System.Drawing.Drawing2D
from System.Collections.Generic import List

# ---------------------------------------------------------------------------
# Ajustes generales
# ---------------------------------------------------------------------------

W, H = 240, 160        # tamano de cada cuadro
SUPER = 3              # capturamos al triple y reducimos: bordes mas suaves
FRAMES = 36            # 36 cuadros a 12 fps = 3 segundos
HOLD = 0.75            # la animacion termina al 75% y luego se queda quieta
VIEW_WIDTH = 13.0      # ancho de la vista en unidades: IGUAL en todos los clips,
                       # asi la cuadricula siempre mide lo mismo
FRONT_WIDTH = VIEW_WIDTH / 0.815   # clips de numeros (de frente): cuadros del mismo lado en pantalla

# Que clips generar, ej. ["Loft", "Curve"]. [] = todos.
ONLY = []

# Estilos: cada objeto de un clip se devuelve como (geometria, estilo)
IN = "entrada"         # lo que entra: blanco/gris mate
GLASS = "cristal"      # el resultado (volumenes y superficies): azul translucido
SOLID = "solido"       # el resultado (puntos y curvas): azul solido

BACKGROUND = sd.Color.FromArgb(246, 248, 252)
GRID_MINOR = sd.Color.FromArgb(214, 222, 236)   # cada 1 unidad
GRID_MAJOR = sd.Color.FromArgb(190, 202, 224)   # cada 5 unidades
BLUE = sd.Color.FromArgb(47, 107, 255)
BLUE_EDGE = sd.Color.FromArgb(30, 80, 220)
WHITE = sd.Color.FromArgb(228, 232, 240)        # volumenes de entrada
CONTEXT = sd.Color.FromArgb(176, 186, 204)      # puntos, curvas y aristas de entrada (mas oscuro: se ven en chico)
TEXT_GRAY = sd.Color.FromArgb(110, 122, 145)

TOL = sc.doc.ModelAbsoluteTolerance
ANG_TOL = sc.doc.ModelAngleToleranceRadians


# ---------------------------------------------------------------------------
# Ayudas de geometria
# ---------------------------------------------------------------------------

def ease(t):
    """Suaviza el movimiento (empieza y termina lento)."""
    return t * t * (3 - 2 * t)


def pts_list(points):
    lst = List[rg.Point3d]()
    for p in points:
        lst.Add(p)
    return lst


def crv_list(curves):
    lst = List[rg.Curve]()
    for c in curves:
        lst.Add(c)
    return lst


class Smooth(object):
    """Malla sin aristas (puntos y curvas)."""
    def __init__(self, mesh):
        self.mesh = mesh

    def GetBoundingBox(self, accurate):
        return self.mesh.GetBoundingBox(accurate)


class Label(object):
    """Texto pequeno en un punto."""
    def __init__(self, text, pt, size=52):
        self.text, self.pt, self.size = text, pt, size

    def GetBoundingBox(self, accurate):
        return rg.BoundingBox(self.pt, self.pt)


def ball(pt, r=0.22):
    """Los puntos se dibujan como esferas para que se vean en 240x160."""
    if r < 0.01:
        return None
    return Smooth(rg.Mesh.CreateFromSphere(rg.Sphere(pt, r), 20, 14))


def pipe(curve, r=0.07):
    """Las curvas se dibujan como tubos finos para que se vean."""
    if curve is None:
        return None
    if not curve.IsPolyline():
        # Muchos tramos cortos: asi la curva se ve suave.
        params = curve.DivideByCount(64, True)
        pts = [curve.PointAt(p) for p in params]
        if curve.IsClosed:
            pts.append(pts[0])
        curve = rg.PolylineCurve(pts_list(pts))
    mesh = rg.Mesh.CreateFromCurvePipe(curve, r, 12, 1, rg.MeshPipeCapStyle.Dome, False)
    return Smooth(mesh) if mesh else None


def seg(a, b, r=0.07):
    """Tubo recto de a hasta b."""
    if a.DistanceTo(b) < 0.02:
        return None
    return pipe(rg.LineCurve(a, b), r)


def dashed(a, b, n=10, r=0.04):
    """Linea punteada de a hasta b: lista de (tubo, IN)."""
    v = b - a
    return [(seg(a + v * (i / float(n)), a + v * ((i + 0.55) / n), r), IN) for i in range(n)]


def phase(t, a, b):
    """Avance suave 0..1 entre los momentos a y b del clip."""
    return ease(min(1.0, max(0.0, (t - a) / float(b - a))))


def partial(curve, t):
    """La parte de la curva desde el inicio hasta t (0..1)."""
    if t <= 0.02:
        return None
    if t >= 0.999:
        return curve
    dom = curve.Domain
    return curve.Trim(rg.Interval(dom.T0, dom.ParameterAt(t)))


# --- Todo se construye alineado con la cuadricula (ejes X e Y, medidas enteras) ---

def P(x, y, z=0.0):
    return rg.Point3d(x, y, z)


def smooth_curve(points):
    return rg.Curve.CreateInterpolatedCurve(pts_list(points), 3)


def floor_wave():
    """Curva ondulada sobre el piso, a lo largo de X."""
    return smooth_curve([P(x, 1.5 * math.sin(x * math.pi / 4), 0.2) for x in range(-4, 5)])


def section(y):
    """Seccion ondulada (para Loft)."""
    return smooth_curve([P(x, y, 1.0 + 0.7 * math.sin(x * 0.9 + y * 0.45)) for x in range(-3, 4)])


def closest(curve, pt):
    ok, param = curve.ClosestPoint(pt)
    return curve.PointAt(param)


def is_inside(curve, pt):
    plane = rg.Plane(P(0, 0, pt.Z), rg.Vector3d.ZAxis)
    return curve.Contains(pt, plane, 0.01) == rg.PointContainment.Inside


def extruded(curve, h, cap=True):
    """Curva extruida hacia arriba, con aristas marcadas."""
    brep = rg.Surface.CreateExtrusion(curve, rg.Vector3d(0, 0, h)).ToBrep()
    if cap:
        brep = brep.CapPlanarHoles(0.01) or brep
    brep.Faces.SplitKinkyFaces()
    return brep


def solid_box(x0, x1, y0, y1, z0, z1):
    return rg.Box(rg.BoundingBox(x0, y0, z0, x1, y1, z1)).ToBrep()


def cube(x, y, z=0.0, size=0.8, style=GLASS):
    h = size / 2.0
    if size < 0.05:
        return (None, style)
    return (solid_box(x - h, x + h, y - h, y + h, z, z + size), style)


def bar(x, h, style, y=0.0, w=1.4):
    """Barra vertical (numeros)."""
    h = max(h, 0.05)
    return (solid_box(x - w / 2, x + w / 2, y - w / 2, y + w / 2, 0, h), style)


def wave_z(x, y, height=1.0):
    return 1.0 + height * (0.6 * math.sin(x * 0.8) + 0.35 * math.cos(y * 0.9))


def wave_surface(height=1.0):
    """Superficie ondulada de 8 x 6 unidades, alineada con la cuadricula."""
    k = 7
    pts = [P(-4 + 8.0 * i / (k - 1), -3 + 6.0 * j / (k - 1), wave_z(-4 + 8.0 * i / (k - 1), -3 + 6.0 * j / (k - 1), height))
           for i in range(k) for j in range(k)]
    return rg.NurbsSurface.CreateFromPoints(pts_list(pts), k, k, 3, 3)


def quad_mesh(nx, ny, height=1.0, noise=0.0, faces=None):
    """Malla de nx x ny caras con la misma onda. faces = cuantas caras mostrar."""
    rnd = random.Random(5)
    mesh = rg.Mesh()
    for i in range(nx + 1):
        for j in range(ny + 1):
            x, y = -4 + 8.0 * i / nx, -3 + 6.0 * j / ny
            mesh.Vertices.Add(P(x, y, wave_z(x, y, height) + noise * rnd.uniform(-0.7, 0.7)))
    count = 0
    for i in range(nx):
        for j in range(ny):
            if faces is not None and count >= faces:
                break
            a = i * (ny + 1) + j
            b = a + ny + 1
            mesh.Faces.AddFace(a, b, b + 1, a + 1)
            count += 1
    if count == 0:
        return None
    mesh.Compact()
    mesh.Normals.ComputeNormals()
    return mesh


def voronoi_cells(seeds, xmin, ymin, xmax, ymax):
    """Celdas de Voronoi simples: recortar un rectangulo con la mediatriz de cada par."""
    def clip(poly, m, d):
        out = []
        count = len(poly)
        for i in range(count):
            p, q = poly[i], poly[(i + 1) % count]
            fp = (p[0] - m[0]) * d[0] + (p[1] - m[1]) * d[1]
            fq = (q[0] - m[0]) * d[0] + (q[1] - m[1]) * d[1]
            if fp <= 0:
                out.append(p)
            if (fp <= 0) != (fq <= 0):
                k = fp / (fp - fq)
                out.append((p[0] + k * (q[0] - p[0]), p[1] + k * (q[1] - p[1])))
        return out

    cells = []
    for a in seeds:
        poly = [(xmin, ymin), (xmax, ymin), (xmax, ymax), (xmin, ymax)]
        for b in seeds:
            if a is not b:
                poly = clip(poly, ((a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0), (b[0] - a[0], b[1] - a[1]))
        cells.append(poly)
    return cells


# ---------------------------------------------------------------------------
# Los clips. Cada funcion recibe t (0..1) y devuelve [(geometria, estilo), ...]
# ---------------------------------------------------------------------------

ZIGZAG = [(-2, -4), (-3, 0), (2, -2), (0, 3), (4, 2)]   # Nurbs Curve y PolyLine: los mismos puntos
NUMBERS = [3.0, 5.0, 1.0, 7.0, 4.0]                    # Bounds y Remap Numbers: los mismos numeros

# --- Componentes de la demo ---

def clip_point(t):
    pts = [(-3, -1), (-1, 2), (0, -2), (2, 1), (3, -2)]
    return [(ball(P(x, y, 0.4), 0.4 * phase(t, i * 0.17, i * 0.17 + 0.3)), SOLID) for i, (x, y) in enumerate(pts)]


def clip_nurbs_curve(t):
    pts = [P(x, y, 0.3) for x, y in ZIGZAG]
    items = [(ball(p, 0.28), IN) for p in pts]
    for a, b in zip(pts[:-1], pts[1:]):
        items += dashed(a, b, 8, 0.03)
    crv = rg.NurbsCurve.Create(False, 3, pts_list(pts))
    items.append((pipe(partial(crv, phase(t, 0.1, 1)), 0.13), SOLID))
    return items


def clip_mirror(t):
    # Una escalera (no es simetrica: se nota que sale al reves) y un plano espejo.
    prof = [(-4, 0), (-1, 0), (-1, 3), (-2, 3), (-2, 2), (-3, 2), (-3, 1), (-4, 1), (-4, 0)]
    line = rg.PolylineCurve(pts_list([P(x, 1, z) for x, z in prof]))
    brep = rg.Surface.CreateExtrusion(line, rg.Vector3d(0, -2, 0)).ToBrep().CapPlanarHoles(0.01)
    brep.Faces.SplitKinkyFaces()
    items = [(brep, IN)]
    c = [P(0, -2, 0.05), P(0, 2, 0.05), P(0, 2, 4), P(0, -2, 4)]
    for i in range(4):
        items += dashed(c[i], c[(i + 1) % 4], 9, 0.05)
    k = phase(t, 0.1, 0.95)
    if k > 0.02:
        # La copia sale del espejo y crece hacia el otro lado.
        copy = brep.DuplicateBrep()
        copy.Transform(rg.Transform.Scale(rg.Plane.WorldXY, -k, 1, 1))
        items.append((copy, GLASS))
    return items


def clip_join_curves(t):
    # Dos curvas sueltas (4 extremos) -> una sola curva (2 extremos).
    gap = 1.0 * (1 - phase(t, 0.1, 0.55))
    a = partial(floor_wave(), 0.5)
    b = floor_wave()
    b.Reverse()
    b = partial(b, 0.5)
    a.Translate(-gap, 0, 0)
    b.Translate(gap, 0, 0)
    if t < 0.58:
        items = []
        for c in (a, b):
            items += [(pipe(c, 0.12), IN), (ball(c.PointAtStart, 0.26), IN), (ball(c.PointAtEnd, 0.26), IN)]
        return items
    c = floor_wave()
    r = 0.13 + 0.1 * math.sin(math.pi * phase(t, 0.58, 1))   # "pulso" al unirse
    return [(pipe(c, r), SOLID), (ball(c.PointAtStart, 0.28), SOLID), (ball(c.PointAtEnd, 0.28), SOLID)]


def clip_bounding_box(t):
    cone = rg.Cone(rg.Plane(P(0, 0, 3), rg.Vector3d(0, 0, -1)), 3, 2).ToBrep(True)
    items = [(cone, IN)]
    h = 3.0 * phase(t, 0.1, 0.95)
    if h > 0.05:
        items.append((solid_box(-2, 2, -2, 2, 0, h), GLASS))
    return items


def clip_box_corners(t):
    corners = [P(x, y, z) for z in (0, 3) for x, y in ((-3, -2), (3, -2), (3, 2), (-3, 2))]
    items = []
    for i in range(4):
        for a, b in ((i, (i + 1) % 4), (i + 4, (i + 1) % 4 + 4), (i, i + 4)):
            items.append((seg(corners[a], corners[b], 0.06), IN))
    for i, c in enumerate(corners):
        items.append((ball(c, 0.36 * phase(t, i * 0.1, i * 0.1 + 0.28)), SOLID))
    return items


def clip_distance(t):
    a, b = P(-4, 0, 0.3), P(4, 0, 0.3)
    k = phase(t, 0.1, 0.95)
    return [(ball(a, 0.4), IN), (ball(b, 0.4), IN),
            (seg(a, a + (b - a) * k, 0.12), SOLID),
            (Label("%.1f" % (8 * k), P(0, 0, 2.2)), SOLID)]


def clip_hexagonal(t):
    items = []
    for i in range(-2, 3):
        for j in range(-2, 3):
            cx, cy = i * 1.5, math.sqrt(3) * (j + (0.5 if i % 2 else 0.0))
            if abs(cy) > 3.6:
                continue
            start = 0.6 * math.hypot(cx, cy) / 5.0   # del centro hacia afuera
            k = phase(t, start, start + 0.35)
            if k < 0.02:
                continue
            ring = [P(cx + 0.9 * k * math.cos(m * math.pi / 3), cy + 0.9 * k * math.sin(m * math.pi / 3), 0.02) for m in range(7)]
            items.append((pipe(rg.PolylineCurve(pts_list(ring)), 0.06), SOLID))
            items.append((ball(P(cx, cy, 0.2), 0.16 * k), SOLID))
    return items


def clip_point_in_curve(t):
    ring = []
    for i in range(25):
        a = 2 * math.pi * i / 24
        r = 2.53
        ring.append(P(r * math.cos(a), r * math.sin(a), 0.2))
    crv = rg.Curve.CreateInterpolatedCurve(pts_list(ring), 3, rg.CurveKnotStyle.ChordPeriodic)
    items = [(pipe(crv, 0.1), IN)]
    for x in range(-3, 4):
        for y in range(-3, 4):
            p = P(x, y, 0.2)
            start = 0.1 + 0.6 * (x + y + 6) / 12.0   # barrido de izquierda a derecha
            k = phase(t, start, start + 0.2) if is_inside(crv, p) else 0
            items.append((ball(p, 0.17 + 0.1 * k), SOLID if k > 0.02 else IN))
    return items


def clip_cull_pattern(t):
    # Una lista de bolitas y un patron True/False que se repite: las False se quitan.
    pattern = [True, True, False]
    count = 6
    keep = [i for i in range(count) if pattern[i % 3]]
    out = phase(t, 0.4, 0.65)     # las False desaparecen
    close = phase(t, 0.7, 1.0)    # la lista se cierra: quedan 4
    gap = 2.4
    items = []
    for i in range(count):
        x = (i - 2.5) * gap
        ok = pattern[i % 3]
        if ok:
            x += ((keep.index(i) - 1.5) * gap - x) * close
        size = 0.85 if ok else 0.85 * (1 - out)
        items.append((ball(P(x, 0, 4), size), SOLID if ok and out > 0.01 else IN))
        if t > 0.05 + i * 0.05 and (ok or out < 0.5):
            items.append((Label(str(ok), P(x, 0, 2), 40), SOLID if ok else IN))
    return items


def clip_curve_closest_point(t):
    crv = floor_wave()
    items = [(pipe(crv, 0.1), IN)]
    k = phase(t, 0.15, 0.9)
    for x, y in ((-3, 2), (0, -3), (3, 4)):
        p = P(x, y, 0.2)
        end = p + (closest(crv, p) - p) * k
        items += [(ball(p, 0.3), IN), (seg(p, end, 0.07), SOLID)]
        if k > 0.02:
            items.append((ball(end, 0.24), SOLID))
    return items


def clip_bounds(t):
    xs = [-6, -4, -2, 0, 2]
    items = [bar(x, v, IN) for x, v in zip(xs, NUMBERS)]
    k = phase(t, 0.05, 0.5)      # 1) lineas desde el numero mas chico y el mas grande
    for x, v in ((-2, 1), (0, 7)):
        a = P(x, -1, v)
        items.append((seg(a, a + rg.Vector3d((5 - x) * k, 0, 0), 0.08), SOLID))
    g = phase(t, 0.5, 0.9)       # 2) el intervalo entre los dos
    if g > 0.01:
        items.append((solid_box(5, 6, -0.5, 0.5, 1, 1 + 6 * g), GLASS))
    if k > 0.95:
        items += [(Label("1", P(6.9, 0, 1)), SOLID), (Label("7", P(6.9, 0, 7)), SOLID)]
    return items


def clip_remap_numbers(t):
    top = 4.0                    # altura que representa el "1"
    k = phase(t, 0.2, 0.9)
    items = []
    for z, name in ((0.02, "0"), (top, "1")):
        items += dashed(P(-6, -1, z), P(6, -1, z), 20, 0.05)
        items.append((Label(name, P(-6.9, -1, z)), IN))
    for x, v in zip((-4, -2, 0, 2, 4), NUMBERS):
        target = top * (v - 1) / 6.0
        items.append(bar(x, v + (target - v) * k, GLASS if k > 0.01 else IN))
    return items


def clip_graph_mapper(t):
    k = phase(t, 0.1, 0.6)       # la recta se curva en S
    count = 40
    pts = []
    for i in range(count + 1):
        x = i / float(count)
        y = x + (ease(ease(x)) - x) * k
        pts.append(P(-5 + 10 * x, 0, 7 * y))
    c = [P(-5, 0, 0), P(5, 0, 0), P(5, 0, 7), P(-5, 0, 7)]
    items = [(seg(c[i], c[(i + 1) % 4], 0.08), IN) for i in range(4)]
    items.append((pipe(smooth_curve(pts), 0.15), SOLID))
    m = int(round(phase(t, 0.35, 1) * count))
    items.append((seg(P(pts[m].X, 0, 0), pts[m], 0.07), IN))
    items.append((ball(pts[m], 0.42), SOLID))
    return items


def clip_circle(t):
    # Como un compas: primero se abre el radio, luego da la vuelta y dibuja el circulo.
    radius = 4.0
    r = radius * phase(t, 0.0, 0.35)
    k = phase(t, 0.35, 0.95)
    center = P(0, 0, 0.2)
    a = 2 * math.pi * k
    tip = center + rg.Vector3d(r * math.cos(a), r * math.sin(a), 0)
    items = [(ball(center, 0.32), IN), (seg(center, tip, 0.1), IN)]
    if k > 0.02:
        circle = rg.Circle(rg.Plane(center, rg.Vector3d.ZAxis), radius)
        crv = circle.ToNurbsCurve() if k > 0.99 else rg.ArcCurve(rg.Arc(circle, a))
        items.append((pipe(crv, 0.14), SOLID))
    return items


# --- Params ---

def clip_curve(t):
    return [(pipe(partial(floor_wave(), phase(t, 0, 1)), 0.14), SOLID)]


def clip_surface(t):
    return [(wave_surface(phase(t, 0.05, 1)), GLASS)]


def clip_mesh(t):
    # Una malla esta hecha de muchas caras.
    return [(quad_mesh(8, 6, faces=int(round(48 * t))), GLASS)]


def clip_number(t):
    # Un numero con decimales: sube y baja sin saltos.
    v = 2.0 + 1.5 * math.sin(2 * math.pi * t)
    return [bar(0, v, GLASS, w=2), (Label("%.2f" % v, P(0, 0, v + 1.8)), SOLID)]


def clip_integer(t):
    # Enteros: cubos de 1 en 1.
    k = 1 + int(t * 3.99)
    items = [cube(0, 0, i, 1.0) for i in range(k)]
    items.append((Label(str(k), P(0, 0, k + 1.3)), SOLID))
    return items


def clip_number_slider(t):
    # Arrastras la bolita y el numero cambia.
    path = [(0.0, 0.2), (0.45, 0.9), (0.6, 0.9), (1.0, 0.6)]
    for (t0, v0), (t1, v1) in zip(path[:-1], path[1:]):
        if t <= t1:
            break
    v = v0 + (v1 - v0) * phase(t, t0, t1)
    x = -4 + 8 * v
    return [(seg(P(-4, 0, 0.4), P(4, 0, 0.4), 0.1), IN),
            (seg(P(-4, 0, 0.4), P(x, 0, 0.4), 0.14), SOLID),
            (ball(P(x, 0, 0.4), 0.45), SOLID),
            (Label("%.1f" % (10 * v), P(x, 0, 2.0)), SOLID)]


# --- Destinos sugeridos ---

def clip_construct_point(t):
    # Tres numeros X, Y, Z -> un punto.
    o, a, b, c = P(-2, -2, 0.1), P(2, -2, 0.1), P(2, 2, 0.1), P(2, 2, 3)
    items = []
    for i, (p, q, name, off) in enumerate(((o, a, "X", rg.Vector3d(0, -0.9, 0)),
                                           (a, b, "Y", rg.Vector3d(0.9, 0, 0)),
                                           (b, c, "Z", rg.Vector3d(0.5, 0.5, 0)))):
        k = phase(t, i * 0.26, i * 0.26 + 0.26)
        items.append((seg(p, p + (q - p) * k, 0.09), IN))
        if k > 0.5:
            items.append((Label(name, p + (q - p) * 0.5 + off, 44), IN))
    items.append((ball(c, 0.45 * phase(t, 0.75, 1)), SOLID))
    return items


def clip_plane_surface(t):
    k = phase(t, 0.1, 0.95)
    o = P(-3, -2, 0.1)
    items = [(ball(o, 0.25), IN), (seg(o, P(3, -2, 0.1), 0.06), IN), (seg(o, P(-3, 2, 0.1), 0.06), IN)]
    if k > 0.02:
        srf = rg.PlaneSurface(rg.Plane(o, rg.Vector3d.ZAxis), rg.Interval(0, 6 * k), rg.Interval(0, 4 * k))
        items.append((srf, GLASS))
    return items


def clip_line(t):
    a, b = P(0, -4, 0.3), P(0, 4, 0.3)
    return [(ball(a, 0.4), IN), (ball(b, 0.4), IN), (seg(a, a + (b - a) * phase(t, 0.1, 0.95), 0.14), SOLID)]


def clip_polyline(t):
    pts = [P(x, y, 0.3) for x, y in ZIGZAG]
    items = [(ball(p, 0.28), IN) for p in pts]
    items.append((pipe(partial(rg.PolylineCurve(pts_list(pts)), phase(t, 0.05, 1)), 0.13), SOLID))
    return items


def clip_voronoi(t):
    seeds = [(-3, -2), (-2, 1), (-3, 2.5), (0, -2), (-0.5, 2), (0.5, 0), (2, -1.5), (3, 0.5), (1.5, 2), (3.2, 2.5)]
    items = [(ball(P(x, y, 0.2), 0.2), IN) for x, y in seeds]
    for (x, y), poly in zip(seeds, voronoi_cells(seeds, -4, -3, 4, 3)):
        # Cada celda crece desde su punto.
        k = phase(t, 0.1, 0.95)
        if k > 0.02:
            ring = [P(x + (px - x) * k, y + (py - y) * k, 0.1) for px, py in poly + poly[:1]]
            items.append((pipe(rg.PolylineCurve(pts_list(ring)), 0.06), SOLID))
    return items


def clip_loft(t):
    ys = [-3, -1, 1, 3]
    items = [(pipe(section(y), 0.07), IN) for y in ys]
    end = -3 + 6 * phase(t, 0.1, 0.95)
    if end > -2.9:
        curves = [section(y) for y in ys if y < end - 0.05] + [section(end)]
        breps = rg.Brep.CreateFromLoft(crv_list(curves), rg.Point3d.Unset, rg.Point3d.Unset, rg.LoftType.Normal, False)
        if breps:
            items.append((breps[0], GLASS))
    return items


def clip_divide_curve(t):
    crv = floor_wave()
    items = [(pipe(crv, 0.1), IN)]
    for i, p in enumerate(crv.DivideByCount(8, True)):
        items.append((ball(crv.PointAt(p), 0.32 * phase(t, i * 0.09, i * 0.09 + 0.25)), SOLID))
    return items


def clip_extrude(t):
    prof = [(-3, -2), (3, -2), (3, 0), (0, 0), (0, 2), (-3, 2), (-3, -2)]
    line = rg.PolylineCurve(pts_list([P(x, y, 0.05) for x, y in prof]))
    items = [(pipe(line, 0.08), IN)]
    h = 3 * phase(t, 0.1, 0.95)
    if h > 0.05:
        items.append((extruded(line, h, cap=False), GLASS))
    return items


def clip_divide_surface(t):
    items = [(wave_surface(), IN)]
    for i in range(5):
        for j in range(4):
            start = 0.7 * (i + j) / 7.0
            srf = items[0][0]
            p = srf.PointAt(srf.Domain(0).ParameterAt(i / 4.0), srf.Domain(1).ParameterAt(j / 3.0))
            items.append((ball(p, 0.26 * phase(t, start, start + 0.3)), SOLID))
    return items


def clip_offset_surface(t):
    srf = wave_surface(0.6)
    items = [(srf, IN)]
    d = 1.3 * phase(t, 0.1, 0.95)
    if d > 0.05:
        items.append((srf.Offset(d, TOL), GLASS))
    return items


def clip_mesh_surface(t):
    # Superficie lisa -> malla de caras, cada vez mas fina.
    if t < 0.2:
        return [(wave_surface(), IN)]
    k = min(4, 1 + int((t - 0.2) / 0.8 * 4))
    return [(quad_mesh(2 * k, k + k // 2 + 1), GLASS)]


def clip_weld_mesh(t):
    # Caras sueltas -> comparten sus vertices y quedan soldadas.
    k = phase(t, 0.15, 0.75)
    done = t > 0.76
    items = []
    for cx in (-2, 0, 2):
        for cy in (-1, 1):
            h = 0.7 + 0.3 * k
            face = rg.Mesh()
            for dx, dy in ((-h, -h), (h, -h), (h, h), (-h, h)):
                face.Vertices.Add(P(cx + dx, cy + dy, 0.2))
                if not done:
                    items.append((ball(P(cx + dx, cy + dy, 0.2), 0.16), IN))
            face.Faces.AddFace(0, 1, 2, 3)
            face.Normals.ComputeNormals()
            items.append((face, GLASS if done else IN))
    if done:
        r = 0.18 + 0.12 * math.sin(math.pi * phase(t, 0.76, 1))
        items += [(ball(P(x, y, 0.2), r), SOLID) for x in (-3, -1, 1, 3) for y in (-2, 0, 2)]
    return items


def clip_smooth_mesh(t):
    k = phase(t, 0.15, 0.95)
    return [(quad_mesh(12, 9, 0.8, 1.2 * (1 - k)), GLASS if k > 0.01 else IN)]


def clip_deconstruct_mesh(t):
    # La malla se abre en sus partes: caras (cristal) y vertices (puntos).
    s = 1.0 * phase(t, 0.15, 0.95)
    z0 = 0.8
    items = []
    v = [P(x, y, z) for z in (z0, z0 + 1.5) for x, y in ((-2, -1), (2, -1), (2, 1), (-2, 1))]
    faces = [((0, 1, 2, 3), (0, 0, -0.6)), ((4, 5, 6, 7), (0, 0, 1)), ((0, 1, 5, 4), (0, -1, 0)),
             ((1, 2, 6, 5), (1, 0, 0)), ((2, 3, 7, 6), (0, 1, 0)), ((3, 0, 4, 7), (-1, 0, 0))]
    for ids, d in faces:
        m = rg.Mesh()
        for i in ids:
            m.Vertices.Add(v[i] + rg.Vector3d(d[0], d[1], d[2]) * s)
        m.Faces.AddFace(0, 1, 2, 3)
        m.Normals.ComputeNormals()
        items.append((m, GLASS if s > 0.01 else IN))
    if s > 0.01:
        items += [(ball(p, 0.2), SOLID) for p in v]
    return items


def clip_series(t):
    # Start + Step: cada numero suma lo mismo que el anterior.
    items = []
    for i in range(6):
        k = phase(t, i * 0.14, i * 0.14 + 0.28)
        if k > 0.01:
            items.append(bar(-5 + 2 * i, (i + 1) * k, GLASS))
        if k > 0.9:
            items.append((Label(str(i + 1), P(-5 + 2 * i, 0, i + 1.8), 44), SOLID))
    return items


def clip_range(t):
    # Un intervalo de 0 a 1 dividido en partes iguales.
    items = [(seg(P(-6, 0, 3), P(6, 0, 3), 0.1), IN)]
    for x, name, style in ((-6, "0", IN), (6, "1", IN)):
        items.append((Label(name, P(x, 0, 1.4)), style))
    for i in range(7):
        items.append((ball(P(-6 + 2 * i, 0, 3), 0.5 * phase(t, i * 0.11, i * 0.11 + 0.28)), SOLID))
    return items


def clip_multiplication(t):
    # 3 x 2 = 6: la fila de 3 cubos aparece 2 veces.
    items = [cube(x, -1, 0, 1.6, IN if t < 0.45 else GLASS) for x in (-2, 0, 2)]
    k = phase(t, 0.3, 0.75)
    if t >= 0.45 or k > 0.05:
        items += [cube(x, -1 + 2 * k, 0, 1.6, GLASS) for x in (-2, 0, 2)]
    items.append((Label("3 x 2 = 6" if t > 0.75 else "3 x 2", P(0, 0, 4.4)), SOLID))
    return items


def clip_random(t):
    # Numeros al azar: cambian y al final se quedan quietos.
    step = min(5, int(t * 6))
    k = min(1.0, (t * 6 - step) * 2) if step < 5 else min(1.0, (t * 6 - 5) * 2)
    old, new = random.Random(10 + step), random.Random(11 + step)
    items = []
    for x in range(-6, 7, 2):
        a, b = old.uniform(0.5, 7), new.uniform(0.5, 7)
        items.append(bar(x, a + (b - a) * ease(k), GLASS))
    return items


# ---------------------------------------------------------------------------
# Clips de la demo (ventana Sequence): usan la forma real de docs/demo/demo_circulos.gh.
# Se guardan aparte, en clips/Demo.<Nombre>. Los demas pasos usan su clip generico.
# ---------------------------------------------------------------------------

def demo_points(z=0.2):
    """Los 6 puntos de la demo, a escala 1:5 y centrados."""
    return [P(x, y, z) for x, y in [(0, -4.5), (3, -4.5), (4, -2.5), (4, 1.5), (2, 4.5), (0, 4.5)]]


def demo_half(z=0.2):
    return rg.NurbsCurve.Create(False, 3, pts_list(demo_points(z)))


def mirrored(curve):
    c = curve.DuplicateCurve()
    c.Transform(rg.Transform.Mirror(rg.Plane.WorldYZ))
    return c


def demo_outline(z=0.2):
    half = demo_half(z)
    return rg.Curve.JoinCurves(crv_list([half, mirrored(half)]), 0.01)[0]


def hex_points(size, rx, ry, z=0.25):
    """Centros de una rejilla hexagonal (size = radio de cada celda)."""
    dx, dy = size * 1.5, size * math.sqrt(3)
    pts = []
    for i in range(-int(rx / dx), int(rx / dx) + 1):
        for j in range(-int(ry / dy) - 1, int(ry / dy) + 2):
            y = dy * (j + (0.5 if i % 2 else 0.0))
            if abs(y) <= ry:
                pts.append(P(i * dx, y, z))
    return pts


def demo_grid(crv):
    """La rejilla de puntos de la demo, sin los que caen justo sobre el borde."""
    return [p for p in hex_points(0.95, 4.4, 4.6) if p.DistanceTo(closest(crv, p)) > 0.4]


def demo_point(t):
    return [(ball(p, 0.36 * phase(t, i * 0.14, i * 0.14 + 0.28)), SOLID) for i, p in enumerate(demo_points(0.36))]


def demo_nurbs_curve(t):
    pts = demo_points(0.3)
    items = [(ball(p, 0.28), IN) for p in pts]
    for a, b in zip(pts[:-1], pts[1:]):
        items += dashed(a, b, 6, 0.03)
    items.append((pipe(partial(demo_half(0.3), phase(t, 0.1, 1)), 0.13), SOLID))
    return items


def demo_mirror(t):
    half = demo_half()
    items = dashed(P(0, -5.2, 0.05), P(0, 5.2, 0.05), 14)
    items.append((pipe(half, 0.12), IN))
    k = phase(t, 0.1, 0.95)
    if k > 0.01:
        # La copia da la vuelta sobre el eje, como una pagina.
        copy = half.DuplicateCurve()
        copy.Rotate(-math.pi * k, rg.Vector3d.YAxis, P(0, 0, 0.2))
        items.append((pipe(copy, 0.13), SOLID))
    return items


def demo_join_curves(t):
    gap = 1.0 * (1 - phase(t, 0.1, 0.6))
    half, other = demo_half(), mirrored(demo_half())
    half.Translate(gap, 0, 0)
    other.Translate(-gap, 0, 0)
    if t < 0.62:
        return [(pipe(half, 0.12), IN), (pipe(other, 0.12), IN)]
    r = 0.14 + 0.1 * math.sin(math.pi * phase(t, 0.62, 1))   # "pulso" al unirse
    return [(pipe(demo_outline(), r), SOLID)]


def demo_bounding_box(t):
    crv = demo_outline(0)
    crv.Scale(0.75)
    bb = crv.GetBoundingBox(True)
    items = [(extruded(crv, 2.2), IN)]
    h = 2.4 * phase(t, 0.1, 0.95)
    if h > 0.05:
        items.append((solid_box(bb.Min.X, bb.Max.X, bb.Min.Y, bb.Max.Y, 0, h), GLASS))
    return items


def demo_hexagonal(t):
    items = []
    for c in hex_points(1.1, 3.4, 3.2, 0.02):
        start = 0.6 * math.hypot(c.X, c.Y) / 5.7   # del centro hacia afuera
        k = phase(t, start, start + 0.35)
        if k < 0.02:
            continue
        ring = [P(c.X + 0.97 * k * math.cos(m * math.pi / 3), c.Y + 0.97 * k * math.sin(m * math.pi / 3), 0.02) for m in range(7)]
        items.append((extruded(rg.PolylineCurve(pts_list(ring)), 0.12), GLASS))
        items.append((ball(P(c.X, c.Y, 0.3), 0.19 * k), SOLID))
    return items


def demo_point_in_curve(t):
    crv = demo_outline()
    items = [(pipe(crv, 0.1), IN)]
    for p in demo_grid(crv):
        start = 0.1 + 0.6 * (p.X + p.Y + 9) / 18.0   # barrido de izquierda a derecha
        k = phase(t, start, start + 0.2) if is_inside(crv, p) else 0
        items.append((ball(p, 0.19 + 0.08 * k), SOLID if k > 0.02 else IN))
    return items


def demo_cull_pattern(t):
    crv = demo_outline()
    items = []
    for p in demo_grid(crv):
        if is_inside(crv, p):
            items.append((ball(p, 0.27), SOLID))
        else:
            start = 0.1 + 0.5 * (p.X + p.Y + 9) / 18.0
            items.append((ball(p, 0.24 * (1 - phase(t, start, start + 0.3))), IN))
    return items


def demo_curve_closest_point(t):
    crv = demo_outline()
    items = [(pipe(crv, 0.1), IN)]
    k = phase(t, 0.1, 0.9)
    for p in hex_points(1.5, 4.2, 4.6):
        if not is_inside(crv, p):
            continue
        q = closest(crv, p)
        if p.DistanceTo(q) < 0.5:
            continue
        end = p + (q - p) * k
        items += [(ball(p, 0.24), IN), (seg(p, end, 0.07), SOLID)]
        if k > 0.02:
            items.append((ball(end, 0.2), SOLID))
    return items


def demo_circle(t):
    crv = demo_outline()
    data = [(p, p.DistanceTo(closest(crv, p))) for p in demo_grid(crv) if is_inside(crv, p)]
    far = max(d for _, d in data)
    items = [(pipe(crv, 0.05), IN)]
    for p, d in data:
        r = (0.22 + 0.55 * d / far) * phase(t, 0.1, 0.95)
        items.append((ball(p, 0.13), IN))
        if r > 0.08:
            items.append((pipe(rg.Circle(rg.Plane(p, rg.Vector3d.ZAxis), r).ToNurbsCurve(), 0.07), SOLID))
    return items


# Clips de numeros y listas: se ven de frente, como una grafica.
FRONT = ["Cull Pattern", "Bounds", "Remap Numbers", "Graph Mapper", "Series", "Range", "Random"]

# clave (= nombre exacto del componente en Grasshopper) -> funcion
CLIPS = [
    # Componentes de la demo
    ("Point", clip_point),
    ("Nurbs Curve", clip_nurbs_curve),
    ("Mirror", clip_mirror),
    ("Join Curves", clip_join_curves),
    ("Bounding Box", clip_bounding_box),
    ("Box Corners", clip_box_corners),
    ("Distance", clip_distance),
    ("Hexagonal", clip_hexagonal),
    ("Point In Curve", clip_point_in_curve),
    ("Cull Pattern", clip_cull_pattern),
    ("Curve Closest Point", clip_curve_closest_point),
    ("Bounds", clip_bounds),
    ("Remap Numbers", clip_remap_numbers),
    ("Graph Mapper", clip_graph_mapper),
    ("Circle", clip_circle),
    # Params
    ("Curve", clip_curve),
    ("Surface", clip_surface),
    ("Mesh", clip_mesh),
    ("Number", clip_number),
    ("Integer", clip_integer),
    ("Number Slider", clip_number_slider),
    # Destinos sugeridos
    ("Construct Point", clip_construct_point),
    ("Plane Surface", clip_plane_surface),
    ("Line", clip_line),
    ("PolyLine", clip_polyline),
    ("Voronoi", clip_voronoi),
    ("Loft", clip_loft),
    ("Divide Curve", clip_divide_curve),
    ("Extrude", clip_extrude),
    ("Divide Surface", clip_divide_surface),
    ("Offset Surface", clip_offset_surface),
    ("Mesh Surface", clip_mesh_surface),
    ("Weld Mesh", clip_weld_mesh),
    ("Smooth Mesh", clip_smooth_mesh),
    ("Deconstruct Mesh", clip_deconstruct_mesh),
    ("Series", clip_series),
    ("Range", clip_range),
    ("Multiplication", clip_multiplication),
    ("Random", clip_random),
    # Demo (ventana Sequence). "Demo:X" se guarda en clips/Demo.X
    ("Demo:Point", demo_point),
    ("Demo:Nurbs Curve", demo_nurbs_curve),
    ("Demo:Mirror", demo_mirror),
    ("Demo:Join Curves", demo_join_curves),
    ("Demo:Bounding Box", demo_bounding_box),
    ("Demo:Hexagonal", demo_hexagonal),
    ("Demo:Point In Curve", demo_point_in_curve),
    ("Demo:Cull Pattern", demo_cull_pattern),
    ("Demo:Curve Closest Point", demo_curve_closest_point),
    ("Demo:Circle", demo_circle),
]


# ---------------------------------------------------------------------------
# Vista, captura y bucle principal
# ---------------------------------------------------------------------------

def setup_view():
    """Vista flotante nueva, con la misma proporcion que los clips (asi nada se recorta)."""
    rect = sd.Rectangle(60, 60, W * SUPER, H * SUPER)
    view = sc.doc.Views.Add("GHDummies clips", Rhino.Display.DefinedViewportProjection.Perspective, rect, True)
    view.ActiveViewport.Size = sd.Size(W * SUPER, H * SUPER)
    mode = Rhino.Display.DisplayModeDescription.GetDisplayMode(
        Rhino.Display.DisplayModeDescription.ShadedId)
    if mode:
        view.ActiveViewport.DisplayMode = mode
    view.ActiveViewport.ConstructionGridVisible = False
    view.ActiveViewport.ConstructionAxesVisible = False
    view.ActiveViewport.WorldAxesVisible = False
    return view


def clip_extents(func):
    """Puntos extremos de todos los objetos del clip en varios momentos (para revisar que quepan)."""
    points = []
    for i in range(9):
        for geo, _ in func(i / 8.0):
            if geo is not None:
                if isinstance(geo, Smooth):
                    points.extend(rg.Point3d(v) for v in geo.mesh.Vertices)
                else:
                    points.extend(geo.GetBoundingBox(True).GetCorners())
    return points


def set_camera(view, front):
    """Dos camaras fijas (isometrica y de frente), con la misma cuadricula siempre."""
    vp = view.ActiveViewport
    # isometrica: giro 45, elevacion 35
    toward = rg.Vector3d(0, -1, 0) if front else rg.Vector3d(1, -1, 0.99)
    toward.Unitize()
    right = rg.Vector3d.CrossProduct(rg.Vector3d.ZAxis, toward)
    right.Unitize()
    up = rg.Vector3d.CrossProduct(toward, right)
    target = P(0, 0, 3.5) if front else P(0, 0, 1)
    half_w = (FRONT_WIDTH if front else VIEW_WIDTH) / 2
    half_h = half_w * H / W

    vp.ChangeToParallelProjection(True)
    vp.SetCameraLocations(target, target + toward * 60)
    vp.CameraUp = up
    info = Rhino.DocObjects.ViewportInfo(vp)
    info.SetFrustum(-half_w, half_w, -half_h, half_h, 1, 200)
    vp.SetViewProjection(info, True)

    def outside(points):
        """True si algo del clip se sale del cuadro."""
        for p in points:
            v = p - target
            if abs(v * right) > half_w or abs(v * up) > half_h:
                return True
        return False
    return outside


def material(color, transparency=0.0, glow=0.6):
    """Luz suave: una parte del color brilla sola (glow) y el resto depende de la luz."""
    def part(k):
        return sd.Color.FromArgb(int(color.R * k), int(color.G * k), int(color.B * k))
    m = Rhino.Display.DisplayMaterial(part(1 - glow), transparency)
    m.Emission = part(glow)
    m.Specular = sd.Color.Black
    return m


class Painter(object):
    """Dibuja un cuadro en la vista, sin agregar objetos al archivo."""

    def __init__(self, view):
        self.vp_id = view.ActiveViewportID
        self.front = False     # True = cuadricula en la pared en vez del piso
        self.opaque, self.glass, self.labels = [], [], []
        self.m_white = material(WHITE, 0, 0.88)
        self.m_context = material(CONTEXT)
        self.m_blue = material(BLUE)
        self.m_glass = material(BLUE, 0.6, 0.7)

    def load(self, items):
        """Prepara las mallas del cuadro: [(malla, aristas, estilo), ...]."""
        self.opaque, self.glass, self.labels = [], [], []
        for geo, style in items:
            if geo is None:
                continue
            if isinstance(geo, Label):
                self.labels.append((geo.text, geo.pt, geo.size, TEXT_GRAY if style == IN else BLUE_EDGE))
                continue
            edges, mesh_wires = [], False
            if isinstance(geo, Smooth):
                mesh = geo.mesh
                mat = self.m_context if style == IN else self.m_blue
            else:
                if isinstance(geo, rg.Mesh):
                    mesh, mesh_wires = geo, True
                else:
                    brep = geo if isinstance(geo, rg.Brep) else geo.ToBrep()
                    mesh = rg.Mesh()
                    for part in rg.Mesh.CreateFromBrep(brep, rg.MeshingParameters.QualityRenderMesh):
                        mesh.Append(part)
                    edges = [e.DuplicateCurve() for e in brep.Edges]
                mat = {IN: self.m_white, GLASS: self.m_glass, SOLID: self.m_blue}[style]
            color = CONTEXT if style == IN else BLUE_EDGE
            row = (mesh, mat, edges, mesh_wires, color)
            (self.glass if style == GLASS and not isinstance(geo, Smooth) else self.opaque).append(row)

    def on_bbox(self, sender, e):
        e.IncludeBoundingBox(rg.BoundingBox(-30, -30, -30, 30, 30, 30))

    def on_pre(self, sender, e):
        if e.Viewport.Id != self.vp_id:
            return
        e.Display.ClearFrameBuffer(BACKGROUND)
        for i in range(-25, 26):
            color = GRID_MAJOR if i % 5 == 0 else GRID_MINOR
            if self.front:
                lines = (P(i, 5, -25), P(i, 5, 25)), (P(-25, 5, i), P(25, 5, i))
            else:
                lines = (P(i, -25), P(i, 25)), (P(-25, i), P(25, i))
            for p, q in lines:
                e.Display.DrawLine(p, q, color, 2)

    def on_post(self, sender, e):
        if e.Viewport.Id != self.vp_id:
            return
        # Primero lo opaco y al final el cristal, para que se vea a traves de el.
        for group in (self.opaque, self.glass):
            for mesh, mat, edges, mesh_wires, color in group:
                e.Display.DrawMeshShaded(mesh, mat)
                for c in edges:
                    e.Display.DrawCurve(c, color, 3)
                if mesh_wires:
                    e.Display.DrawMeshWires(mesh, color, 1)
        for text, pt, size, color in self.labels:
            e.Display.Draw2dText(text, color, pt, True, size, "Segoe UI Semibold")

    def start(self):
        dp = Rhino.Display.DisplayPipeline
        self._handlers = (self.on_bbox, self.on_pre, self.on_post)   # las mismas para quitarlas luego
        dp.CalculateBoundingBox += self._handlers[0]
        dp.PreDrawObjects += self._handlers[1]
        dp.PostDrawObjects += self._handlers[2]

    def stop(self):
        dp = Rhino.Display.DisplayPipeline
        dp.CalculateBoundingBox -= self._handlers[0]
        dp.PreDrawObjects -= self._handlers[1]
        dp.PostDrawObjects -= self._handlers[2]


def capture(view):
    view.Redraw()
    vc = Rhino.Display.ViewCapture()
    vc.Width = W * SUPER
    vc.Height = H * SUPER
    vc.ScaleScreenItems = False
    vc.DrawAxes = False
    vc.DrawGrid = False
    vc.DrawGridAxes = False
    vc.TransparentBackground = False  # el fondo lo pinta Painter
    big = vc.CaptureToBitmap(view)
    if big is None:
        raise Exception("No se pudo capturar la vista")

    # Reducir al tamano final con buena calidad.
    out = sd.Bitmap(W, H)
    g = sd.Graphics.FromImage(out)
    g.Clear(BACKGROUND)
    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic
    g.DrawImage(big, sd.Rectangle(0, 0, W, H))
    g.Dispose()
    big.Dispose()

    return out


def clips_folder():
    """Carpeta clips/ del proyecto (al lado de la carpeta scripts/)."""
    try:
        here = os.path.dirname(os.path.abspath(__file__))
        return os.path.normpath(os.path.join(here, "..", "clips"))
    except NameError:
        # Por si __file__ no existe: pedir la carpeta.
        import rhinoscriptsyntax as rs
        return rs.BrowseForFolder(message="Elige la carpeta 'clips' del proyecto GHDummies")


def make_clip(view, painter, key, func, root):
    painter.front = key in FRONT
    outside = set_camera(view, painter.front)
    if outside(clip_extents(func)):
        print("  AVISO: " + key + " se sale del cuadro")

    # Primero capturar todo a una lista; si algo falla, los cuadros viejos no se pierden.
    folder = os.path.join(root, key.replace(":", "."))
    frames = []
    try:
        for i in range(FRAMES):
            painter.load(func(min(1.0, i / (FRAMES * HOLD))))
            frames.append(capture(view))
        if not os.path.isdir(folder):
            os.makedirs(folder)
        for name in os.listdir(folder):
            if name.startswith("frame_") and name.endswith(".png"):
                os.remove(os.path.join(folder, name))
        for i, bmp in enumerate(frames):
            bmp.Save(os.path.join(folder, "frame_%03d.png" % i), System.Drawing.Imaging.ImageFormat.Png)
    finally:
        for bmp in frames:
            bmp.Dispose()


def main():
    if sc.doc.Objects.Count > 0:
        print("GHDummies: este archivo ya tiene geometria. Abre un archivo NUEVO y vacio (File > New) y vuelve a correr el script.")
        return

    root = clips_folder()
    if not root:
        print("GHDummies: no se eligio carpeta. Cancelado.")
        return
    print("GHDummies: guardando clips en " + root)

    previous = sc.doc.Views.ActiveView
    view = setup_view()
    painter = Painter(view)
    done, failed = 0, []
    painter.start()
    try:
        for key, func in CLIPS:
            if ONLY and key not in ONLY:
                continue
            try:
                make_clip(view, painter, key, func, root)
                done += 1
                print("  ok  " + key)
            except Exception as ex:
                failed.append(key)
                print("  ERROR en " + key + ": " + str(ex))
            Rhino.RhinoApp.Wait()  # deja respirar a Rhino entre clips
    finally:
        painter.stop()
        view.Close()
        if previous:
            sc.doc.Views.ActiveView = previous

    sc.doc.Views.Redraw()
    print("GHDummies: Listo. %d clips generados." % done)
    if failed:
        print("GHDummies: fallaron: " + ", ".join(failed))


main()
