#! python3
"""
Generador de clips para GH Buddy.

Que hace:
  Para cada clip, dibuja geometria en Rhino cuadro por cuadro, captura la vista
  Perspective a 240x160 px y guarda los PNG en clips/<clave>/frame_000.png ...

Como usarlo (Rhino 8):
  1. Abre Rhino con un ARCHIVO NUEVO y VACIO (File > New).
  2. Escribe el comando ScriptEditor.
  3. En el Script Editor: File > Open > este archivo (scripts/generate_clips.py).
  4. Pulsa el boton Run (triangulo verde) o F5.
  5. Espera: veras los cuadros pasar en la vista Perspective. Al final dice "Listo".

El script solo borra la geometria que el mismo crea.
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
SUPER = 2              # capturamos al doble y reducimos: bordes mas suaves
FRAMES = 24            # 24 cuadros a 12 fps = 2 segundos
HOLD = 0.75            # la animacion termina al 75% y luego se queda quieta
MARGIN = 0.12          # aire alrededor del objeto (12%). Menos = objeto mas grande.

# Si quieres generar solo algunos clips, ponlos aqui, ej. ["Loft", "Curve"].
# Vacio = generar todos.
ONLY = []

# Colores (iguales en todos los clips)
GRAY = sd.Color.FromArgb(150, 150, 155)    # lo que entra
BLUE = sd.Color.FromArgb(40, 110, 220)     # el objeto principal
ORANGE = sd.Color.FromArgb(240, 130, 30)   # el resultado
GRID = sd.Color.FromArgb(175, 175, 180)    # cuadricula del piso (se ve clarita al reducir)
BACKGROUND = sd.Color.White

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


def ball(pt, r=0.22):
    """Las 'puntos' se dibujan como esferas para que se vean en 240x160."""
    return rg.Sphere(pt, r).ToBrep()


def pipe(curve, r=0.07):
    """Las curvas se dibujan como tubos finos para que se vean."""
    if curve is None:
        return None
    breps = rg.Brep.CreatePipe(curve, r, False, rg.PipeCapMode.Round, True, TOL, ANG_TOL)
    if not breps:
        return None
    return breps[0]


def partial(curve, t):
    """La parte de la curva desde el inicio hasta t (0..1)."""
    if t <= 0.02:
        return None
    if t >= 0.999:
        return curve
    dom = curve.Domain
    return curve.Trim(rg.Interval(dom.T0, dom.ParameterAt(t)))


def wave_curve(y, amp=0.8, phase=0.0, z=0.0):
    pts = [rg.Point3d(x, y, z + amp * math.sin(x * 0.9 + phase)) for x in range(-5, 6)]
    return rg.Curve.CreateInterpolatedCurve(pts_list(pts), 3)


def wave_surface(height=1.0):
    """Superficie ondulada de 10 x 8 unidades."""
    pts = []
    n = 7
    for i in range(n):
        for j in range(n):
            x = -5 + 10.0 * i / (n - 1)
            y = -4 + 8.0 * j / (n - 1)
            z = 1.0 + height * (0.9 * math.sin(x * 0.7) + 0.6 * math.cos(y * 0.9))
            pts.append(rg.Point3d(x, y, z))
    return rg.NurbsSurface.CreateFromPoints(pts_list(pts), n, n, 3, 3)


def grid_mesh(srf, nu, nv, noise=0.0, seed=1):
    """Malla de nu x nv caras sobre una superficie (opcional: con ruido)."""
    rnd = random.Random(seed)
    mesh = rg.Mesh()
    du, dv = srf.Domain(0), srf.Domain(1)
    for i in range(nu + 1):
        for j in range(nv + 1):
            p = srf.PointAt(du.ParameterAt(float(i) / nu), dv.ParameterAt(float(j) / nv))
            if noise > 0:
                p = rg.Point3d(p.X, p.Y, p.Z + rnd.uniform(-noise, noise))
            mesh.Vertices.Add(p)
    for i in range(nu):
        for j in range(nv):
            a = i * (nv + 1) + j
            b = (i + 1) * (nv + 1) + j
            mesh.Faces.AddFace(a, b, b + 1, a + 1)
    mesh.Normals.ComputeNormals()
    mesh.Compact()
    return mesh


def faceted(mesh):
    """Copia de la malla con caras 'planas' (se ven las facetas)."""
    m = mesh.DuplicateMesh()
    m.Unweld(0, True)
    return m


def box_mesh(size=2.0):
    bbox = rg.BoundingBox(-size, -size, 0, size, size, 2 * size)
    return rg.Mesh.CreateFromBox(bbox, 2, 2, 2)


def bar(x, h, color, w=0.7, y=0.0):
    """Barra vertical (para los clips de numeros)."""
    h = max(h, 0.05)
    box = rg.Box(rg.Plane.WorldXY,
                 rg.Interval(x - w / 2, x + w / 2),
                 rg.Interval(y - w / 2, y + w / 2),
                 rg.Interval(0, h))
    return (box.ToBrep(), color)


def voronoi_cells(seeds, xmin, ymin, xmax, ymax):
    """Celdas de Voronoi simples: recortar un rectangulo con la mediatriz de cada par."""
    def clip(poly, m, d):
        out = []
        n = len(poly)
        for i in range(n):
            p, q = poly[i], poly[(i + 1) % n]
            fp = (p[0] - m[0]) * d[0] + (p[1] - m[1]) * d[1]
            fq = (q[0] - m[0]) * d[0] + (q[1] - m[1]) * d[1]
            if fp <= 0:
                out.append(p)
            if (fp <= 0) != (fq <= 0):
                s = fp / (fp - fq)
                out.append((p[0] + s * (q[0] - p[0]), p[1] + s * (q[1] - p[1])))
        return out

    cells = []
    for a in seeds:
        poly = [(xmin, ymin), (xmax, ymin), (xmax, ymax), (xmin, ymax)]
        for b in seeds:
            if a is b:
                continue
            m = ((a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0)
            d = (b[0] - a[0], b[1] - a[1])
            poly = clip(poly, m, d)
            if len(poly) < 3:
                break
        cells.append(poly)
    return cells


# ---------------------------------------------------------------------------
# Los clips. Cada funcion recibe t (0..1) y devuelve [(geometria, color), ...]
# ---------------------------------------------------------------------------

def clip_point(t):
    rnd = random.Random(3)
    pts = [rg.Point3d(rnd.uniform(-4.5, 4.5), rnd.uniform(-3.5, 3.5), rnd.uniform(0, 2)) for _ in range(10)]
    k = int(round(t * len(pts)))
    return [(ball(p, 0.3), BLUE) for p in pts[:k]]


def clip_curve(t):
    items = []
    for i, y in enumerate([-2.5, 0, 2.5]):
        local = min(1.0, max(0.0, t * 3 - i))  # una curva detras de otra
        c = partial(wave_curve(y, 0.8, i * 1.2), local)
        if c:
            items.append((pipe(c), BLUE))
    return items


def clip_surface(t):
    return [(wave_surface(0.1 + 0.9 * ease(t)), BLUE)]


def clip_mesh(t):
    m = faceted(box_mesh(1.8))
    m.Rotate(t * math.pi, rg.Vector3d.ZAxis, rg.Point3d.Origin)
    return [(m, BLUE)]


def clip_number(t):
    # Un "slider": la barra sube y baja suavemente.
    v = 0.5 + 0.45 * math.sin(t * 2 * math.pi)
    items = [bar(0, 4 * v, BLUE, w=1.4)]
    track = rg.LineCurve(rg.Point3d(-4, -2, 0), rg.Point3d(4, -2, 0))
    items.append((pipe(track, 0.05), GRAY))
    items.append((ball(rg.Point3d(-4 + 8 * v, -2, 0), 0.3), BLUE))
    return items


def clip_integer(t):
    # Numeros enteros: cubos apilados, de 1 en 1.
    k = 1 + int(t * 6.99)
    items = []
    for i in range(k):
        plane = rg.Plane(rg.Point3d(0, 0, i * 0.6), rg.Vector3d.ZAxis)
        cube = rg.Box(plane, rg.Interval(-0.5, 0.5), rg.Interval(-0.5, 0.5), rg.Interval(0, 0.5))
        items.append((cube.ToBrep(), BLUE))
    return items


def clip_line(t):
    a, b = rg.Point3d(-4, -2, 0.5), rg.Point3d(4, 2, 2.5)
    items = [(ball(a), GRAY), (ball(b), GRAY)]
    c = partial(rg.LineCurve(a, b), ease(t))
    if c:
        items.append((pipe(c, 0.1), ORANGE))
    return items


def clip_polyline(t):
    pts = [rg.Point3d(-5 + 2 * i, (2 if i % 2 else -2), 0.5 + 0.3 * i) for i in range(6)]
    items = [(ball(p), GRAY) for p in pts]
    c = partial(rg.PolylineCurve(pts_list(pts)), ease(t))
    if c:
        items.append((pipe(c, 0.1), ORANGE))
    return items


def clip_voronoi(t):
    rnd = random.Random(7)
    seeds = [(rnd.uniform(-4.5, 4.5), rnd.uniform(-3.5, 3.5)) for _ in range(12)]
    items = [(ball(rg.Point3d(s[0], s[1], 0)), GRAY) for s in seeds]
    cells = voronoi_cells(seeds, -5, -4, 5, 4)
    k = int(round(max(0.0, (t - 0.2) / 0.8) * len(cells)))
    for poly in cells[:k]:
        pts = [rg.Point3d(p[0], p[1], 0) for p in poly] + [rg.Point3d(poly[0][0], poly[0][1], 0)]
        items.append((pipe(rg.PolylineCurve(pts_list(pts)), 0.05), ORANGE))
    return items


def clip_loft(t):
    curves = [wave_curve(y, 0.9, i * 0.9, z=1.0) for i, y in enumerate([-3, -1, 1, 3])]
    items = [(pipe(c, 0.06), GRAY) for c in curves]
    # La superficie va creciendo: primero entre 2 curvas, luego 3, luego 4.
    k = 1 + int(t * 3.99)
    if k >= 2:
        breps = rg.Brep.CreateFromLoft(crv_list(curves[:k]), rg.Point3d.Unset, rg.Point3d.Unset,
                                       rg.LoftType.Normal, False)
        if breps:
            items.append((breps[0], ORANGE))
    return items


def clip_divide_curve(t):
    c = wave_curve(0, 1.2, 0, z=1.0)
    items = [(pipe(c, 0.06), GRAY)]
    params = c.DivideByCount(10, True)
    k = int(round(t * len(params)))
    for p in list(params)[:k]:
        items.append((ball(c.PointAt(p), 0.25), ORANGE))
    return items


def clip_extrude(t):
    circle = rg.Circle(rg.Plane.WorldXY, 2.5).ToNurbsCurve()
    items = [(pipe(circle, 0.07), GRAY)]
    h = 4 * ease(t)
    if h > 0.05:
        srf = rg.Surface.CreateExtrusion(circle, rg.Vector3d(0, 0, h))
        if srf:
            items.append((srf, ORANGE))
    return items


def clip_divide_surface(t):
    srf = wave_surface(0.6)
    items = [(srf, BLUE)]
    n = 6
    total = (n + 1) * (n + 1)
    k = int(round(t * total))
    du, dv = srf.Domain(0), srf.Domain(1)
    count = 0
    for i in range(n + 1):
        for j in range(n + 1):
            if count >= k:
                break
            p = srf.PointAt(du.ParameterAt(float(i) / n), dv.ParameterAt(float(j) / n))
            items.append((ball(p, 0.2), ORANGE))
            count += 1
    return items


def clip_offset_surface(t):
    srf = wave_surface(0.6)
    items = [(srf, BLUE)]
    d = 2.2 * ease(t)
    if d > 0.05:
        off = srf.Offset(d, TOL)
        if off:
            items.append((off, ORANGE))
    return items


def clip_mesh_surface(t):
    srf = wave_surface(0.6)
    if t < 0.15:
        return [(srf, BLUE)]
    n = 2 + int((t - 0.15) / 0.85 * 10)  # cada vez mas caras
    return [(faceted(grid_mesh(srf, n, n)), ORANGE)]


def clip_weld_mesh(t):
    mesh = grid_mesh(wave_surface(0.8), 8, 8)
    if t < 0.5:
        return [(faceted(mesh), BLUE)]   # caras separadas: se ven las facetas
    return [(mesh, ORANGE)]              # soldada: se ve suave


def clip_smooth_mesh(t):
    mesh = grid_mesh(wave_surface(0.4), 14, 14, noise=0.6, seed=5)
    steps = int(ease(t) * 12)
    for _ in range(steps):
        mesh.Smooth(0.5, False, False, True, True, rg.SmoothingCoordinateSystem.World)
    mesh.Normals.ComputeNormals()
    return [(mesh, ORANGE if steps > 0 else BLUE)]


def clip_deconstruct_mesh(t):
    mesh = box_mesh(1.8)
    mesh.FaceNormals.ComputeFaceNormals()
    s = 1.5 * ease(t)  # las caras se separan
    items = []
    for fi in range(mesh.Faces.Count):
        f = mesh.Faces[fi]
        n = mesh.FaceNormals[fi]
        move = rg.Vector3d(n.X, n.Y, n.Z) * s
        piece = rg.Mesh()
        ids = [f.A, f.B, f.C, f.D] if f.IsQuad else [f.A, f.B, f.C]
        for vi in ids:
            v = mesh.Vertices[vi]
            piece.Vertices.Add(rg.Point3d(v.X, v.Y, v.Z) + move)
        if f.IsQuad:
            piece.Faces.AddFace(0, 1, 2, 3)
        else:
            piece.Faces.AddFace(0, 1, 2)
        piece.Normals.ComputeNormals()
        items.append((piece, BLUE))
    if t > 0.3:
        for i in range(mesh.Vertices.Count):
            v = mesh.Vertices[i]
            items.append((ball(rg.Point3d(v.X, v.Y, v.Z), 0.15), ORANGE))
    return items


def clip_series(t):
    # Serie: start + step * i. Aparece una barra por paso.
    k = 1 + int(t * 8.99)
    return [bar(-4.5 + i * 1.1, 0.4 + 0.4 * i, ORANGE) for i in range(k)]


def clip_range(t):
    # Range: dividir un intervalo en partes iguales (cada vez mas partes).
    items = [(pipe(rg.LineCurve(rg.Point3d(-5, 0, 0), rg.Point3d(5, 0, 0)), 0.05), GRAY)]
    n = 1 + int(t * 9.99)
    for i in range(n + 1):
        items.append((ball(rg.Point3d(-5 + 10.0 * i / n, 0, 0), 0.25), ORANGE))
    return items


def clip_multiplication(t):
    base = [1.0, 1.6, 0.8, 2.0, 1.2, 1.8, 0.6, 1.4]
    f = 1 + 1.2 * ease(t)
    items = []
    for i, h in enumerate(base):
        x = -4.2 + i * 1.2
        items.append(bar(x - 0.25, h, GRAY, w=0.4))
        items.append(bar(x + 0.25, h * f, ORANGE, w=0.4))
    return items


def clip_random(t):
    rnd = random.Random(11 + int(t * 6))  # cambia cada pocos cuadros
    return [bar(-4.5 + i * 1.0, rnd.uniform(0.3, 4.0), ORANGE) for i in range(10)]


# clave (= nombre del componente en Grasshopper) -> (funcion, tipo de camara)
CLIPS = [
    # Params (Geometry + Primitive)
    ("Point", clip_point, "3d"),
    ("Curve", clip_curve, "3d"),
    ("Surface", clip_surface, "3d"),
    ("Mesh", clip_mesh, "3d"),
    ("Number", clip_number, "front"),
    ("Integer", clip_integer, "front"),
    # Destinos sugeridos
    ("Line", clip_line, "3d"),
    ("PolyLine", clip_polyline, "3d"),
    ("Voronoi", clip_voronoi, "top"),
    ("Loft", clip_loft, "3d"),
    ("Divide Curve", clip_divide_curve, "3d"),
    ("Extrude", clip_extrude, "3d"),
    ("Divide Surface", clip_divide_surface, "3d"),
    ("Offset Surface", clip_offset_surface, "3d"),
    ("Mesh Surface", clip_mesh_surface, "3d"),
    ("Weld Mesh", clip_weld_mesh, "3d"),
    ("Smooth Mesh", clip_smooth_mesh, "3d"),
    ("Deconstruct Mesh", clip_deconstruct_mesh, "3d"),
    ("Series", clip_series, "front"),
    ("Range", clip_range, "front"),
    ("Multiplication", clip_multiplication, "front"),
    ("Random", clip_random, "front"),
]


# ---------------------------------------------------------------------------
# Vista, captura y bucle principal
# ---------------------------------------------------------------------------

def setup_view():
    view = sc.doc.Views.Find("Perspective", False) or sc.doc.Views.ActiveView
    sc.doc.Views.ActiveView = view
    vp = view.ActiveViewport
    mode = Rhino.Display.DisplayModeDescription.FindByName("Shaded")
    if mode:
        vp.DisplayMode = mode
    return view


def clip_bbox(func):
    """Caja que contiene la geometria del clip al inicio, a la mitad y al final."""
    bbox = rg.BoundingBox.Empty
    for t in (0.0, 0.25, 0.5, 0.75, 1.0):
        for geo, _ in func(t):
            if geo is not None:
                bbox = rg.BoundingBox.Union(bbox, geo.GetBoundingBox(True))
    if not bbox.IsValid:
        bbox = rg.BoundingBox(-5, -4, 0, 5, 4, 3)
    # Un poco de aire alrededor (cajas nuevas: en Rhino las cajas son "structs")
    d = bbox.Diagonal * MARGIN
    mn, mx = bbox.Min, bbox.Max
    return rg.BoundingBox(mn.X - d.X, mn.Y - d.Y, mn.Z - d.Z, mx.X + d.X, mx.Y + d.Y, mx.Z + d.Z)


def set_camera(view, kind, bbox):
    """Direccion de la camara segun el tipo, y zoom ajustado al objeto."""
    vp = view.ActiveViewport
    vp.ChangeToPerspectiveProjection(True, 50)
    c = bbox.Center
    if kind == "front":
        direction = rg.Vector3d(4, -22, 9)
        # La vista de frente cortaba los lados (ej. Series): darle mas aire en X.
        mn, mx = bbox.Min, bbox.Max
        bbox = rg.BoundingBox(mn.X - 1.5, mn.Y, mn.Z, mx.X + 1.5, mx.Y, mx.Z)
    elif kind == "top":
        direction = rg.Vector3d(0, -6, 24)
    else:
        direction = rg.Vector3d(16, -22, 14)
    vp.SetCameraLocations(c, c + direction)
    vp.ZoomBoundingBox(bbox)


def grid_curves(bbox, step=1.0):
    """Lineas de la cuadricula del piso (z = 0), un poco mas grande que el objeto."""
    x0 = math.floor(bbox.Min.X / step - 2) * step
    x1 = math.ceil(bbox.Max.X / step + 2) * step
    y0 = math.floor(bbox.Min.Y / step - 2) * step
    y1 = math.ceil(bbox.Max.Y / step + 2) * step
    z = min(0.0, bbox.Min.Z) - 0.01
    lines = []
    x = x0
    while x <= x1 + 1e-6:
        lines.append(rg.LineCurve(rg.Point3d(x, y0, z), rg.Point3d(x, y1, z)))
        x += step
    y = y0
    while y <= y1 + 1e-6:
        lines.append(rg.LineCurve(rg.Point3d(x0, y, z), rg.Point3d(x1, y, z)))
        y += step
    return lines


def add(geo, color):
    attr = Rhino.DocObjects.ObjectAttributes()
    attr.ColorSource = Rhino.DocObjects.ObjectColorSource.ColorFromObject
    attr.ObjectColor = color
    return sc.doc.Objects.Add(geo, attr)


def capture(view, path):
    view.Redraw()
    vc = Rhino.Display.ViewCapture()
    vc.Width = W * SUPER
    vc.Height = H * SUPER
    vc.ScaleScreenItems = False
    vc.DrawAxes = False
    vc.DrawGrid = False
    vc.DrawGridAxes = False
    vc.TransparentBackground = True   # fondo transparente: luego ponemos blanco
    big = vc.CaptureToBitmap(view)
    if big is None:
        raise Exception("No se pudo capturar la vista")

    # Fondo blanco + reducir al tamano final con buena calidad.
    out = sd.Bitmap(W, H)
    g = sd.Graphics.FromImage(out)
    g.Clear(BACKGROUND)
    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic
    g.DrawImage(big, sd.Rectangle(0, 0, W, H))
    g.Dispose()
    big.Dispose()

    out.Save(path, System.Drawing.Imaging.ImageFormat.Png)
    out.Dispose()


def clips_folder():
    """Carpeta clips/ del proyecto (al lado de la carpeta scripts/)."""
    try:
        here = os.path.dirname(os.path.abspath(__file__))
        return os.path.normpath(os.path.join(here, "..", "clips"))
    except NameError:
        # Por si __file__ no existe: pedir la carpeta.
        import rhinoscriptsyntax as rs
        return rs.BrowseForFolder(message="Elige la carpeta 'clips' del proyecto GhBuddy")


def make_clip(view, key, func, camera, root):
    folder = os.path.join(root, key.replace(":", "."))
    if not os.path.isdir(folder):
        os.makedirs(folder)
    # Borrar cuadros viejos de este clip
    for name in os.listdir(folder):
        if name.startswith("frame_") and name.endswith(".png"):
            os.remove(os.path.join(folder, name))

    bbox = clip_bbox(func)
    set_camera(view, camera, bbox)

    # La cuadricula del piso se pone una vez y se queda en todos los cuadros del clip.
    grid_ids = [add(line, GRID) for line in grid_curves(bbox)]
    try:
        for i in range(FRAMES):
            t = min(1.0, i / (FRAMES * HOLD))
            ids = []
            try:
                for geo, color in func(t):
                    if geo is not None:
                        ids.append(add(geo, color))
                capture(view, os.path.join(folder, "frame_%03d.png" % i))
            finally:
                for oid in ids:
                    sc.doc.Objects.Delete(oid, True)
    finally:
        for oid in grid_ids:
            sc.doc.Objects.Delete(oid, True)


def main():
    if sc.doc.Objects.Count > 0:
        print("GH Buddy: este archivo ya tiene geometria. Abre un archivo NUEVO y vacio (File > New) y vuelve a correr el script.")
        return

    root = clips_folder()
    if not root:
        print("GH Buddy: no se eligio carpeta. Cancelado.")
        return
    print("GH Buddy: guardando clips en " + root)

    view = setup_view()
    done, failed = 0, []
    for key, func, camera in CLIPS:
        if ONLY and key not in ONLY:
            continue
        try:
            make_clip(view, key, func, camera, root)
            done += 1
            print("  ok  " + key)
        except Exception as ex:
            failed.append(key)
            print("  ERROR en " + key + ": " + str(ex))
        Rhino.RhinoApp.Wait()  # deja respirar a Rhino entre clips

    sc.doc.Views.Redraw()
    print("GH Buddy: Listo. %d clips generados." % done)
    if failed:
        print("GH Buddy: fallaron: " + ", ".join(failed))


main()
